using System.Buffers.Binary;
using System.Globalization;
using System.Security.Cryptography;

namespace Viga.Security;

/// <summary>
///     Cryptographically secure random values for codes, tokens and other security-sensitive uses,
///     built on <see cref="RandomNumberGenerator" />.
/// </summary>
/// <remarks>
///     <para>
///         For needs that .NET covers directly, use it: <see cref="RandomNumberGenerator.GetString" />
///         (custom alphabet), <see cref="RandomNumberGenerator.GetHexString(int, bool)" />,
///         <see cref="RandomNumberGenerator.GetBytes(int)" />, <see cref="RandomNumberGenerator.Shuffle{T}(Span{T})" />
///         and <see cref="Guid.NewGuid" />.
///     </para>
///     <para>All members are thread-safe.</para>
/// </remarks>
public static class RandomGenerator
{
    /// <summary>The 62 ASCII letters and digits: <c>A–Z</c>, <c>a–z</c> and <c>0–9</c>.</summary>
    public const string AlphanumericCharacters = "ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789";

    /// <summary>The 52 ASCII letters: <c>A–Z</c> and <c>a–z</c>.</summary>
    public const string AlphabeticCharacters = "ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz";

    /// <summary>The ten digits <c>0–9</c>.</summary>
    public const string NumericCharacters = "0123456789";

    /// <summary>
    ///     Gets a random integer between <paramref name="minValue" /> and <paramref name="maxValue" />,
    ///     both included. Unlike <see cref="RandomNumberGenerator.GetInt32(int, int)" />, the upper bound is
    ///     inclusive, so <see cref="int.MaxValue" /> can be returned.
    /// </summary>
    /// <param name="minValue">The lowest possible value.</param>
    /// <param name="maxValue">The highest possible value.</param>
    /// <returns>A uniformly distributed value in the range.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="minValue" /> is greater than <paramref name="maxValue" />.</exception>
    public static int GetInt32Inclusive(int minValue, int maxValue)
    {
        ArgumentOutOfRangeException.ThrowIfGreaterThan(minValue, maxValue);

        if (maxValue < int.MaxValue)
        {
            return RandomNumberGenerator.GetInt32(minValue, maxValue + 1);
        }

        if (minValue > int.MinValue)
        {
            return RandomNumberGenerator.GetInt32(minValue - 1, maxValue) + 1;
        }

        Span<byte> bytes = stackalloc byte[sizeof(int)];
        RandomNumberGenerator.Fill(bytes);
        return BinaryPrimitives.ReadInt32LittleEndian(bytes);
    }

    /// <summary>
    ///     Generates a random number between <paramref name="fromNumber" /> and <paramref name="toNumber" />
    ///     (both included) as text, for one-time codes and similar.
    /// </summary>
    /// <param name="fromNumber">The lowest possible number.</param>
    /// <param name="toNumber">The highest possible number.</param>
    /// <returns>The number as plain digits, such as <c>4821</c>.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="fromNumber" /> is greater than <paramref name="toNumber" />.</exception>
    public static string GetNumericCode(int fromNumber, int toNumber)
    {
        return GetNumericCode(fromNumber, toNumber, "D");
    }

    /// <summary>
    ///     Generates a random number between <paramref name="fromNumber" /> and <paramref name="toNumber" />
    ///     (both included) as text in the given format, with the invariant culture: <c>"D6"</c> pads to six
    ///     digits (<c>004821</c>).
    /// </summary>
    /// <param name="fromNumber">The lowest possible number.</param>
    /// <param name="toNumber">The highest possible number.</param>
    /// <param name="format">A numeric format string, such as <c>"D6"</c>.</param>
    /// <returns>The formatted number.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="format" /> is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="fromNumber" /> is greater than <paramref name="toNumber" />.</exception>
    /// <exception cref="FormatException"><paramref name="format" /> is not a valid numeric format.</exception>
    public static string GetNumericCode(int fromNumber, int toNumber, string format)
    {
        ArgumentNullException.ThrowIfNull(format);

        return GetInt32Inclusive(fromNumber, toNumber).ToString(format, CultureInfo.InvariantCulture);
    }

