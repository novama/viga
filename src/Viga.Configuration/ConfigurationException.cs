namespace Viga.Configuration;

/// <summary>
///     The configuration is missing a required part or has a value that is not valid: a missing section, an unknown key,
///     a value that does not convert or fails validation, a variable without a value, or a malformed key/value file.
/// </summary>
/// <remarks>
///     The message names the section, key, variable or line. It is thrown at startup, so an application with a typo in
///     its settings stops instead of running with defaults.
/// </remarks>
public sealed class ConfigurationException : Exception
{
    /// <summary>
    ///     Initializes a new instance of the <see cref="ConfigurationException" /> class.
    /// </summary>
    public ConfigurationException()
    {
    }

    /// <summary>
    ///     Initializes a new instance of the <see cref="ConfigurationException" /> class with a message.
    /// </summary>
    /// <param name="message">What is missing or not valid.</param>
    public ConfigurationException(string message) : base(message)
    {
    }

    /// <summary>
    ///     Initializes a new instance of the <see cref="ConfigurationException" /> class with a message and the exception
    ///     that caused it.
    /// </summary>
    /// <param name="message">What is missing or not valid.</param>
    /// <param name="innerException">The exception that caused this one.</param>
    public ConfigurationException(string message, Exception? innerException) : base(message, innerException)
    {
    }
}
