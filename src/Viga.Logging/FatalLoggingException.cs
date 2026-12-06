namespace Viga.Logging;

/// <summary>
///     The exception thrown when logging cannot be set up from its settings: a required value is missing, or a value
///     is not valid. The message names the setting.
/// </summary>
public sealed class FatalLoggingException : Exception
{
    /// <summary>
    ///     Initializes a new instance of the <see cref="FatalLoggingException" /> class.
    /// </summary>
    public FatalLoggingException()
    {
    }

    /// <summary>
    ///     Initializes a new instance of the <see cref="FatalLoggingException" /> class with a message.
    /// </summary>
    /// <param name="message">The message that describes the error.</param>
    public FatalLoggingException(string message)
        : base(message)
    {
    }

    /// <summary>
    ///     Initializes a new instance of the <see cref="FatalLoggingException" /> class with a message and the exception
    ///     that caused it.
    /// </summary>
    /// <param name="message">The message that describes the error.</param>
    /// <param name="innerException">The exception that caused this one.</param>
    public FatalLoggingException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
