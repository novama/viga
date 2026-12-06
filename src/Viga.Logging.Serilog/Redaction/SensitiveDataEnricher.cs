using Viga.Logging.Redaction;
using Serilog.Core;
using Serilog.Events;

namespace Viga.Logging.Serilog.Redaction;

/// <summary>
///     Redacts the properties of each log event before any sink sees it: values of properties with sensitive names,
///     at any depth (inside logged objects and under dictionary keys), and patterns in text.
/// </summary>
/// <remarks>
///     The rendered message uses the redacted properties. The exception of an event is not changed.
/// </remarks>
public sealed class SensitiveDataEnricher : ILogEventEnricher
{
    private readonly SensitiveValueRedactor _redactor;
    private readonly ScalarValue _redacted;

    /// <summary>
    ///     Initializes a new instance of the <see cref="SensitiveDataEnricher" /> class.
    /// </summary>
    /// <param name="redactor">Decides what is sensitive and the text that replaces it.</param>
    /// <exception cref="ArgumentNullException"><paramref name="redactor" /> is null.</exception>
    public SensitiveDataEnricher(SensitiveValueRedactor redactor)
    {
        ArgumentNullException.ThrowIfNull(redactor);
        _redactor = redactor;
        _redacted = new ScalarValue(redactor.RedactionText);
    }

    /// <inheritdoc />
    public void Enrich(LogEvent logEvent, ILogEventPropertyFactory propertyFactory)
    {
        ArgumentNullException.ThrowIfNull(logEvent);
        List<LogEventProperty>? changed = null;
        foreach (var (name, value) in logEvent.Properties)
        {
            var redacted = _redactor.IsSensitivePropertyName(name) ? _redacted : Redact(value);
            if (!ReferenceEquals(redacted, value))
            {
                (changed ??= []).Add(new LogEventProperty(name, redacted));
            }
        }

        if (changed is null)
        {
            return;
        }

        foreach (var property in changed)
        {
            logEvent.AddOrUpdateProperty(property);
        }
    }

    // Returns the same instance when nothing inside changed, so unchanged events cost no allocation.
    private LogEventPropertyValue Redact(LogEventPropertyValue value) => value switch
    {
        ScalarValue { Value: string text } => RedactText(value, text),
        StructureValue structure => RedactStructure(structure),
        SequenceValue sequence => RedactSequence(sequence),
        DictionaryValue dictionary => RedactDictionary(dictionary),
        _ => value,
    };

    private LogEventPropertyValue RedactText(LogEventPropertyValue value, string text)
    {
        var redacted = _redactor.RedactString(text);
        return ReferenceEquals(redacted, text) || redacted == text ? value : new ScalarValue(redacted);
    }

    private StructureValue RedactStructure(StructureValue structure)
    {
        LogEventProperty[]? properties = null;
        var index = 0;
        foreach (var property in structure.Properties)
        {
            var value = _redactor.IsSensitivePropertyName(property.Name) ? _redacted : Redact(property.Value);
            if (properties is null && !ReferenceEquals(value, property.Value))
            {
                properties = [.. structure.Properties];
            }

            properties?[index] = new LogEventProperty(property.Name, value);

            index++;
        }

        return properties is null ? structure : new StructureValue(properties, structure.TypeTag);
    }

    private SequenceValue RedactSequence(SequenceValue sequence)
    {
        LogEventPropertyValue[]? elements = null;
        var index = 0;
        foreach (var element in sequence.Elements)
        {
            var value = Redact(element);
            if (elements is null && !ReferenceEquals(value, element))
            {
                elements = [.. sequence.Elements];
            }

            elements?[index] = value;

            index++;
        }

        return elements is null ? sequence : new SequenceValue(elements);
    }

    private DictionaryValue RedactDictionary(DictionaryValue dictionary)
    {
        KeyValuePair<ScalarValue, LogEventPropertyValue>[]? entries = null;
        var index = 0;
        foreach (var (key, entry) in dictionary.Elements)
        {
            var value = key.Value is string name && _redactor.IsSensitivePropertyName(name) ? _redacted : Redact(entry);
            if (entries is null && !ReferenceEquals(value, entry))
            {
                entries = [.. dictionary.Elements];
            }

            entries?[index] = new KeyValuePair<ScalarValue, LogEventPropertyValue>(key, value);

            index++;
        }

        return entries is null ? dictionary : new DictionaryValue(entries);
    }
}
