using System.Collections.Concurrent;
using System.Diagnostics.CodeAnalysis;
using System.Reflection;
using Viga.Logging.Redaction;
using Serilog.Core;
using Serilog.Events;

namespace Viga.Logging.Serilog.Redaction;

/// <summary>
///     Logs an object whose type has properties marked with <see cref="SensitiveAttribute" /> with those values
///     replaced by the redaction text, when it is logged with its properties (<c>{@Name}</c>).
/// </summary>
/// <remarks>
///     Other types, collections and values Serilog logs as scalars are left to Serilog; properties with sensitive
///     names are redacted afterwards by <see cref="SensitiveDataEnricher" />. Types are inspected once.
/// </remarks>
public sealed class MaskingDestructuringPolicy : IDestructuringPolicy
{
    // Null for a type without sensitive properties.
    private static readonly ConcurrentDictionary<Type, LoggedProperty[]?> Types = new();

    private readonly ScalarValue _redacted;

    /// <summary>
    ///     Initializes a new instance of the <see cref="MaskingDestructuringPolicy" /> class.
    /// </summary>
    /// <param name="redactor">Gives the text that replaces sensitive values.</param>
    /// <exception cref="ArgumentNullException"><paramref name="redactor" /> is null.</exception>
    public MaskingDestructuringPolicy(SensitiveValueRedactor redactor)
    {
        ArgumentNullException.ThrowIfNull(redactor);
        _redacted = new ScalarValue(redactor.RedactionText);
    }

    /// <inheritdoc />
    public bool TryDestructure(object value, ILogEventPropertyValueFactory propertyValueFactory,
        [NotNullWhen(true)] out LogEventPropertyValue? result)
    {
        ArgumentNullException.ThrowIfNull(value);
        ArgumentNullException.ThrowIfNull(propertyValueFactory);
        var type = value.GetType();
        if (Types.GetOrAdd(type, Inspect) is not { } properties)
        {
            result = null;
            return false;
        }

        var logged = new LogEventProperty[properties.Length];
        for (var i = 0; i < properties.Length; i++)
        {
            var (property, sensitive) = properties[i];
            logged[i] = new LogEventProperty(property.Name,
                sensitive ? _redacted : propertyValueFactory.CreatePropertyValue(Read(property, value), destructureObjects: true));
        }

        result = new StructureValue(logged, type.Name);
        return true;
    }

    private static LoggedProperty[]? Inspect(Type type)
    {
        var properties = type.GetProperties(BindingFlags.Instance | BindingFlags.Public)
            .Where(p => p.CanRead && p.GetIndexParameters().Length == 0)
            // Attribute.IsDefined finds the attribute on the property an override replaces; PropertyInfo.IsDefined
            // ignores inherit.
            .Select(p => new LoggedProperty(p, Attribute.IsDefined(p, typeof(SensitiveAttribute), inherit: true)))
            .ToArray();
        return properties.Any(p => p.Sensitive) ? properties : null;
    }

    // As Serilog does, a getter that throws gives a message instead of failing the event.
    private static object? Read(PropertyInfo property, object value)
    {
        try
        {
            return property.GetValue(value);
        }
        catch (TargetInvocationException exception)
        {
            return $"The property accessor threw an exception: {exception.InnerException?.GetType().Name}";
        }
    }

    private readonly record struct LoggedProperty(PropertyInfo Property, bool Sensitive);
}
