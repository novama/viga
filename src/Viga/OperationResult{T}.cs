namespace Viga;

/// <summary>
///     Outcome of an operation that returns a <typeparamref name="T" /> or fails in an expected way.
///     Create instances with <see cref="OperationResult.Success{T}(T)" /> and <see cref="OperationResult.Failure{T}(IEnumerable{OperationError})" />.
/// </summary>
/// <typeparam name="T">Type of the value produced on success.</typeparam>
/// <remarks>Instances are immutable; thread-safe as long as <typeparamref name="T" /> is.</remarks>
public sealed class OperationResult<T> : OperationResult
{
    private readonly T? _value;

    internal OperationResult(T value)
        : base([])
    {
        _value = value;
    }

    internal OperationResult(IReadOnlyList<OperationError> errors)
        : base(errors)
    {
    }

    /// <summary>
    ///     Gets the value produced by the operation.
    /// </summary>
    /// <exception cref="InvalidOperationException">The result is a failure.</exception>
    public T Value => IsSuccess
        ? _value!
        : throw new InvalidOperationException("A failed result has no value. Check IsSuccess first.");

    /// <summary>
    ///     Maps the result to a single value by handling both outcomes.
    /// </summary>
    /// <typeparam name="TOut">Type returned by both handlers.</typeparam>
    /// <param name="onSuccess">Called with the value when the result is a success.</param>
    /// <param name="onFailure">Called with the errors when the result is a failure.</param>
    /// <returns>The value returned by the handler that ran.</returns>
    /// <exception cref="ArgumentNullException">A handler is null.</exception>
    public TOut Match<TOut>(Func<T, TOut> onSuccess, Func<IReadOnlyList<OperationError>, TOut> onFailure)
    {
        ArgumentNullException.ThrowIfNull(onSuccess);
        ArgumentNullException.ThrowIfNull(onFailure);

        return IsSuccess ? onSuccess(_value!) : onFailure(Errors);
    }
}
