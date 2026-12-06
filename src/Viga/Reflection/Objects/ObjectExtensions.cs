using System.Globalization;
using System.Reflection;

namespace Viga.Reflection.Objects;

/// <summary>
///     Late-bound extension members for any object: property comparison by name and conversion of loose
///     values (names or numbers) to enumeration constants.
/// </summary>
/// <remarks>
///     These members extend <see cref="object" />, so they live in their own namespace and appear only
///     where it is imported. A <see cref="Type" /> receiver is inspected as an object like any other,
///     not as the type it represents.
/// </remarks>
public static class ObjectExtensions
{
    /// <param name="instance">The object to inspect.</param>
    extension(object instance)
    {
        /// <summary>
        ///     Determines whether a public instance property with a public getter equals the given value.
        ///     Works for classes and boxed structs. Indexers are ignored. When a derived type hides a
        ///     property with <see langword="new" />, the property a C# caller sees is used: the most derived
        ///     public one, skipping non-public ones.
        /// </summary>
        /// <param name="propertyName">Name of the property (case-sensitive).</param>
        /// <param name="propertyValue">Value to compare with.</param>
        /// <returns>
        ///     <see langword="true" /> if the property exists, its type accepts <paramref name="propertyValue" />
        ///     and the values are equal; otherwise <see langword="false" />.
        /// </returns>
        /// <exception cref="ArgumentNullException">The object or <paramref name="propertyValue" /> is null.</exception>
        /// <exception cref="ArgumentException"><paramref name="propertyName" /> is null, empty or white space.</exception>
        /// <exception cref="TargetInvocationException">The property getter threw an exception.</exception>
        public bool IsPropertyEqualTo(string propertyName, object propertyValue)
        {
            ArgumentNullException.ThrowIfNull(instance);
            ArgumentException.ThrowIfNullOrWhiteSpace(propertyName);
            ArgumentNullException.ThrowIfNull(propertyValue);

            var property = FindPublicProperty(instance.GetType(), propertyName);
            if (property?.GetGetMethod() is null ||
                !property.PropertyType.IsAssignableFrom(propertyValue.GetType()))
            {
                return false;
            }

            return Equals(property.GetValue(instance), propertyValue);
        }
    }

    /// <param name="value">A value that may correspond to an enumeration constant (name or underlying number).</param>
    extension(object value)
    {
        /// <summary>
        ///     Returns the value as <typeparamref name="T" /> when it is a defined constant of that enumeration,
        ///     otherwise the first constant of <see cref="Enum.GetValues{TEnum}" /> (the lowest value,
        ///     compared as unsigned).
        /// </summary>
        /// <typeparam name="T">The enumeration type.</typeparam>
        /// <returns>The matching constant or the first constant.</returns>
        /// <exception cref="ArgumentNullException">The value is null.</exception>
        /// <exception cref="ArgumentException">The value is not defined and <typeparamref name="T" /> has no constants.</exception>
        public T GetEnumValueOrDefault<T>()
            where T : struct, Enum
        {
            ArgumentNullException.ThrowIfNull(value);
            return (T)ResolveEnumValue(value, typeof(T), null, null)!;
        }

        /// <summary>
        ///     Returns the value as <typeparamref name="T" /> when it is a defined constant of that enumeration,
        ///     otherwise <paramref name="defaultValue" />.
        /// </summary>
        /// <typeparam name="T">The enumeration type.</typeparam>
        /// <param name="defaultValue">Value returned when no constant matches.</param>
        /// <returns>The matching constant or <paramref name="defaultValue" />.</returns>
        /// <exception cref="ArgumentNullException">The value is null.</exception>
        public T GetEnumValueOrDefault<T>(T defaultValue)
            where T : struct, Enum
        {
            ArgumentNullException.ThrowIfNull(value);
            return (T)ResolveEnumValue(value, typeof(T), defaultValue, null)!;
        }

