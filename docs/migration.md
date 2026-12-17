# Migrating from Novutils 1.x

Viga is the successor of the Novutils 1.x packages, rewritten for .NET 10 under a new name
([ADR 0001](adr/0001-foundations-of-viga.md)). Each package CHANGELOG maps every Novutils 1.x
member to its replacement.

- The Windows Forms controls (including the camera control) and drawing helpers of
  `Novutils.Sys.Win` 1.x have no Viga equivalent yet.
- `Novutils.Units` does not continue. Use [UnitsNet](https://www.nuget.org/packages/UnitsNet) for
  quantities such as mass, volume and information size, and
  [Humanizer](https://www.nuget.org/packages/Humanizer.Core) to show sizes and metric prefixes as
  text (`ByteSize`, `ToMetric()`).
- Novutils 1.x stays available on nuget.org for .NET Framework 4.8 and .NET 8 consumers, without
  new releases.

See the [package index](packages.md) for each package and its changelog.
