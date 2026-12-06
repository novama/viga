using Viga.Windows.Hardware;

namespace Viga.Windows.Tests.Hardware;

// Answers each WMI class with the rows given to it, and records the queries.
internal sealed class FakeWmiReader : IWmiReader
{
    private readonly Dictionary<string, List<Dictionary<string, object?>>> _rows = new(StringComparer.Ordinal);

    public List<(string ClassName, IReadOnlyList<string> Properties, string? Condition)> Queries { get; } = [];

    public FakeWmiReader Add(string className, params (string Property, object? Value)[] row)
    {
        if (!_rows.TryGetValue(className, out var rows))
        {
            rows = [];
            _rows[className] = rows;
        }

        rows.Add(row.ToDictionary(cell => cell.Property, cell => cell.Value, StringComparer.OrdinalIgnoreCase));
        return this;
    }

    public IReadOnlyList<IReadOnlyDictionary<string, object?>> Read(string className, IReadOnlyList<string> properties,
        string? condition)
    {
        Queries.Add((className, properties, condition));
        // Like WMI, a row has every requested property; one it does not set is null.
        return _rows.TryGetValue(className, out var rows)
            ? rows.Select(row => (IReadOnlyDictionary<string, object?>)properties.ToDictionary(
                    property => property, property => row.GetValueOrDefault(property), StringComparer.OrdinalIgnoreCase))
                .ToArray()
            : [];
    }
}