    /// <summary>
    ///     Generates a random string of <see cref="AlphanumericCharacters" />.
    /// </summary>
    /// <param name="length">The number of characters.</param>
    /// <returns>The random string.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="length" /> is zero or negative.</exception>
    public static string GetAlphanumericString(int length)
    {
        return GenerateFrom(AlphanumericCharacters, length);
    }

    /// <summary>
    ///     Generates a random string of <see cref="AlphabeticCharacters" />.
    /// </summary>
    /// <param name="length">The number of characters.</param>
    /// <returns>The random string.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="length" /> is zero or negative.</exception>
    public static string GetAlphabeticString(int length)
    {
        return GenerateFrom(AlphabeticCharacters, length);
    }

    /// <summary>
    ///     Generates a random string of digits; unlike a number it may start with zeros.
    /// </summary>
    /// <param name="length">The number of digits.</param>
    /// <returns>The random digits.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="length" /> is zero or negative.</exception>
    public static string GetNumericString(int length)
    {
        return GenerateFrom(NumericCharacters, length);
    }

    /// <summary>
    ///     Generates a random boolean with equal probability for each value.
    /// </summary>
    /// <returns><see langword="true" /> or <see langword="false" />.</returns>
    public static bool GetBoolean()
    {
        return RandomNumberGenerator.GetInt32(2) == 1;
    }

    /// <summary>
    ///     Generates a random double in <c>[0, 1)</c> with 53 bits of randomness (every representable step).
    /// </summary>
    /// <returns>A value from 0 (included) to 1 (excluded).</returns>
    public static double GetDouble()
    {
        Span<byte> bytes = stackalloc byte[sizeof(ulong)];
        RandomNumberGenerator.Fill(bytes);
        return (BinaryPrimitives.ReadUInt64LittleEndian(bytes) >> 11) * (1.0 / (1UL << 53));
    }

    /// <summary>
    ///     Generates a random double from <paramref name="minValue" /> (included) to
    ///     <paramref name="maxValue" /> (excluded).
    /// </summary>
    /// <param name="minValue">The lowest possible value.</param>
    /// <param name="maxValue">The upper bound, never returned.</param>
    /// <returns>A value in <c>[minValue, maxValue)</c>.</returns>
    /// <exception cref="ArgumentOutOfRangeException">
    ///     A bound is not a finite number, or <paramref name="minValue" /> is not lower than <paramref name="maxValue" />.
    /// </exception>
    public static double GetDouble(double minValue, double maxValue)
    {
        if (!double.IsFinite(minValue))
        {
            throw new ArgumentOutOfRangeException(nameof(minValue), minValue, "The bound must be a finite number.");
        }

        if (!double.IsFinite(maxValue))
        {
            throw new ArgumentOutOfRangeException(nameof(maxValue), maxValue, "The bound must be a finite number.");
        }

        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(minValue, maxValue);

        // Weighted form instead of min + r * (max - min): the difference overflows to infinity for wide
        // ranges such as [double.MinValue, double.MaxValue].
        var fraction = GetDouble();
        var value = ((1 - fraction) * minValue) + (fraction * maxValue);

        // Rounding can land on or just outside a bound when the range is wide.
        return Math.Clamp(value, minValue, Math.BitDecrement(maxValue));
    }

    /// <summary>
    ///     Shuffles a list in place (Fisher–Yates) with secure random values, so every order is equally
    ///     likely. For arrays and spans use <see cref="RandomNumberGenerator.Shuffle{T}(Span{T})" />.
    /// </summary>
    /// <typeparam name="T">The item type.</typeparam>
    /// <param name="list">The list to shuffle.</param>
    /// <exception cref="ArgumentNullException"><paramref name="list" /> is null.</exception>
    /// <exception cref="NotSupportedException"><paramref name="list" /> is read-only.</exception>
    public static void Shuffle<T>(IList<T> list)
    {
        ArgumentNullException.ThrowIfNull(list);
        if (list.IsReadOnly && list is not T[])
        {
            throw new NotSupportedException("The list is read-only.");
        }

        for (var i = list.Count - 1; i > 0; i--)
        {
            var j = RandomNumberGenerator.GetInt32(i + 1);
            (list[i], list[j]) = (list[j], list[i]);
        }
    }

    private static string GenerateFrom(string characters, int length)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(length);

        return RandomNumberGenerator.GetString(characters, length);
    }
}
