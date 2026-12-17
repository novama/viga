# Viga.IO

[![NuGet](https://img.shields.io/nuget/v/Viga.IO?logo=nuget&label=NuGet)](https://www.nuget.org/packages/Viga.IO)
![.NET 10](https://img.shields.io/badge/.NET-10-512BD4?logo=dotnet)
![Platforms Windows | Linux | macOS](https://img.shields.io/badge/Platforms-Windows%20%7C%20Linux%20%7C%20macOS-0078D4)

Checksums, portable paths, file availability, directory watching, atomic writes and file claims
for .NET applications.

## Requirements

.NET 10.

## Installation

```shell
dotnet add package Viga.IO
```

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

## Usage and limits

- Watcher handlers run sequentially in the background. Recovery can report a file again, so handlers
  must tolerate duplicate work; use `FileClaim` when several consumers share an inbox.
- File claims require the claim directory and inbox on the same volume. Files left in processing
  after a crash need an application recovery policy.
- On Linux and macOS, file locks are advisory. Readiness uses a quiet period and cannot guarantee
  that a non-.NET writer has finished. Use atomic writes when you control the producer.
- Configure periodic rescans for network shares. See the guide for queue limits, recovery and events.

## Documentation

- [Usage guide](https://github.com/novama/viga/blob/main/docs/packages/io.md)
- [Changes and migration](https://github.com/novama/viga/blob/main/src/Viga.IO/CHANGELOG.md)

## Support and license

Report bugs or ask questions through [GitHub issues](https://github.com/novama/viga/issues).
For security reports, follow the [security policy](https://github.com/novama/viga/blob/main/SECURITY.md).
Licensed under [MIT](https://github.com/novama/viga/blob/main/LICENSE).
