using System.Text;
using Microsoft.Extensions.Logging;
using Viga.IO.Checksums;
using Viga.IO.FileSystem;

// Outside the Viga namespace, like consumer code, so the README using directives are needed.
#pragma warning disable IDE0130 // Namespace does not match folder structure: intentional, see above.
namespace ReadmeSamples;
#pragma warning restore IDE0130

// The C# examples of src/Viga.IO/README.md, line for line, so they always compile against the
// current API. ReadmeTests fails if a README code line is missing here: edit both together.
internal static class ReadmeExamples
{
    public static (ushort ModbusCrc, uint Adler, ushort Check) QuickStart()
    {
        byte[] frame = [0x01, 0x03, 0x00, 0x00, 0x00, 0x0A];

        var modbusCrc = Crc16.HashToUInt16(frame, Crc16Variant.Modbus); // 0xCDC5
        var adler = Adler32.HashToUInt32("Wikipedia"u8);                  // 0x11E60398

        var crc = new Crc16(Crc16Variant.Ibm3740);
        crc.Append("12345"u8);
        crc.Append("6789"u8);
        var check = crc.GetCurrentHashAsUInt16();                       // 0x29B1
        return (modbusCrc, adler, check);
    }

    public static async Task<List<string>> WatchAsync(string inbox, ILogger<FileWatcher> logger)
    {
        var imported = new List<string>();
        var firstImport = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        Task ImportAsync(string path, CancellationToken cancellationToken)
        {
            imported.Add(path);
            firstImport.TrySetResult();
            return Task.CompletedTask;
        }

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
        await firstImport.Task.WaitAsync(TimeSpan.FromSeconds(30));
        return imported;
    }

    public static async Task<string?> ProduceAndClaimAsync(
        string inbox, string processing, string done, string csv, CancellationToken cancellationToken)
    {
        string? imported = null;
        async Task ImportAsync(string path, CancellationToken token) => imported = await File.ReadAllTextAsync(path, token);
        var change = new FileChange(FileChangeKind.Ready, Path.Combine(inbox, "orders.csv"));

        // Producer: readers and watchers never see a half-written file.
        await AtomicFile.WriteAllTextAsync(Path.Combine(inbox, "orders.csv"), csv, Encoding.UTF8, cancellationToken);

        // Consumer: of the handlers and processes that see the file, exactly one claims it.
        if (FileClaim.TryClaim(change.FullPath, processing, out var claimed))
        {
            await ImportAsync(claimed, cancellationToken);
            File.Move(claimed, Path.Combine(done, Path.GetFileName(claimed)));
        }

        return imported;
    }
}
