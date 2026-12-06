using System.Text.Json;
using System.Text.Json.Serialization;

namespace Viga.Time;

// Reads and writes DateRange as {"Start":…,"End":…,"EndKind":…}. All three properties are required, so a
// missing end kind is never assumed, and invalid values surface as JsonException like any other bad JSON.
// It honors the naming policy, case-insensitive names, AllowDuplicateProperties and UnmappedMemberHandling.
internal sealed class DateRangeJsonConverter : JsonConverter<DateRange>
{
    public override DateRange Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        if (reader.TokenType != JsonTokenType.StartObject)
        {
            throw new JsonException("A DateRange must be a JSON object.");
        }

        var dateConverter = (JsonConverter<DateTime>)options.GetConverter(typeof(DateTime));
        var endKindConverter = (JsonConverter<DateRangeEnd>)options.GetConverter(typeof(DateRangeEnd));
        var comparison = options.PropertyNameCaseInsensitive
            ? StringComparison.OrdinalIgnoreCase
            : StringComparison.Ordinal;
        DateTime? start = null;
        DateTime? end = null;
        DateRangeEnd? endKind = null;

        while (reader.Read() && reader.TokenType != JsonTokenType.EndObject)
        {
            var name = reader.GetString();
            reader.Read();
            if (string.Equals(name, Name(nameof(DateRange.Start), options), comparison))
            {
                ThrowIfDuplicate(start is not null, name, options);
                start = dateConverter.Read(ref reader, typeof(DateTime), options);
            }
            else if (string.Equals(name, Name(nameof(DateRange.End), options), comparison))
            {
                ThrowIfDuplicate(end is not null, name, options);
                end = dateConverter.Read(ref reader, typeof(DateTime), options);
            }
            else if (string.Equals(name, Name(nameof(DateRange.EndKind), options), comparison))
            {
                ThrowIfDuplicate(endKind is not null, name, options);
                endKind = endKindConverter.Read(ref reader, typeof(DateRangeEnd), options);
            }
            else if (options.UnmappedMemberHandling == JsonUnmappedMemberHandling.Disallow)
            {
                throw new JsonException($"A DateRange has no '{name}' property.");
            }
            else if (!reader.TrySkip())
            {
                // The serializer buffers a whole value before calling a converter, so TrySkip succeeds;
                // Skip would throw on a partial buffer when reading from a stream.
                throw new JsonException("The DateRange JSON ended before the value of an unknown property.");
            }
        }

        if (start is null || end is null || endKind is null)
        {
            throw new JsonException("A DateRange needs its Start, End and EndKind properties.");
        }

        try
        {
            return new DateRange(start.Value, end.Value, endKind.Value);
        }
        catch (ArgumentException exception)
        {
            throw new JsonException(exception.Message, exception);
        }
    }

    public override void Write(Utf8JsonWriter writer, DateRange value, JsonSerializerOptions options)
    {
        var dateConverter = (JsonConverter<DateTime>)options.GetConverter(typeof(DateTime));
        var endKindConverter = (JsonConverter<DateRangeEnd>)options.GetConverter(typeof(DateRangeEnd));

        writer.WriteStartObject();
        writer.WritePropertyName(Name(nameof(DateRange.Start), options));
        dateConverter.Write(writer, value.Start, options);
        writer.WritePropertyName(Name(nameof(DateRange.End), options));
        dateConverter.Write(writer, value.End, options);
        writer.WritePropertyName(Name(nameof(DateRange.EndKind), options));
        endKindConverter.Write(writer, value.EndKind, options);
        writer.WriteEndObject();
    }

    private static void ThrowIfDuplicate(bool alreadyRead, string? name, JsonSerializerOptions options)
    {
        if (alreadyRead && !options.AllowDuplicateProperties)
        {
            throw new JsonException($"The DateRange JSON has the '{name}' property more than once.");
        }
    }

    private static string Name(string propertyName, JsonSerializerOptions options)
    {
        return options.PropertyNamingPolicy?.ConvertName(propertyName) ?? propertyName;
    }
}
