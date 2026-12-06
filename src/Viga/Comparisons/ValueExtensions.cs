using System.Numerics;

namespace Viga.Comparisons;

/// <summary>
///     Extension members that replace a value when it is out of bounds or unwanted: <c>NotLessThan</c>,
///     <c>NotGreaterThan</c>, <c>NotEqualTo</c>, <c>NotZero</c> and their variants. The comparisons work
///     with any comparable type (numbers, dates, strings...).
/// </summary>
/// <remarks>
///     Comparisons use <see cref="Comparer{T}.Default" />, which orders <see cref="double.NaN" /> below
///     every number: <c>double.NaN.NotLessThan(0)</c> gives <c>0</c>, but <c>double.NaN.NotGreaterThan(10)</c>
///     keeps <c>NaN</c>. Check <see cref="double.IsNaN(double)" /> first when NaN can occur. For strings,
///     <see cref="Comparer{T}.Default" /> compares with the current culture (<c>"ch"</c> sorts after
///     <c>"d"</c> in cs-CZ), so bounds on strings can differ between machines.
/// </remarks>
public static class ValueExtensions
{
    /// <typeparam name="T">A numeric type.</typeparam>
    /// <param name="value">The value.</param>
    extension<T>(T value)
        where T : INumberBase<T>
    {
        /// <summary>
        ///     Returns <paramref name="replacement" /> when the value is zero; otherwise the value.
        /// </summary>
        /// <param name="replacement">The value to use instead of zero.</param>
        /// <returns>The value, or <paramref name="replacement" /> if the value is zero.</returns>
        public T NotZero(T replacement)
        {
            return T.IsZero(value) ? replacement : value;
        }
    }

    /// <typeparam name="T">A signed numeric type.</typeparam>
    /// <param name="value">The value.</param>
    extension<T>(T value)
        where T : ISignedNumber<T>
    {
        /// <summary>
        ///     Returns <c>-1</c> when the value is zero; otherwise the value. Unsigned types must use
        ///     <see cref="NotZero{T}(T, T)" /> with an explicit replacement.
        /// </summary>
        /// <returns>The value, or <c>-1</c> if the value is zero.</returns>
        public T NotZero()
        {
            return value.NotZero(T.NegativeOne);
        }
    }

    /// <typeparam name="T">A type with value equality.</typeparam>
    /// <param name="value">The value.</param>
    extension<T>(T value)
        where T : IEquatable<T>
    {
        /// <summary>
        ///     Returns <paramref name="alternateValue" /> when the value equals <paramref name="unwantedValue" />;
        ///     otherwise the value.
        /// </summary>
        /// <param name="unwantedValue">The value to replace.</param>
        /// <param name="alternateValue">The value to use instead.</param>
        /// <returns>The value, or <paramref name="alternateValue" />.</returns>
        public T NotEqualTo(T unwantedValue, T alternateValue)
        {
            return EqualityComparer<T>.Default.Equals(value, unwantedValue) ? alternateValue : value;
        }
    }

    /// <typeparam name="T">A comparable type.</typeparam>
    /// <param name="value">The value.</param>
    extension<T>(T value)
        where T : IComparable<T>
    {
        /// <summary>
        ///     Raises the value to <paramref name="minimum" /> when it is lower (a lower bound).
        /// </summary>
        /// <param name="minimum">The lowest allowed value.</param>
        /// <returns>The value, or <paramref name="minimum" /> if the value is lower.</returns>
        public T NotLessThan(T minimum)
        {
            return value.NotLessThan(minimum, minimum);
        }

        /// <summary>
        ///     Returns <paramref name="alternateValue" /> when the value is lower than <paramref name="minimum" />.
        /// </summary>
        /// <param name="minimum">The lowest allowed value.</param>
        /// <param name="alternateValue">The value to use when the value is lower.</param>
        /// <returns>The value, or <paramref name="alternateValue" />.</returns>
        public T NotLessThan(T minimum, T alternateValue)
        {
            return Comparer<T>.Default.Compare(value, minimum) < 0 ? alternateValue : value;
        }

        /// <summary>
        ///     Returns <paramref name="alternateValue" /> when the value is lower than or equal to
        ///     <paramref name="limit" />.
        /// </summary>
        /// <param name="limit">The value the result must exceed.</param>
        /// <param name="alternateValue">The value to use otherwise.</param>
        /// <returns>The value, or <paramref name="alternateValue" />.</returns>
        public T NotLessThanOrEqualTo(T limit, T alternateValue)
        {
            return Comparer<T>.Default.Compare(value, limit) <= 0 ? alternateValue : value;
        }

        /// <summary>
        ///     Lowers the value to <paramref name="maximum" /> when it is higher (an upper bound).
        /// </summary>
        /// <param name="maximum">The highest allowed value.</param>
        /// <returns>The value, or <paramref name="maximum" /> if the value is higher.</returns>
        public T NotGreaterThan(T maximum)
        {
            return value.NotGreaterThan(maximum, maximum);
        }

        /// <summary>
        ///     Returns <paramref name="alternateValue" /> when the value is higher than <paramref name="maximum" />.
        /// </summary>
        /// <param name="maximum">The highest allowed value.</param>
        /// <param name="alternateValue">The value to use when the value is higher.</param>
        /// <returns>The value, or <paramref name="alternateValue" />.</returns>
        public T NotGreaterThan(T maximum, T alternateValue)
        {
            return Comparer<T>.Default.Compare(value, maximum) > 0 ? alternateValue : value;
        }

        /// <summary>
        ///     Returns <paramref name="alternateValue" /> when the value is higher than or equal to
        ///     <paramref name="limit" />.
        /// </summary>
        /// <param name="limit">The value the result must stay below.</param>
        /// <param name="alternateValue">The value to use otherwise.</param>
        /// <returns>The value, or <paramref name="alternateValue" />.</returns>
        public T NotGreaterThanOrEqualTo(T limit, T alternateValue)
        {
            return Comparer<T>.Default.Compare(value, limit) >= 0 ? alternateValue : value;
        }
    }
}
