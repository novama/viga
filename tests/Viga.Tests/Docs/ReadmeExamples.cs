using System.Diagnostics;
using System.Globalization;
using Viga;
using Viga.Diagnostics;
using Viga.Reflection;
using Viga.Security;
using Viga.Time;

// Outside the Viga namespace, like consumer code, so the README using directives are needed.
#pragma warning disable IDE0130 // Namespace does not match folder structure: intentional, see above.
namespace ReadmeSamples;
#pragma warning restore IDE0130

// The C# examples of src/Viga/README.md, line for line, so they always compile against the
// current API. ReadmeTests fails if a README code line is missing here: edit both together.
internal static class ReadmeExamples
{
    public static string QuickStart()
    {
        OperationResult<int> ParsePort(string text) =>
            int.TryParse(text, CultureInfo.InvariantCulture, out var port) && port is > 0 and < 65536
                ? OperationResult.Success(port)
                : OperationResult.Failure<int>(new OperationError("port.invalid", $"'{text}' is not a valid TCP port."));

        var message = ParsePort("8080").Match(
            port => $"Listening on {port}",
            errors => string.Join("; ", errors.Select(e => e.Message)));
        return message;
    }

    public static (DateRange Day, bool PaidSameDay, DateTime LastFriday) Dates(Invoice invoice, TimeProvider timeProvider)
    {
        var day = invoice.IssuedAt.GetDateRange(0, 0, DateRangeEnd.Exclusive); // [00:00, next 00:00)
        var paidSameDay = day.Contains(invoice.PaidAt);
        var lastFriday = timeProvider.LastDayOfWeekInTheCurrentMonth(DayOfWeek.Friday);
        return (day, paidSameDay, lastFriday);
    }

    public static async Task<string?> Processes(CancellationToken cancellationToken)
    {
        var result = await Process.RunAsync("git", ["rev-parse", "HEAD"], cancellationToken);
        var commit = result.Succeeded ? result.StandardOutput.Trim() : null;
        return commit;
    }

    public static (string Company, string Code) Metadata()
    {
        var app = AppInfo.FromEntryAssembly();
        Console.WriteLine($"{app.ProductName} {app.SemanticVersion} on .NET {app.DotNetVersion}");

        var company = typeof(Program).Assembly.Company;
        var code = RandomGenerator.GetNumericCode(0, 999_999, "D6"); // "004821"
        return (company, code);
    }
}

internal sealed record Invoice(DateTime IssuedAt, DateTime PaidAt);

internal sealed class Program;
