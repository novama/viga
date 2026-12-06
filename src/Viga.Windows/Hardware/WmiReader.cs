using System.Management;

namespace Viga.Windows.Hardware;

// Reads WMI instances; tests replace it. Class names, properties and conditions are constants of this package,
// never caller input, so no query can be injected.
internal interface IWmiReader
{
    IReadOnlyList<IReadOnlyDictionary<string, object?>> Read(string className, IReadOnlyList<string> properties,
        string? condition);
}

internal sealed class WmiReader : IWmiReader
{
    public static WmiReader Instance { get; } = new();

    public IReadOnlyList<IReadOnlyDictionary<string, object?>> Read(string className, IReadOnlyList<string> properties,
        string? condition)
    {
        using var searcher = new ManagementObjectSearcher(new SelectQuery(className, condition, [.. properties]));
        using var results = searcher.Get();
        var rows = new List<IReadOnlyDictionary<string, object?>>();
        foreach (var result in results)
        {
            using (result)
            {
                var row = new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase);
                foreach (var property in properties)
                {
                    row[property] = result[property];
                }

                rows.Add(row);
            }
        }

        return rows;
    }
}
