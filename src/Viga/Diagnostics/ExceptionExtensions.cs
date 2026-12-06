using System.Diagnostics.CodeAnalysis;
using System.Runtime.ExceptionServices;
using System.Text;

namespace Viga.Diagnostics;

/// <summary>
///     Extension members for inspecting, describing and rethrowing exceptions.
/// </summary>
public static class ExceptionExtensions
{
    /// <param name="exception">The exception to inspect.</param>
    extension(Exception exception)
    {
        /// <summary>
        ///     Gets the innermost exception of the <see cref="Exception.InnerException" /> chain.
        /// </summary>
        /// <returns>The innermost exception, or the exception itself when it has no inner exception.</returns>
        /// <exception cref="ArgumentNullException">The exception is null.</exception>
        public Exception GetInnermostException()
        {
            ArgumentNullException.ThrowIfNull(exception);

            var current = exception;
            while (current.InnerException is not null)
            {
                current = current.InnerException;
            }

            return current;
        }

        /// <summary>
        ///     Enumerates the exception and its inner exceptions, outermost first. Every inner exception of
        ///     an <see cref="AggregateException" /> is visited (depth first), so the exceptions of all the
        ///     tasks of a <see cref="Task.WhenAll(Task[])" /> are included.
        /// </summary>
        /// <returns>The exception and all its inner exceptions.</returns>
        /// <exception cref="ArgumentNullException">The exception is null.</exception>
        public IEnumerable<Exception> GetExceptionChain()
        {
            ArgumentNullException.ThrowIfNull(exception);
            return EnumerateChain(exception);
        }

        /// <summary>
        ///     Joins the non-empty messages of the exception and its inner exceptions (see
        ///     <see cref="GetExceptionChain(Exception)" />). An <see cref="AggregateException" /> contributes
        ///     only its own text, without the inner messages that .NET appends to it, so none is repeated.
        /// </summary>
        /// <param name="separator">Text placed between messages. Defaults to <c>" --> "</c>.</param>
        /// <returns>The messages of the chain, outermost first.</returns>
        /// <exception cref="ArgumentNullException">The exception or <paramref name="separator" /> is null.</exception>
        public string GetFullMessage(string separator = " --> ")
        {
            ArgumentNullException.ThrowIfNull(exception);
            ArgumentNullException.ThrowIfNull(separator);

            var messages = EnumerateChain(exception)
                .Select(OwnMessage)
                .Where(message => !string.IsNullOrWhiteSpace(message));

            return string.Join(separator, messages);
        }

        /// <summary>
        ///     Describes the exception and every inner exception (see <see cref="GetExceptionChain(Exception)" />,
        ///     which includes all the inner exceptions of an <see cref="AggregateException" />) with its type,
        ///     message and stack trace. An aggregate also lists its inner exceptions before they are described.
        /// </summary>
        /// <returns>A multi-line description suitable for logs.</returns>
        /// <exception cref="ArgumentNullException">The exception is null.</exception>
        public string GetDetailedMessage()
        {
            ArgumentNullException.ThrowIfNull(exception);

            var builder = new StringBuilder();
            var index = 0;

            foreach (var current in EnumerateChain(exception))
            {
                if (index++ > 0)
                {
                    builder.AppendLine();
                    builder.AppendLine("--- Inner Exception ---");
                }

                builder.Append("Type: ").AppendLine(current.GetType().FullName);
                builder.Append("Message: ").AppendLine(current.Message);

                if (!string.IsNullOrWhiteSpace(current.StackTrace))
                {
                    builder.AppendLine("Stack Trace:");
                    builder.AppendLine(current.StackTrace);
                }

                if (current is AggregateException aggregate && aggregate.InnerExceptions.Count > 0)
                {
                    builder.Append("Aggregate Exception with ")
                        .Append(aggregate.InnerExceptions.Count)
                        .AppendLine(" inner exception(s):");

                    for (var i = 0; i < aggregate.InnerExceptions.Count; i++)
                    {
                        var inner = aggregate.InnerExceptions[i];
                        builder.Append("  [").Append(i + 1).Append("] ")
                            .Append(inner.GetType().Name).Append(": ").AppendLine(inner.Message);
                    }
                }
            }

            return builder.ToString();
        }

