using System.Text;

namespace Viga.IO.Tests.Checksums;

// Shared inputs. The expected values in the tests that use them come from the specifications (check values
// for "123456789") and from the Novutils 1.x package, run on the same inputs, so that Viga keeps the same results.
internal static class ChecksumData
{
    public static readonly byte[] Check = Encoding.ASCII.GetBytes("123456789");

    // 64 pseudo-random bytes (System.Random with seed 20261203), fixed here so the tests do not depend on Random.
    public static readonly byte[] Random64 = Convert.FromHexString(
        "91FB559BF21529A22C0CC70BC85851648F79076BA0FF52F0174B85BEAFEAE521" +
        "1BFF4CFCAFE33CFB5A3F4B57320F9064D6BFAA7B08994D91A96483A7906BF341");

    public static readonly byte[] Random13 = Random64[..13];

    public static byte[] RandomBytes(int length, int seed)
    {
        var bytes = new byte[length];
        new Random(seed).NextBytes(bytes);
        return bytes;
    }
}
