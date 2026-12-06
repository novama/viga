using System.ComponentModel;
using System.Globalization;
using System.Reflection;
using Viga.Text;

namespace Viga.Reflection;

/// <summary>
///     Extension members for enumerations: descriptions, attributes, parsing and numeric conversion.
/// </summary>
public static class EnumExtensions
{
    /// <param name="value">The enumeration value.</param>
    extension(Enum value)
    {
        /// <summary>
        ///     Gets the text of the value's <see cref="DescriptionAttribute" />, or its name when it has none.
        /// </summary>
        /// <returns>The description, or the value's name.</returns>
        /// <exception cref="ArgumentNullException">The value is null.</exception>
        public string GetDescription()
        {
            ArgumentNullException.ThrowIfNull(value);

            var name = value.ToString();
            var description = GetFieldDescription(value.GetType().GetField(name));
            return !string.IsNullOrWhiteSpace(description) ? description : name;
        }

        /// <summary>
        ///     Determines whether the value's description (see <see cref="GetDescription" />) equals the
        ///     given text, ignoring case.
        /// </summary>
        /// <param name="description">The text to compare with.</param>
        /// <returns><see langword="true" /> if they match (ordinal, case-insensitive).</returns>
        /// <exception cref="ArgumentNullException">The value is null.</exception>
        /// <exception cref="ArgumentException"><paramref name="description" /> is null, empty or white space.</exception>
        public bool DescriptionEquals(string description)
        {
            ArgumentNullException.ThrowIfNull(value);
            ArgumentException.ThrowIfNullOrWhiteSpace(description);

            return string.Equals(value.GetDescription(), description, StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>
        ///     Splits the value's name into words for display, with the rules of
        ///     <see cref="StringExtensions.SplitCamelCaseIntoWords(string)" />: <c>FirstName</c> becomes
        ///     <c>First Name</c>, acronyms stay together (<c>HTTPStatus</c> becomes <c>HTTP Status</c>) and
        ///     underscores separate words (<c>Not_Set</c> becomes <c>Not Set</c>). A value that is not a
        ///     named constant is returned as its number (<c>-3</c>).
        /// </summary>
        /// <returns>The display name.</returns>
        /// <exception cref="ArgumentNullException">The value is null.</exception>
        public string GetFormattedName()
        {
            ArgumentNullException.ThrowIfNull(value);

            // Undefined values format as numbers, and "-" would otherwise be taken as a word separator.
            var name = value.ToString();
            return name.Length > 0 && (char.IsAsciiDigit(name[0]) || name[0] == '-')
                ? name
                : name.SplitCamelCaseIntoWords();
        }

        /// <summary>
        ///     Gets a custom attribute applied to the enumeration value.
        /// </summary>
        /// <typeparam name="TAttribute">The attribute type.</typeparam>
        /// <returns>The attribute, or <see langword="null" /> if the value has none (or is not a named constant).</returns>
        /// <exception cref="ArgumentNullException">The value is null.</exception>
        public TAttribute? GetAttribute<TAttribute>()
            where TAttribute : Attribute
        {
            ArgumentNullException.ThrowIfNull(value);

            var enumType = value.GetType();
            var name = Enum.GetName(enumType, value);
            // GetCustomAttribute throws AmbiguousMatchException when the attribute is applied more than once.
            return name is null ? null : enumType.GetField(name)?.GetCustomAttributes<TAttribute>(false).FirstOrDefault();
        }

        /// <summary>
        ///     Converts the value to <see cref="byte" />.
        /// </summary>
        /// <returns>The numeric value.</returns>
        /// <exception cref="ArgumentNullException">The value is null.</exception>
        /// <exception cref="InvalidCastException">The enum's underlying type is not <see cref="byte" />.</exception>
        public byte ToByte()
        {
            return (byte)ConvertEnum(value, typeof(byte));
        }

        /// <summary>
        ///     Converts the value to <see cref="short" />.
        /// </summary>
        /// <returns>The numeric value.</returns>
        /// <exception cref="ArgumentNullException">The value is null.</exception>
        /// <exception cref="InvalidCastException">The enum's underlying type is not <see cref="short" />.</exception>
        public short ToShort()
        {
            return (short)ConvertEnum(value, typeof(short));
        }

        /// <summary>
        ///     Converts the value to <see cref="int" />.
        /// </summary>
        /// <returns>The numeric value.</returns>
        /// <exception cref="ArgumentNullException">The value is null.</exception>
        /// <exception cref="InvalidCastException">The enum's underlying type is not <see cref="int" />.</exception>
        public int ToInt()
        {
            return (int)ConvertEnum(value, typeof(int));
        }

        /// <summary>
        ///     Converts the value to <see cref="long" />.
        /// </summary>
        /// <returns>The numeric value.</returns>
        /// <exception cref="ArgumentNullException">The value is null.</exception>
        /// <exception cref="InvalidCastException">The enum's underlying type is not <see cref="long" />.</exception>
        public long ToLong()
        {
            return (long)ConvertEnum(value, typeof(long));
        }
    }

    /// <param name="text">The text to parse.</param>
    extension(string text)
    {
        /// <summary>
        ///     Finds the constant of <typeparamref name="T" /> whose description (see
        ///     <see cref="GetDescription" />) equals the text.
        /// </summary>
        /// <typeparam name="T">The enumeration type.</typeparam>
        /// <param name="ignoreCase"><see langword="true" /> to compare ignoring case (ordinal).</param>
        /// <returns>The matching constant, or <see langword="null" /> if none matches.</returns>
        /// <exception cref="ArgumentException">The text is null, empty or white space.</exception>
        public T? ParseEnumFromDescription<T>(bool ignoreCase = false)
            where T : struct, Enum
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(text);

            var comparison = ignoreCase ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
            foreach (var constant in Enum.GetValues<T>())
            {
                if (string.Equals(text, constant.GetDescription(), comparison))
                {
                    return constant;
                }
            }

            return null;
        }

        /// <summary>
        ///     Finds the constant of <typeparamref name="T" /> with the given name (or numeric value). The
        ///     result must be a defined constant: <c>"99"</c> or <c>"Monday, Friday"</c> give
        ///     <see langword="null" /> for <see cref="DayOfWeek" />. For a <see cref="FlagsAttribute" />
        ///     enumeration, comma-separated names and numbers that combine defined flags are accepted,
        ///     including <c>"0"</c> (no flags) even when no constant is zero.
        /// </summary>
        /// <typeparam name="T">The enumeration type.</typeparam>
        /// <param name="ignoreCase"><see langword="true" /> to compare ignoring case.</param>
        /// <returns>The matching constant, or <see langword="null" /> if the text is not one.</returns>
        /// <exception cref="ArgumentException">The text is null, empty or white space.</exception>
        public T? ParseEnumFromName<T>(bool ignoreCase = false)
            where T : struct, Enum
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(text);

            if (!Enum.TryParse<T>(text, ignoreCase, out var result))
            {
                return null;
            }

            if (typeof(T).IsDefined(typeof(FlagsAttribute), false))
            {
                return IsCombinationOfDefinedFlags(result) ? result : null;
            }

            // Enum.TryParse ORs a comma-separated list even without [Flags]; "Monday, Friday" is not a day.
            return !text.Contains(',', StringComparison.Ordinal) && Enum.IsDefined(result) ? result : null;
        }
    }