        /// <summary>
        ///     Determines whether the exception or any inner exception (see
        ///     <see cref="GetExceptionChain(Exception)" />, which includes all the inner exceptions of an
        ///     <see cref="AggregateException" />) is a <typeparamref name="TException" />.
        /// </summary>
        /// <typeparam name="TException">The exception type to search for.</typeparam>
        /// <returns><see langword="true" /> if one is found; otherwise <see langword="false" />.</returns>
        /// <exception cref="ArgumentNullException">The exception is null.</exception>
        public bool ContainsException<TException>()
            where TException : Exception
        {
            ArgumentNullException.ThrowIfNull(exception);
            return EnumerateChain(exception).Any(ex => ex is TException);
        }

        /// <summary>
        ///     Finds the first exception, in the order of <see cref="GetExceptionChain(Exception)" />, that is a
        ///     <typeparamref name="TException" />.
        /// </summary>
        /// <typeparam name="TException">The exception type to search for.</typeparam>
        /// <param name="foundException">The exception found, or <see langword="null" />.</param>
        /// <returns><see langword="true" /> if one is found; otherwise <see langword="false" />.</returns>
        /// <exception cref="ArgumentNullException">The exception is null.</exception>
        public bool TryFindException<TException>([NotNullWhen(true)] out TException? foundException)
            where TException : Exception
        {
            ArgumentNullException.ThrowIfNull(exception);

            foundException = EnumerateChain(exception).OfType<TException>().FirstOrDefault();
            return foundException is not null;
        }

        /// <summary>
        ///     Rethrows the exception preserving its original stack trace.
        /// </summary>
        /// <exception cref="ArgumentNullException">The exception is null.</exception>
        [DoesNotReturn]
        public void Rethrow()
        {
            ArgumentNullException.ThrowIfNull(exception);
            ExceptionDispatchInfo.Capture(exception).Throw();
        }

        /// <summary>
        ///     Copies the <see cref="Exception.Data" /> entries into a dictionary.
        /// </summary>
        /// <returns>A read-only copy of the exception's data entries.</returns>
        /// <exception cref="ArgumentNullException">The exception is null.</exception>
        public IReadOnlyDictionary<object, object?> GetExceptionData()
        {
            ArgumentNullException.ThrowIfNull(exception);

            var data = new Dictionary<object, object?>();
            foreach (System.Collections.DictionaryEntry entry in exception.Data)
            {
                data[entry.Key] = entry.Value;
            }

            return data;
        }

        /// <summary>
        ///     Determines whether the exception signals an unrecoverable state that should not be caught:
        ///     <see cref="OutOfMemoryException" />, <see cref="StackOverflowException" />,
        ///     <see cref="AccessViolationException" /> or <see cref="AppDomainUnloadedException" />.
        /// </summary>
        /// <returns><see langword="true" /> for fatal exceptions; otherwise <see langword="false" />.</returns>
        /// <exception cref="ArgumentNullException">The exception is null.</exception>
        public bool IsFatal()
        {
            ArgumentNullException.ThrowIfNull(exception);

            return exception is OutOfMemoryException
                or StackOverflowException
                or AccessViolationException
                or AppDomainUnloadedException;
        }
    }

    // Depth first, outermost first. An aggregate's InnerException is its first InnerExceptions item, so
    // following both would visit it twice.
    private static IEnumerable<Exception> EnumerateChain(Exception exception)
    {
        var pending = new Stack<Exception>([exception]);
        while (pending.Count > 0)
        {
            var current = pending.Pop();
            yield return current;

            if (current is AggregateException aggregate)
            {
                for (var i = aggregate.InnerExceptions.Count - 1; i >= 0; i--)
                {
                    pending.Push(aggregate.InnerExceptions[i]);
                }
            }
            else if (current.InnerException is not null)
            {
                pending.Push(current.InnerException);
            }
        }
    }

    // AggregateException.Message appends " (inner message)" for each inner exception; drop that part.
    private static string OwnMessage(Exception exception)
    {
        if (exception is not AggregateException { InnerExceptions.Count: > 0 } aggregate)
        {
            return exception.Message;
        }

        var appended = string.Concat(aggregate.InnerExceptions.Select(inner => " (" + inner.Message + ")"));
        return aggregate.Message.EndsWith(appended, StringComparison.Ordinal)
            ? aggregate.Message[..^appended.Length]
            : aggregate.Message;
    }
}
