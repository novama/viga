namespace Viga.Diagnostics;

/// <summary>
///     The outcome of a process run by <see cref="ProcessExtensions.RunAsync(System.Diagnostics.ProcessStartInfo, CancellationToken)" />.
/// </summary>
/// <param name="ExitCode">The process exit code; <c>0</c> usually means success.</param>
/// <param name="StandardOutput">Everything the process wrote to standard output (empty when not captured).</param>
/// <param name="StandardError">Everything the process wrote to standard error (empty when not captured).</param>
/// <exception cref="ArgumentNullException"><paramref name="StandardOutput" /> or <paramref name="StandardError" /> is null.</exception>
public sealed record ProcessRunResult(int ExitCode, string StandardOutput, string StandardError)
{
    /// <summary>
    ///     Gets everything the process wrote to standard output (empty when not captured).
    /// </summary>
    public string StandardOutput
    {
        get;
        init => field = value ?? throw new ArgumentNullException(nameof(StandardOutput));
    } =
        StandardOutput ?? throw new ArgumentNullException(nameof(StandardOutput));

    /// <summary>
    ///     Gets everything the process wrote to standard error (empty when not captured).
    /// </summary>
    public string StandardError
    {
        get;
        init => field = value ?? throw new ArgumentNullException(nameof(StandardError));
    } =
        StandardError ?? throw new ArgumentNullException(nameof(StandardError));

    /// <summary>
    ///     Gets whether the process exited with code <c>0</c>.
    /// </summary>
    public bool Succeeded => ExitCode == 0;
}