    extension(Enum)
    {
        /// <summary>
        ///     Returns the description (see <see cref="GetDescription" />) of every constant of
        ///     <typeparamref name="T" />. Call it as <c>Enum.GetDescriptions&lt;T&gt;()</c>, next to
        ///     <see cref="Enum.GetValues{TEnum}" />.
        /// </summary>
        /// <typeparam name="T">The enumeration type.</typeparam>
        /// <returns>The descriptions, in the order of <see cref="Enum.GetValues{TEnum}" />.</returns>
        public static IReadOnlyList<string> GetDescriptions<T>()
            where T : struct, Enum
        {
            return Enum.GetValues<T>().Select(constant => constant.GetDescription()).ToArray();
        }

        /// <summary>
        ///     Returns the description (see <see cref="GetDescription" />) of every constant of an enumeration.
        ///     Call it as <c>Enum.GetDescriptions(type)</c> when the type is known only at run time.
        /// </summary>
        /// <param name="enumType">The enumeration type.</param>
        /// <returns>The descriptions, in the order of <see cref="Enum.GetValues(Type)" />.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="enumType" /> is null.</exception>
        /// <exception cref="ArgumentException"><paramref name="enumType" /> is not an enumeration.</exception>
        public static IReadOnlyList<string> GetDescriptions(Type enumType)
        {
            ArgumentNullException.ThrowIfNull(enumType);

            if (!enumType.IsEnum)
            {
                throw new ArgumentException("Type must be an enumeration.", nameof(enumType));
            }

            return Enum.GetValues(enumType).Cast<Enum>().Select(constant => constant.GetDescription()).ToArray();
        }
    }

    private static string GetFieldDescription(FieldInfo? field)
    {
        return field is not null && field.TryGetAttribute(out DescriptionAttribute? attribute)
            ? attribute.Description
            : string.Empty;
    }

    private static bool IsCombinationOfDefinedFlags<T>(T value)
        where T : struct, Enum
    {
        var allFlags = 0UL;
        foreach (var constant in Enum.GetValues<T>())
        {
            allFlags |= ToBits(constant);
        }

        return (ToBits(value) & ~allFlags) == 0;
    }

    private static ulong ToBits(Enum value)
    {
        return Type.GetTypeCode(value.GetType()) is TypeCode.Byte or TypeCode.UInt16 or TypeCode.UInt32
            or TypeCode.UInt64
            ? Convert.ToUInt64(value, CultureInfo.InvariantCulture)
            : unchecked((ulong)Convert.ToInt64(value, CultureInfo.InvariantCulture));
    }

    private static object ConvertEnum(Enum value, Type targetType)
    {
        ArgumentNullException.ThrowIfNull(value);

        var underlyingType = Enum.GetUnderlyingType(value.GetType());
        if (underlyingType != targetType)
        {
            throw new InvalidCastException(
                $"The underlying type of {value.GetType().Name} is {underlyingType.Name}, not {targetType.Name}.");
        }

        return Convert.ChangeType(value, targetType, CultureInfo.InvariantCulture);
    }
}
