namespace Viga;

/// <summary>
///     Outcome of an operation that can fail in an expected way.
/// </summary>
/// <remarks>
///     Use <see cref="OperationResult" /> for expected domain failures (validation, not found, duplicates);
///     throw exceptions for programming errors and unexpected failures.
///     Instances are immutable and thread-safe.
/// </remarks>
public class OperationResult
{
    private static readonly OperationResult SuccessInstance = new([]);

    private protected OperationResult(IReadOnlyList<OperationError> errors)
    {
        Errors = errors;
    }

    /// <summary>
    ///     Gets a value indicating whether the operation succeeded.
    /// </summary>
    public bool IsSuccess => Errors.Count == 0;

    /// <summary>
    ///     Gets a value indicating whether the operation failed.
    /// </summary>
    public bool IsFailure => !IsSuccess;

    /// <summary>
    ///     Gets the errors that made the operation fail; empty when it succeeded.
    /// </summary>
    public IReadOnlyList<OperationError> Errors { get; }

    /// <summary>
    ///     Returns a successful result.
    /// </summary>
    /// <returns>A successful <see cref="OperationResult" />.</returns>
    public static OperationResult Success()
    {
        return SuccessInstance;
    }

    /// <summary>
    ///     Returns a successful result holding <paramref name="value" />.
    /// </summary>
    /// <typeparam name="T">Type of the value.</typeparam>
    /// <param name="value">The value produced by the operation.</param>
    /// <returns>A successful <see cref="OperationResult{T}" />.</returns>
    public static OperationResult<T> Success<T>(T value)
    {
        return new OperationResult<T>(value);
    }

    /// <summary>
    ///     Returns a failed result with the given errors.
    /// </summary>
    /// <param name="errors">The errors that caused the failure; at least one.</param>
    /// <returns>A failed <see cref="OperationResult" />.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="errors" /> or one of its items is null.</exception>
    /// <exception cref="ArgumentException"><paramref name="errors" /> is empty.</exception>
    public static OperationResult Failure(params IEnumerable<OperationError> errors)
    {
        return new OperationResult(ToErrorArray(errors));
    }

    /// <summary>
    ///     Returns a failed result of <typeparamref name="T" /> with the given errors.
    /// </summary>
    /// <typeparam name="T">Type of the value the operation would have produced.</typeparam>
    /// <param name="errors">The errors that caused the failure; at least one.</param>
    /// <returns>A failed <see cref="OperationResult{T}" />.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="errors" /> or one of its items is null.</exception>
    /// <exception cref="ArgumentException"><paramref name="errors" /> is empty.</exception>
    public static OperationResult<T> Failure<T>(params IEnumerable<OperationError> errors)
    {
        return new OperationResult<T>(ToErrorArray(errors));
    }

    // A read-only wrapper, so casting Errors back to an array cannot change a result that may be shared.
    private static System.Collections.ObjectModel.ReadOnlyCollection<OperationError> ToErrorArray(IEnumerable<OperationError> errors)
    {
        ArgumentNullException.ThrowIfNull(errors);

        var array = errors.ToArray();
        if (array.Length == 0)
        {
            throw new ArgumentException("A failed result needs at least one error.", nameof(errors));
        }

        foreach (var error in array)
        {
            ArgumentNullException.ThrowIfNull(error, nameof(errors));
        }

        return Array.AsReadOnly(array);
    }
}
