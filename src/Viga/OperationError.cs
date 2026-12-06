namespace Viga;

/// <summary>
///     Describes why an operation failed in an expected way.
/// </summary>
/// <param name="Code">
///     Stable, dot-separated, English identifier of the failure, for example
///     <c>configuration.section_missing</c>.
/// </param>
/// <param name="Message">Developer-facing description of the failure.</param>
/// <remarks>Instances are immutable and thread-safe.</remarks>
/// <exception cref="ArgumentNullException"><paramref name="Code" /> or <paramref name="Message" /> is null.</exception>
/// <exception cref="ArgumentException"><paramref name="Code" /> is empty or white space.</exception>
public sealed record OperationError(string Code, string Message)
{
    /// <summary>
    ///     Gets the stable identifier of the failure.
    /// </summary>
    public string Code { get; } = Code is null
        ? throw new ArgumentNullException(nameof(Code))
        : !string.IsNullOrWhiteSpace(Code)
            ? Code
            : throw new ArgumentException("An error code cannot be empty.", nameof(Code));

    /// <summary>
    ///     Gets the developer-facing description of the failure.
    /// </summary>
    public string Message { get; } = Message ?? throw new ArgumentNullException(nameof(Message));
}
