using System.Globalization;
using System.Text;
using Viga.Text;
using Viga.Time;

namespace Viga.Tests.Text;

public class ConstantsTests
{
    [Theory]
    [InlineData(EncodingNames.Utf8, 65001)]
    [InlineData(EncodingNames.Utf16, 1200)]
    [InlineData(EncodingNames.Utf32, 12000)]
    [InlineData(EncodingNames.Unicode, 1200)]
    [InlineData(EncodingNames.Ascii, 20127)]
    public void EncodingNames_ResolveToTheExpectedEncoding(string name, int codePage)
    {
        Encoding.GetEncoding(name).CodePage.ShouldBe(codePage);
    }

    [Theory]
    [InlineData(DateTimeFormats.ShortDate, "2026-12-01")]
    [InlineData(DateTimeFormats.ShortTime12, "03:45 PM")]
    [InlineData(DateTimeFormats.ShortTime24, "15:45")]
    [InlineData(DateTimeFormats.DateTime24, "2026-12-01 15:45:30")]
    [InlineData(DateTimeFormats.DateTime12, "2026-12-01 03:45:30 PM")]
    [InlineData(DateTimeFormats.FileNameTimestamp, "20261201_154530")]
    public void DateTimeFormats_FormatAsDocumented(string format, string expected)
    {
        var moment = new DateTime(2026, 12, 1, 15, 45, 30, DateTimeKind.Unspecified);

        moment.ToString(format, CultureInfo.InvariantCulture).ShouldBe(expected);
    }
}
