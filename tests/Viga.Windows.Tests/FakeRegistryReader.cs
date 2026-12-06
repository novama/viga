using Microsoft.Win32;

namespace Viga.Windows.Tests;

// Holds HKEY_LOCAL_MACHINE values per registry view.
internal sealed class FakeRegistryReader : IRegistryReader
{
    private readonly Dictionary<(string SubKey, string Name, RegistryView View), object?> _values = [];

    public FakeRegistryReader Set(string subKey, string name, RegistryView view, object? value)
    {
        _values[(subKey, name, view)] = value;
        return this;
    }

    public object? GetLocalMachineValue(string subKey, string name, RegistryView view) =>
        _values.GetValueOrDefault((subKey, name, view));
}