        /// <summary>
        ///     Returns the value as a constant of <paramref name="enumType" /> when it is defined there,
        ///     otherwise the first constant of <see cref="Enum.GetValues(Type)" /> (the lowest value, compared
        ///     as unsigned).
        /// </summary>
        /// <param name="enumType">The enumeration type.</param>
        /// <returns>The matching constant or the first constant.</returns>
        /// <exception cref="ArgumentNullException">The value or <paramref name="enumType" /> is null.</exception>
        /// <exception cref="ArgumentException">
        ///     <paramref name="enumType" /> is not an enumeration, or the value is not defined and the
        ///     enumeration has no constants.
        /// </exception>
        public object? GetEnumValueOrDefault(Type enumType)
        {
            ArgumentNullException.ThrowIfNull(value);
            return ResolveEnumValue(value, enumType, null, nameof(enumType));
        }

        /// <summary>
        ///     Returns the value as a constant of <paramref name="enumType" /> when it is defined there,
        ///     otherwise <paramref name="defaultValue" />.
        /// </summary>
        /// <param name="enumType">The enumeration type.</param>
        /// <param name="defaultValue">Value returned when no constant matches; a <paramref name="enumType" /> or null.</param>
        /// <returns>The matching constant or <paramref name="defaultValue" />.</returns>
        /// <exception cref="ArgumentNullException">The value or <paramref name="enumType" /> is null.</exception>
        /// <exception cref="ArgumentException">
        ///     <paramref name="enumType" /> is not an enumeration, or <paramref name="defaultValue" /> is not
        ///     null and not a value of it.
        /// </exception>
        public object? GetEnumValueOrDefault(Type enumType, object? defaultValue)
        {
            ArgumentNullException.ThrowIfNull(value);
            return ResolveEnumValue(value, enumType, defaultValue, nameof(enumType));
        }
    }

    // Walks from the most derived type down, as C# name lookup does. GetProperties alone misses a public base
    // property hidden by a private "new" one, which C# callers still see.
    private static PropertyInfo? FindPublicProperty(Type type, string name)
    {
        for (var current = type; current is not null; current = current.BaseType)
        {
            var property = current
                .GetProperties(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly)
                .FirstOrDefault(candidate => candidate.Name == name && candidate.GetIndexParameters().Length == 0);
            if (property is not null)
            {
                return property;
            }
        }

        return null;
    }

    // enumTypeParameter is null for the generic overloads, which have no such parameter to name.
    private static object? ResolveEnumValue(object value, Type enumType, object? defaultValue, string? enumTypeParameter)
    {
        ArgumentNullException.ThrowIfNull(enumType);

        if (!enumType.IsEnum)
        {
            throw new ArgumentException("Type must be an enumeration.", enumTypeParameter);
        }

        if (defaultValue is not null && defaultValue.GetType() != enumType)
        {
            throw new ArgumentException($"The default value must be a {enumType.Name}.", nameof(defaultValue));
        }

        // Native integers are not IConvertible; widen them first.
        value = value switch
        {
            nint native => (long)native,
            nuint native => (ulong)native,
            _ => value,
        };

        if (IsDefinedConstant(enumType, value))
        {
            return value is string name ? Enum.Parse(enumType, name) : Enum.ToObject(enumType, value);
        }

        if (defaultValue is not null)
        {
            return defaultValue;
        }

        var constants = Enum.GetValues(enumType);
        return constants.Length > 0
            ? constants.GetValue(0)
            : throw new ArgumentException($"The enumeration {enumType.Name} has no constants.", enumTypeParameter);
    }

    private static bool IsDefinedConstant(Type enumType, object value)
    {
        if (value is string name)
        {
            return Enum.IsDefined(enumType, name);
        }


        var valueType = value.GetType();
        if (valueType.IsEnum)
        {
            return valueType == enumType && Enum.IsDefined(enumType, value);
        }

        var underlying = Enum.GetUnderlyingType(enumType);
        if (!IsIntegral(valueType))
        {
            return false;
        }

        try
        {
            var converted = Convert.ChangeType(value, underlying, CultureInfo.InvariantCulture);
            return Enum.IsDefined(enumType, converted);
        }
        catch (OverflowException)
        {
            return false;
        }
    }

    private static bool IsIntegral(Type type)
    {
        return Type.GetTypeCode(type) is TypeCode.SByte or TypeCode.Byte or TypeCode.Int16 or TypeCode.UInt16
            or TypeCode.Int32 or TypeCode.UInt32 or TypeCode.Int64 or TypeCode.UInt64;
    }
}
