using Microsoft.Win32;

namespace Viga.Windows;

// Reads values under HKEY_LOCAL_MACHINE; tests replace it.
internal interface IRegistryReader
{
    object? GetLocalMachineValue(string subKey, string name, RegistryView view);
}

internal sealed class RegistryReader : IRegistryReader
{
    public static RegistryReader Instance { get; } = new();

    public object? GetLocalMachineValue(string subKey, string name, RegistryView view)
    {
        using var root = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, view);
        using var key = root.OpenSubKey(subKey);
        return key?.GetValue(name);
    }
}
