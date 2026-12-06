namespace Viga.Logging.Redaction;

/// <summary>
///     Marks a property whose value is never written to the logs: when an object is logged with its properties, the
///     value is replaced with the redaction text, whatever the property is named.
/// </summary>
/// <remarks>
///     The attribute lives in this package, which depends on no logging library, so model classes can use it without
///     referencing one. With Serilog, objects are logged with their properties through <c>{@Name}</c> in a message
///     template.
/// </remarks>
/// <example>
///     <code>
///     public sealed class Payment
///     {
///         public decimal Amount { get; set; }
///
///         [Sensitive]
///         public string Reference { get; set; } = "";
///     }
///     </code>
/// </example>
[AttributeUsage(AttributeTargets.Property, Inherited = true)]
public sealed class SensitiveAttribute : Attribute
{
}
