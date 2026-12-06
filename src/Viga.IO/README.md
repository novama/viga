# Viga.IO

[![NuGet](https://img.shields.io/nuget/v/Viga.IO?logo=nuget&label=NuGet)](https://www.nuget.org/packages/Viga.IO)
![.NET 10](https://img.shields.io/badge/.NET-10-512BD4?logo=dotnet)
![Platforms Windows | Linux | macOS](https://img.shields.io/badge/Platforms-Windows%20%7C%20Linux%20%7C%20macOS-0078D4)

File and stream utilities for .NET: checksums, portable file names and paths, file availability, stream reading and
file-system watching.

## Install

```shell
dotnet add package Viga.IO
```

## Namespaces

| Namespace | Contents |
| --- | --- |
| `Viga.IO.Checksums` | Adler-32, CRC-16 (ARC, MODBUS, IBM-3740, XMODEM or your own parameters) and XOR checksums |
| `Viga.IO.Paths` | File names valid on Windows, macOS and Linux; path checks (`IsWithinDirectory`), display abbreviation and unique file names |
| `Viga.IO.FileSystem` | `FileWatcher`, a directory watcher without repeated events, with logging and existing-file reports; whether a file can be opened now, and waiting until it can (`FileAvailability`); claiming a file or directory so exactly one handler processes it (`FileClaim`); writing a file that nobody sees half written (`AtomicFile`) |
| `Viga.IO.Streams` | Reading a stream to the end into an array |

## Quick start

```csharp
using Viga.IO.Checksums;

byte[] frame = [0x01, 0x03, 0x00, 0x00, 0x00, 0x0A];

var modbusCrc = Crc16.HashToUInt16(frame, Crc16Variant.Modbus); // 0xCDC5
var adler = Adler32.HashToUInt32("Wikipedia"u8);                  // 0x11E60398

var crc = new Crc16(Crc16Variant.Ibm3740);
crc.Append("12345"u8);
crc.Append("6789"u8);
var check = crc.GetCurrentHashAsUInt16();                       // 0x29B1
```

The checksum types follow the shape of `System.IO.Hashing`: `Append`, `GetCurrentHashAs...`, `Reset` and a
static `HashTo...`. For CRC-32, CRC-64 and the xxHash family, use the
[System.IO.Hashing](https://www.nuget.org/packages/System.IO.Hashing) package.

## Watching a folder

```csharp
var options = new FileWatcherOptions { Path = inbox, ReportReadyFiles = true };
options.Filters.Add("*.csv");
await using var watcher = new FileWatcher(options, TimeProvider.System, logger);
using var subscription = watcher.Subscribe(async (change, cancellationToken) =>
{
    if (change.Kind == FileChangeKind.Ready)
    {
        await ImportAsync(change.FullPath, cancellationToken);
    }
});
watcher.Start();
```

`FileReady` (`FileChangeKind.Ready`) comes once a file has stopped changing for `ReadyQuietPeriod` (one second
by default) and can be opened exclusively, so a file is never imported half written; files already in the folder
are included. The watcher:

- queues every change the moment the system reports it and runs the handlers one at a time, in order, on a
  background task, so a slow handler delays later changes instead of losing them; past `MaxPendingChanges`
  waiting changes (100,000 by default) it drops new ones and lists the folder again once the handlers catch up;
- drops repeated events for the same file within `DuplicateEventWindow` (100 ms by default), and a `Created` for
  a file already reported as created and not deleted or renamed since, which macOS sends with later changes to a
  new file;
- on Linux, with `IncludeSubdirectories`, lists each new folder as the system reports it and reports what is
  inside as `Created`: Linux starts watching a new folder only then, so `FileSystemWatcher` alone misses what is
  created in it at once;
- resumes on its own when the folder is deleted, moved or replaced or a network share drops, and lists the
  folder again after changes may have been lost, so handlers should accept a file they have already seen;
- checks every `DirectoryCheckInterval` (two seconds) that the folder is still at its path, because the system does
  not always say: on macOS, deleting or moving a parent folder usually raises nothing, and on Linux moving a parent
  folder raises nothing while the watcher keeps following the moved folder;
- can list the folder every `PeriodicRescanInterval` to find files the system did not report, which happens on
  network shares; it logs a warning when it starts on a network share without it;
- logs and raises `HandlerFailed` for an exception in a handler, instead of ending the process.

On Linux and macOS, .NET file locks are advisory, so `FileReady` can only tell that another .NET program still
has a file open; a file copied by another kind of program is judged by `ReadyQuietPeriod` alone. On macOS a new file
usually arrives as `Changed` before `Created`, a rename can arrive as its two halves, `Deleted` for the old name and
`Created` for the new one, a file created and renamed at once can arrive as a rename alone, and starting a watcher
takes a fraction of a second.

The classic `Created`, `Changed`, `Deleted`, `Renamed` and `FileReady` events are there too.
`FileWatcherOptions` binds from configuration, so a list of watchers can live in `appsettings.json`.

## Processing each file once

A folder can work as a queue, as in Maildir: the producer writes each file whole, a consumer claims it by moving it
to a `processing` directory, and moves it on when it is done.

```csharp
// Producer: readers and watchers never see a half-written file.
await AtomicFile.WriteAllTextAsync(Path.Combine(inbox, "orders.csv"), csv, Encoding.UTF8, cancellationToken);

// Consumer: of the handlers and processes that see the file, exactly one claims it.
if (FileClaim.TryClaim(change.FullPath, processing, out var claimed))
{
    await ImportAsync(claimed, cancellationToken);
    File.Move(claimed, Path.Combine(done, Path.GetFileName(claimed)));
}
```

A duplicate notification, or a listing after a restart, finds the file already claimed and gets `false`.
`FileClaim.TryClaimDirectory` claims a directory with everything in it, such as a movie with its subtitles. Items
left in `processing` by a crash stay there for the program to retry or set aside. The claim directory must be on the
same volume as the inbox.

## Changes

See `CHANGELOG.md`, included in the package next to this README, which also
maps every Novutils 1.x member to its replacement.
