# Changelog

All notable changes to this package are documented here. The format follows
[Keep a Changelog](https://keepachangelog.com/en/1.1.0/) and the package uses
[Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [Unreleased]

### Changed

- Focus the README on setup and quick start; move detailed usage into a linked package guide.

## [1.0.0] - 2026-12-06

This package targets .NET 10 only. The checksum and path code is new, written from the published
specifications and from the documented behavior of Novutils 1.x. The checksums give the same results as Novutils 1.x, except
where Novutils 1.x was wrong: XOR of a range whose length is not a whole number of words, and Adler-32 of long data
(see Changed).

### Added

- `Crc16Variant`: a CRC-16 algorithm described by its catalogue parameters (polynomial, initial value,
  reflection, final XOR), with the presets `Arc`, `Modbus`, `Ibm3740` and `XModem`. Any other CRC-16, such as
  KERMIT or X-25, is one constructor call away.
- Static one-call methods: `Adler32.HashToUInt32`, `Crc16.HashToUInt16`, `Xor8.HashToByte`,
  `Xor16.HashToUInt16`, `Xor32.HashToUInt32` and `Xor64.HashToUInt64`.
- `Viga.IO.Paths`, from `Novutils.Sys.FilePathUtils` of the Novutils 1.x core package:
  - `FileNameExtensions` on `string`: `IsValidFileName`, `ToValidFileName(replacement)`,
    `ContainsInvalidFileNameChars`, `RemoveInvalidFileNameChars` and `ReplaceInvalidFileNameChars(replacement)`.
  - `FilePaths`: `IsValidPath`, `ToValidPath`, `EnsureTrailingSeparator`, `RemoveRoot`, `IsWithinDirectory`,
    `Abbreviate`, `GetUniqueFilePath` and `GetUniqueFilePathByBinarySearch`.
- `Viga.IO.FileSystem.FileAvailability`: `CanOpen(path, access, share)`, `CanRead`, `CanReadExclusively`,
  `CanWrite` and `WaitUntilCanOpenAsync`.
- `Viga.IO.Streams.StreamExtensions`: `stream.ReadToEnd()` and `stream.ReadToEndAsync(cancellationToken)`.
- `Viga.IO.FileSystem.FileWatcher`, configured by `FileWatcherOptions`. It replaces `FsWatcher` and
  `FsWatcherAdvanced` (see Changed) and adds:
  - `FileReady` (option `ReportReadyFiles`): raised once a file has gone `ReadyQuietPeriod` without changes and
    can be opened exclusively, so a file is not processed while it is still being written. Existing files and
    files inside a directory moved into the watched tree count too. A file still in use is checked again after
    the quiet period three times, then with a delay that doubles up to 30 seconds; a file that has not changed
    since it was reported is not reported again.
  - `Subscribe(Func<FileChange, CancellationToken, Task>)` for asynchronous handlers, awaited in order, whose
    token is canceled when the watcher stops; `FileChange` and `FileChangeKind` describe each change.
  - Recovery: when the system stops the watcher (the directory is deleted, a network share drops), it tries to
    resume every `RecoveryInterval`; after that, and after a buffer overflow, it lists the directory again
    (`RescanAfterEventLoss`) so no file is left unreported. The watcher also watches the parent directory, so a
    watched directory that is deleted, moved or replaced starts recovery too: Linux reports none of that, and
    Windows does not report a move.
  - `DirectoryCheckInterval` (two seconds by default): the watcher checks that the directory is still at its path,
    and on macOS that it is the same directory, by its creation time; a directory gone or replaced starts recovery.
    The system does not report every loss: on macOS, deleting or moving a parent of the watched directory usually
    raised no event at all, and on Linux moving a parent raised none while inotify kept following the moved
    directory. Zero turns the check off.
  - `PeriodicRescanInterval`: an optional listing every so often that reports the files new or changed since the
    last one and not already reported by an event, for network shares that stop sending notifications without
    an error. Starting a watcher on a network share without it logs a warning.
  - `MaxPendingChanges` (100,000 by default): when that many changes wait for slow handlers, new ones are dropped
    until the handlers catch up; then `Error` is raised with an `InternalBufferOverflowException` and the
    directory is listed again, as after a system buffer overflow. Zero removes the limit.
  - On Linux, with `IncludeSubdirectories`, each new directory is listed as the system reports it, and what is
    in it is reported as `Created`. Linux starts watching a new directory only then, so `FileSystemWatcher` alone
    misses what is created in it at once, such as a file written right after `Directory.CreateDirectory("a/b")`.
    The `Created` that Linux then reports for an entry already listed is dropped. A directory moved into the tree
    has its content reported too, on Linux only.
  - A `Created` event for an entry already reported as created, and not deleted or renamed since, is dropped on
    every system. macOS sends one with later changes to a new file: in tests on macOS 15, a file written again
    2 seconds after it was created got a second `Created` every time, and 10 seconds after in 5 rounds of 8. An entry
    is remembered for a minute after it was last reported, and everything is forgotten after events may have been
    lost, when the watcher resumes and when it starts again.
  - `DisposeAsync`, which waits for the handler that is running.
- `Viga.IO.FileSystem.FileClaim`: `TryClaim` and `TryClaimDirectory` move a file or a directory into a claim
  directory so that, of concurrent claims in one process or several, exactly one gets it. On Windows a rename alone
  lets several claims report success, so the claims of an item first take a lock file that the system releases even
  in a crash.
- `Viga.IO.FileSystem.AtomicFile`: `WriteAllBytesAsync`, `WriteAllTextAsync` and `WriteAsync` write a hidden
  temporary file in the same directory, flush it to disk and rename it over the target, so readers see the old file
  or the complete new one.

### Changed

- **Breaking:** the checksum types follow the shape of `System.IO.Hashing`. `Update(byte[], int, int)` is now
  `Append(ReadOnlySpan<byte>)`, which also takes arrays and slices (`data.AsSpan(offset, count)`); the `Value`
  property is now `GetCurrentHashAsUInt32()`, `GetCurrentHashAsUInt16()` and so on.
- **Breaking:** `Crc16` requires the variant: `new Crc16(Crc16Variant.Arc)` replaces `new Crc16()` and
  `new Crc16(ChecksumType.Crc16)`, and `new Crc16(Crc16Variant.Modbus)` replaces `new Crc16(ChecksumType.ModBus)`.
  `Reset()` now keeps the variant; in Novutils 1.x it always went back to the CRC-16/ARC starting value, so a MODBUS
  instance gave wrong results after a reset.
- **Breaking:** XOR checksums read words in little-endian order on every platform (Novutils 1.x used the byte order of
  the machine). A partial word at the end counts as if padded with zero bytes. Novutils 1.x threw `ArgumentException`
  only when the partial word ran past the end of the array; otherwise it read the bytes after the range, so
  `Xor16Checksum([0xFF, 0xFF], 0, 1)` gave 0xFFFF where Viga gives 0x00FF for the same one byte. Checksums
  stored from Novutils 1.x for ranges whose length is not a multiple of 2, 4 or 8 bytes inside a larger array do not
  match. Empty data gives 0, where Novutils 1.x threw `ArgumentOutOfRangeException`. Data added in several calls gives
  the same result as the same data added at once, even when a call ends mid-word.
- Adler-32 of long data now matches RFC 1950 and zlib: Novutils 1.x applied the modulo one byte too late, so its sums
  could overflow, for example on 577,512 bytes of 0xFF (Novutils 1.x 0xF0A09BC2, Viga and zlib 0xF1819BC2).
- `Xor16.Append(ushort)`, `Xor32.Append(uint)` and `Xor64.Append(ulong)` add the value as its little-endian
  bytes.
- **Breaking:** file names are checked against one portable rule set on every system, the rules of Windows:
  no `" * / : < > ? \ |`, control characters or unpaired surrogates, no dot or space at the end, no reserved
  device name (CON, NUL, COM1...), at most 255 bytes in UTF-8. Novutils 1.x used the characters of the current system,
  so on Linux only `/` and NUL were invalid, and names valid on Linux failed when copied to Windows.
- **Breaking:** `IsValidFileName` rejects names with invalid characters. Novutils 1.x accepted them unless the name was
  also longer than the path limit, because it combined the two checks with "and".
- `GetValidFileName(name, replacement)` is now `name.ToValidFileName(replacement)`, and its result is always a
  valid file name: it also fixes dots and spaces at the end, reserved device names and names that are too long.
  The replacement is required, and `'\0'` no longer means "remove": use `RemoveInvalidFileNameChars`.
  `GetValidFilePath` is now `FilePaths.ToValidPath`, which keeps the separators of the input and rejects Windows
  device paths such as `\\?\C:\data`, which Novutils 1.x turned into a share path (`\\_\C_\data`).
- `RemoveInvalidFileNameCharacters`, `ReplaceInvalidFileNameCharacters` and `ContainsInvalidFileNameCharacters`
  are now `RemoveInvalidFileNameChars`, `ReplaceInvalidFileNameChars` and `ContainsInvalidFileNameChars`, the
  word .NET uses in `Path.GetInvalidFileNameChars`. `ReplaceInvalidFileNameChars` rejects a replacement that
  is itself invalid.
- `IsContainedInApplicationPath(path)` is now `FilePaths.IsWithinDirectory(path, AppContext.BaseDirectory)`.
  It compares whole path parts after resolving `..`. Novutils 1.x compared the path with the application folder as
  returned by `GetAbsolutePath("")`, which is an empty string, so it returned true for any path. Letter case is
  ignored only on Windows and macOS.
- `AddPathSuffix` is now `FilePaths.EnsureTrailingSeparator`. It throws for an empty path, which Novutils 1.x turned
  into the root `\`.
- `DropPathRoot` is now `FilePaths.RemoveRoot`, which also removes the separators after the root, so
  `\\server\share\a` gives `a` instead of `\a`.
- `TrimFileName(path, length)` is now `FilePaths.Abbreviate(path, maxLength)`. It throws when `maxLength` is
  below 5, where Novutils 1.x used 12 in its place, never returns more than `maxLength` characters, and does not split
  surrogate pairs.
- `GetUniqueFilePath` and `GetUniqueFilePathWithBinarySearch` (now `GetUniqueFilePathByBinarySearch`) keep the
  path as given instead of resolving a relative path against the application folder, skip directories with the
  same name as well as files, number a name such as `.gitignore` as `.gitignore (1)`, and reject paths that do
  not end with a file name, such as `dir\.` or `C:`.
- `IsFileReadyToRead`, `IsFileReadyToReadWithExclusiveLock` and `IsFileReadyToWrite` are now
  `FileAvailability.CanRead`, `CanReadExclusively` and `CanWrite`. `CanReadExclusively` is true for an empty
  file, which Novutils 1.x reported as not ready. `CanWrite` opens an existing file only, so it cannot create one. A file
  that exists but cannot be opened, even when its attributes cannot be read, gives false instead of
  `FileNotFoundException`.
- `WaitForFileReadyWithExclusiveRead(path, token, timeoutMilliseconds)` is now
  `FileAvailability.WaitUntilCanOpenAsync(path, FileAccess.Read, FileShare.None, timeout, timeProvider, token)`.
  It returns whether the file became available (Novutils 1.x returned nothing either way), checks four times a second
  instead of once, takes the timeout as a `TimeSpan` and the clock as a `TimeProvider`, and the token is
  required.
- `StreamUtils.ReadStream(stream)` is now `stream.ReadToEnd()`, with `ReadToEndAsync` alongside. It reads a
  `FileStream` into an array of the right size.

- **Breaking:** `FsWatcher` and `FsWatcherAdvanced` are replaced by one sealed class, `FileWatcher`, written anew:
  - Changes are queued the moment the system reports them and handlers run on a background task, one at a time,
    in order. Novutils 1.x ran handlers on the system's thread, so a slow handler kept the system buffer from being
    emptied and changes were lost: with a 20 ms handler, a test with 1,500 new files saw 60 of them. Handlers
    also no longer run in parallel with each other.
  - `Start` lists the existing files in the background, so `ExistingFilesFound` is raised after `Start`
    returns, not during the call.
  - An exception thrown by the logger or inside the watcher no longer reaches the system's thread, where it
    ended the process.
  - Settings come from `FileWatcherOptions` when the watcher is created and do not change afterwards; the
    directory must exist then. `FsWatcherConfig` is now `FileWatcherOptions`: `WatcherName` is `Name`, `Filter`
    and `Filters` are merged into `Filters`, `FilterRecentEvents` and `RecentEventsInterval` (milliseconds) are
    `DuplicateEventWindow` (a `TimeSpan`; `TimeSpan.Zero` turns the filter off), and
    `CheckExistingMatchesOnStart` with `IndividualEventsForExistingMatchesOnStart` is `ReportExistingFiles`
    (`None`, `Together` or `OneByOne`). `FsWatcherConfigCollection` is `List<FileWatcherOptions>`.
  - The constructor requires a `TimeProvider` and an `ILogger<FileWatcher>`; pass
    `NullLogger<FileWatcher>.Instance` for no logging.
  - Only repeated `Changed` events are dropped, per path, in a window that starts at the event that was raised;
    `Created`, `Deleted` and `Renamed` are never dropped. In Novutils 1.x any event hid the next one for the same path:
    a file created, deleted and created again was last reported as deleted, and a `Created` event hid the
    `Changed` that followed it. Every dropped event also restarted the window, so a file written without pause
    raised one event and then nothing, and the table of recent events grew without limit.
  - A started watcher keeps itself alive until it is stopped or disposed, so it does not stop silently after a
    garbage collection when nothing else references it, as a bare `FileSystemWatcher` can.
  - `Stop` and `Dispose` never run handler code on the caller's thread; the handlers' token is canceled on a
    thread-pool thread.
  - `FoundOnStart(sender, string[])` is now `ExistingFilesFound`, whose `ExistingFilesFoundEventArgs.Paths`
    lists the files. The listing uses every filter (Novutils 1.x used `Filter` only), lists files but not directories,
    and runs after watching starts, so a file created in between is not lost.
  - `UnhandledUserException(sender, exception)` is now `HandlerFailed`, whose
    `FileWatcherHandlerFailedEventArgs` also names the event; the exception is logged as an error too.
  - Events use `EventHandler<T>`; the custom delegate types are gone. `WatcherId` is gone; use `Name`.
  - `EnableWatcherEvents`, `DisableWatcherEvents` and `RaiseWatcherEvents` are replaced by `Start`, `Stop` and
    `IsRunning`. `WaitForChanged`, `BeginInit`, `EndInit`, `SynchronizingObject` and `Site` are gone; use
    `FileSystemWatcher` directly for those.
  - There is no finalizer: dispose the watcher, for example with `await using`.
  - `NotifyFilter` defaults to the `FileSystemWatcher` default (file names, directory names, last write). The
    Novutils 1.x constructor that took `FsWatcherConfig` used attributes, creation time, file names and size.
### Removed
| Novutils 1.x member | Replacement |
| --- | --- |
| `Adler32.Update(byte)`, `Crc16.Update(byte)` | `Append([value])` |
| `Crc16.Value` setter | None: create the instance and append the data |
| `Crc16.Reset(ChecksumType)`, `ChecksumType` | `new Crc16(variant)` |
| `CrcCcitt` | `new Crc16(Crc16Variant.Ibm3740)`, same results (check value 0x29B1) |
| `Crc32`, `ChecksumExtensions.Crc32Checksum` | `System.IO.Hashing.Crc32` from the [System.IO.Hashing](https://www.nuget.org/packages/System.IO.Hashing) package, same results (check value 0xCBF43926) |
| `ChecksumExtensions.Adler32Checksum(data, start, length)` | `Adler32.HashToUInt32(data.AsSpan(start, length))` |
| `ChecksumExtensions.Crc16Checksum(...)` | `Crc16.HashToUInt16(data.AsSpan(start, length), Crc16Variant.Arc)` |
| `ChecksumExtensions.ModBusCrcChecksum(...)` | `Crc16.HashToUInt16(data.AsSpan(start, length), Crc16Variant.Modbus)` |
| `ChecksumExtensions.CrcCCITTChecksum(...)` | `Crc16.HashToUInt16(data.AsSpan(start, length), Crc16Variant.Ibm3740)` |
| `ChecksumExtensions.Xor8Checksum(...)` and the 16-, 32- and 64-bit ones | `Xor8.HashToByte(data.AsSpan(start, length))` and the matching `Xor16`, `Xor32` and `Xor64` methods |
| `CrcUtils.GetCrcData(text, encoding)`, `CrcData` | `Crc16.HashToUInt16(Encoding.Latin1.GetBytes(text), Crc16Variant.XModem)`. Novutils 1.x computed CRC-16/XMODEM over the low byte of each character, which is the Latin-1 byte for characters up to U+00FF; it returned null for empty text. Format the result with `ToString("d")` or `ToString("x")`. `StringResultToAscii` has no replacement: it decoded the two CRC bytes as text, which only round-trips for some encodings |
| `BlockAllocatedMemoryStream` | `RecyclableMemoryStream` from the [Microsoft.IO.RecyclableMemoryStream](https://www.nuget.org/packages/Microsoft.IO.RecyclableMemoryStream) package, which also allocates in blocks and pools them, or `MemoryStream` |
| `CachedFileStream` | `FileStream`, which buffers since .NET 6 (set `bufferSize` for the access pattern); `BufferedStream` around any stream; or `RandomAccess.Read` and `RandomAccess.Write` for many small reads and writes at known offsets |
| `FilePathUtils.GetFileName`, `GetExtension`, `GetFileNameWithoutExtension` | `Path.GetFileName`, `Path.GetExtension`, `Path.GetFileNameWithoutExtension`. For a directory path that ends with a separator, which Novutils 1.x trimmed first: `Path.GetExtension(Path.TrimEndingDirectorySeparator(path))` |
| `FilePathUtils.RemovePathSuffix` | `Path.TrimEndingDirectorySeparator(path)`, which removes one separator and keeps a root such as `C:\` or `/`; Novutils 1.x removed all of them, turning `/` into an empty string |
| `FilePathUtils.GetAbsolutePath(path)` | `Path.GetFullPath(path, AppContext.BaseDirectory)`, which also resolves `..` |
| `FilePathUtils.IsFilePatternMatch(name, spec, ignoreCase)` and the overload with several specs | `FileSystemName.MatchesSimpleExpression(spec, name, ignoreCase)` (namespace `System.IO.Enumeration`); for several specs, `specs.Any(spec => FileSystemName.MatchesSimpleExpression(spec, name, ignoreCase))` |
| `FilePathUtils.GetFilePatternRegularExpression` | `FileSystemName.MatchesSimpleExpression`, which matches the same `*` and `?` wildcards without a regular expression |
| `FilePathUtils.GetFileList(@"C:\Data\*\*.dat")` | `Directory.GetFiles(@"C:\Data", "*.dat", SearchOption.AllDirectories)`; without the `*\` part, `SearchOption.TopDirectoryOnly` |
| `FilePathUtils.GetFileLength(path)` | `new FileInfo(path).Length`; Novutils 1.x returned -1 for any error |
| `FilePathUtils.GetDirectoryName(path)` | `Path.GetDirectoryName(path)`. Novutils 1.x returned the path itself when a directory with that name existed on disk, so the result depended on the disk; check `Directory.Exists(path)` first if that is what you need |
| `FilePathUtils.GetLastDirectoryName(path)` | `Path.GetFileName(Path.GetDirectoryName(path))`; for a path that names a directory, `Path.GetFileName(Path.TrimEndingDirectorySeparator(path))` |
| `FilePathUtils.GetInvalidPathCharsForPlatform()` | `Path.GetInvalidPathChars()`, or `FileNameExtensions` for portable checks |
| `FilePathUtils.GetMaxPathLengthForPlatform()` | None. .NET supports long paths on Windows, and the 260 and 4096 values of Novutils 1.x were not real limits; `IsValidFileName` checks the 255-byte limit of each name |
| `FilePathUtils.RetrieveApplicationDataFolder()`, `RetrieveCommonApplicationDataFolder()` | `Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), company, product)`, with `CommonApplicationData` for the shared folder; `AppInfo.Company` and `AppInfo.ProductName` in the Viga package give them for the application |
