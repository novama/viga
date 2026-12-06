# Platform notes

What Windows, Linux and macOS actually did when probed while building Viga. Each entry says what
was measured, where, and what the code does about it. Measured on .NET 10 (10.0.15 for the most
recent probes): Windows 11, Linux under WSL 2, and an Intel Mac with macOS 15. Probe again before
relying on an entry after a major runtime or operating-system update.

## File system notifications (`FileSystemWatcher`)

| Behavior | Windows | Linux | macOS | What Viga does |
| --- | --- | --- | --- | --- |
| A slow handler on the system thread overflows the system buffer | Yes: with a 20 ms handler, 60 of 1,500 new files were reported | — | — | `FileWatcher` only filters and queues on the system thread; handlers run one at a time on a background task. All 1,500 are reported |
| A burst of 1,000 new files with the largest buffer (64 KB), handlers on their own task | Locally, 2 CPUs: all reported, 3 of 3 runs. GitHub-hosted runner: the system overflowed (110 reported, one watcher error) | — | — | The overflow is raised as `Error`, as documented. The test of this case is skipped on GitHub Actions |
| A rename arrives as `Deleted` plus `Created` | No | No | Sometimes | Tests accept the split rename on macOS |
| A new file is reported as created again after later writes | Never | Never | Written again 2 s after creation: 8 of 8 rounds; 10 s: 5 of 8; 30 s and 60 s: none. In a burst, about one file in eight | `CreatedEntries` drops a repeated `Created` until a `Deleted` or `Renamed`, for a minute after the last report |
| Content created at once in a new subdirectory (`IncludeSubdirectories`) | Reported | Missed: 50 of 50 rounds for a file written into a directory created inside a new directory | Reported | On Linux, each new directory is listed right after .NET starts watching it, as inotify(7) advises; what is found is reported as `Created` |
| Enabling a watcher | About 0.05 ms | — | About 0.1 s | Start/stop stress tests stop on a time budget |
| Enabling a watcher on a missing directory | Raises `Error` | Raises `Error` | Throws `DirectoryNotFoundException` | Wrapped as the documented `FileNotFoundException` |
| The watched directory is deleted, moved or replaced | Delete reported, move not | Nothing reported | Reported by a watcher on the parent | `FileWatcher` also watches the parent directory |
| A parent of the watched directory is deleted or moved | Moving it is refused (`IOException`) | Nothing reported; inotify keeps following the moved directory | Nothing reported: 60 of 60 tries without other activity, 26 of 30 with other watchers busy | `DirectoryCheckInterval` (2 s by default) checks that the directory is still at its path |
| Directory creation time as identity | A directory made again at once keeps the old time | Changes with the contents | Stable across content changes; changes when the directory is made again | The creation time is compared only on macOS |

## Files used as queues

- **Rename as a claim (Windows).** When several processes rename the same file into a claim
  directory at once, more than one rename can report success. `FileClaim` first takes an exclusive
  lock file for the item, which the system releases even if the process crashes.
- **`FileShare` is advisory on Linux and macOS.** Only Windows enforces sharing modes; elsewhere
  .NET uses advisory locks, which other .NET programs honor and other programs may ignore.
  `FileAvailability` and the `FileReady` documentation say so.

## Camera capture (OpenCvSharp 4.14)

- **Windows.** The order of DirectShow's video input list matches the indexes of OpenCV's
  DirectShow backend, so `CameraDevices.List()` indexes can be passed to OpenCV. DirectShow opened a
  camera in about 1.3 s; Media Foundation took 9.3 s on first open, so capture uses DirectShow.
- **Linux.** The official `linux-x64` runtime needs GTK 3 (`libgtk-3-0`) even without a window.
  Capture devices are the video4linux nodes whose `index` file is `0`.
- **macOS (Intel).** The `osx.x64` runtime links `libavif.16.dylib` at a Homebrew path. Homebrew
  moved Intel Macs to its lowest support tier in September 2026 and the formula failed to build
  there; MacPorts installs libavif under `/opt/local/lib`, which the loader finds with
  `DYLD_FALLBACK_LIBRARY_PATH=/opt/local/lib:/usr/local/lib:/usr/lib`. There is no device list on
  macOS; cameras are opened by index.
- The `.slim` runtimes do not include video capture (`videoio`).
