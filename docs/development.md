# Development

```shell
dotnet build -c Release
dotnet test -c Release
dotnet pack -c Release -o artifacts
```

Requires the .NET SDK pinned in [global.json](../global.json).

Repository conventions: [AGENTS.md](../AGENTS.md).
Design decisions: [ADRs](adr/).
Platform observations: [platform notes](platform-notes.md).
Release process: [releasing](releasing.md).
