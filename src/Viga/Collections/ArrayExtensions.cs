using System.Runtime.CompilerServices;

namespace Viga.Collections;

/// <summary>
///     Extension members for arrays: range validation, copying, combining, sequence search and
///     comparison.
/// </summary>
public static class ArrayExtensions
{
    /// <typeparam name="T">The element type.</typeparam>
    /// <param name="array">The array.</param>
    extension<T>(T[] array)
    {
        /// <summary>
        ///     Throws when <paramref name="startIndex" /> and <paramref name="length" /> do not describe a range
        ///     inside the array. Use it at the top of methods that take an array, an offset and a count; like
        ///     <see cref="ArgumentOutOfRangeException.ThrowIfNegative{T}(T, string)" />, the exception names the
        ///     caller's own arguments (a <see langword="null" /> array is reported as <c>array</c>).
        /// </summary>
        /// <param name="startIndex">The start of the range; may equal the array length for an empty range.</param>
        /// <param name="length">The length of the range.</param>
        /// <param name="startIndexName">Filled in by the compiler with the expression passed as <paramref name="startIndex" />.</param>
        /// <param name="lengthName">Filled in by the compiler with the expression passed as <paramref name="length" />.</param>
        /// <exception cref="ArgumentNullException">The array is null.</exception>
        /// <exception cref="ArgumentOutOfRangeException">The range is negative or exceeds the array.</exception>
        /// <example>
        ///     <code>
        ///     buffer.ThrowIfRangeInvalid(offset, count); // ParamName is "offset" or "count"
        ///     </code>
        /// </example>
        public void ThrowIfRangeInvalid(int startIndex, int length,
            [CallerArgumentExpression(nameof(startIndex))] string? startIndexName = null,
            [CallerArgumentExpression(nameof(length))] string? lengthName = null)
        {
            ArgumentNullException.ThrowIfNull(array);
            ArgumentOutOfRangeException.ThrowIfNegative(startIndex, startIndexName);
            ArgumentOutOfRangeException.ThrowIfNegative(length, lengthName);
            ArgumentOutOfRangeException.ThrowIfGreaterThan(startIndex, array.Length, startIndexName);
            ArgumentOutOfRangeException.ThrowIfGreaterThan(length, array.Length - startIndex, lengthName);
        }

        /// <summary>
        ///     Copies up to <paramref name="length" /> elements starting at <paramref name="startIndex" /> into a
        ///     new array. Unlike slicing, a length past the end is clamped to the elements available.
        /// </summary>
        /// <param name="startIndex">The index of the first element; may equal the array length.</param>
        /// <param name="length">The maximum number of elements to copy.</param>
        /// <returns>A new array with the copied elements.</returns>
        /// <exception cref="ArgumentNullException">The array is null.</exception>
        /// <exception cref="ArgumentOutOfRangeException">
        ///     An argument is negative, or <paramref name="startIndex" /> is past the end of the array.
        /// </exception>
        public T[] Copy(int startIndex, int length)
        {
            ArgumentNullException.ThrowIfNull(array);
            ArgumentOutOfRangeException.ThrowIfNegative(startIndex);
            ArgumentOutOfRangeException.ThrowIfNegative(length);
            ArgumentOutOfRangeException.ThrowIfGreaterThan(startIndex, array.Length);

            return array.AsSpan(startIndex, Math.Min(length, array.Length - startIndex)).ToArray();
        }

        /// <summary>
        ///     Creates a new array with the elements of this array followed by those of each of
        ///     <paramref name="others" />, in order.
        /// </summary>
        /// <param name="others">The arrays to append.</param>
        /// <returns>The combined array.</returns>
        /// <exception cref="ArgumentNullException">The array or any of <paramref name="others" /> is null.</exception>
        public T[] Combine(params ReadOnlySpan<T[]> others)
        {
            ArgumentNullException.ThrowIfNull(array);

            var size = array.Length;
            foreach (var other in others)
            {
                ArgumentNullException.ThrowIfNull(other, nameof(others));
                size = checked(size + other.Length);
            }

            var combined = new T[size];
            array.CopyTo(combined, 0);
            var offset = array.Length;
            foreach (var other in others)
            {
                other.CopyTo(combined, offset);
                offset += other.Length;
            }

            return combined;
        }

        /// <summary>
        ///     Creates a new array with a range of this array followed by a range of <paramref name="other" />.
        /// </summary>
        /// <param name="sourceOffset">The start of the range in this array.</param>
        /// <param name="sourceCount">The number of elements to take from this array.</param>
        /// <param name="other">The second array.</param>
        /// <param name="otherOffset">The start of the range in <paramref name="other" />.</param>
        /// <param name="otherCount">The number of elements to take from <paramref name="other" />.</param>
        /// <returns>The combined array.</returns>
        /// <exception cref="ArgumentNullException">The array or <paramref name="other" /> is null.</exception>
        /// <exception cref="ArgumentOutOfRangeException">A range is negative or exceeds its array.</exception>
        public T[] Combine(int sourceOffset, int sourceCount, T[] other, int otherOffset, int otherCount)
        {
            array.ThrowIfRangeInvalid(sourceOffset, sourceCount);
            ArgumentNullException.ThrowIfNull(other);
            other.ThrowIfRangeInvalid(otherOffset, otherCount);

            var combined = new T[checked(sourceCount + otherCount)];
            Array.Copy(array, sourceOffset, combined, 0, sourceCount);
            Array.Copy(other, otherOffset, combined, sourceCount, otherCount);
            return combined;
        }
    }

    /// <typeparam name="T">The element type.</typeparam>
    /// <param name="array">The array to search.</param>
    extension<T>(T[] array)
        where T : IEquatable<T>
    {
        /// <summary>
        ///     Finds the first occurrence of <paramref name="sequenceToFind" /> in the array.
        /// </summary>
        /// <param name="sequenceToFind">The elements to find, in order.</param>
        /// <returns>The index where the sequence starts, or <c>-1</c>.</returns>
        /// <exception cref="ArgumentNullException">The array or <paramref name="sequenceToFind" /> is null.</exception>
        /// <exception cref="ArgumentException"><paramref name="sequenceToFind" /> is empty.</exception>
        public int IndexOfSequence(T[] sequenceToFind)
        {
            ArgumentNullException.ThrowIfNull(array);

            return array.IndexOfSequence(sequenceToFind, 0, array.Length);
        }

        /// <summary>
        ///     Finds the first occurrence of <paramref name="sequenceToFind" /> at or after
        ///     <paramref name="startIndex" />.
        /// </summary>
        /// <param name="sequenceToFind">The elements to find, in order.</param>
        /// <param name="startIndex">The index to start searching from.</param>
        /// <returns>The index (in the whole array) where the sequence starts, or <c>-1</c>.</returns>
        /// <exception cref="ArgumentNullException">The array or <paramref name="sequenceToFind" /> is null.</exception>
        /// <exception cref="ArgumentException"><paramref name="sequenceToFind" /> is empty.</exception>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="startIndex" /> is outside the array.</exception>
        public int IndexOfSequence(T[] sequenceToFind, int startIndex)
        {
            ArgumentNullException.ThrowIfNull(array);
            ArgumentOutOfRangeException.ThrowIfGreaterThan(startIndex, array.Length);

            return array.IndexOfSequence(sequenceToFind, startIndex, array.Length - startIndex);
        }

        /// <summary>
        ///     Finds the first occurrence of <paramref name="sequenceToFind" /> entirely inside the range that
        ///     starts at <paramref name="startIndex" /> and spans <paramref name="length" /> elements.
        /// </summary>
        /// <param name="sequenceToFind">The elements to find, in order.</param>
        /// <param name="startIndex">The start of the range to search.</param>
        /// <param name="length">The length of the range to search.</param>
        /// <returns>The index (in the whole array) where the sequence starts, or <c>-1</c>.</returns>
        /// <exception cref="ArgumentNullException">The array or <paramref name="sequenceToFind" /> is null.</exception>
        /// <exception cref="ArgumentException"><paramref name="sequenceToFind" /> is empty.</exception>
        /// <exception cref="ArgumentOutOfRangeException">The range is negative or exceeds the array.</exception>
        public int IndexOfSequence(T[] sequenceToFind, int startIndex, int length)
        {
            array.ThrowIfRangeInvalid(startIndex, length);
            ArgumentNullException.ThrowIfNull(sequenceToFind);
            if (sequenceToFind.Length == 0)
            {
                throw new ArgumentException("The sequence to find is empty.", nameof(sequenceToFind));
            }

            var index = array.AsSpan(startIndex, length).IndexOf(sequenceToFind);
            return index < 0 ? -1 : startIndex + index;
        }
    }

    /// <typeparam name="T">The element type.</typeparam>
    /// <param name="source">The first array; <see langword="null" /> sorts before any array.</param>
    extension<T>(T[]? source)
        where T : IComparable<T>?
    {
        /// <summary>
        ///     Compares two arrays: <see langword="null" /> sorts first, then the shorter array, then the first
        ///     element that differs decides. Unlike lexicographic comparison, length is compared first.
        /// </summary>
        /// <param name="other">The second array.</param>
        /// <returns>A negative number, zero or a positive number, as <see cref="IComparable{T}.CompareTo" />.</returns>
        public int CompareTo(T[]? other)
        {
            if (source is null || other is null)
            {
                return CompareNulls(source, other);
            }

            return source.Length != other.Length
                ? source.Length.CompareTo(other.Length)
                : source.CompareTo(0, other, 0, source.Length);
        }

        /// <summary>
        ///     Compares <paramref name="count" /> elements of two arrays from the given offsets; the first
        ///     element that differs decides. <see langword="null" /> sorts before any array.
        /// </summary>
        /// <param name="sourceOffset">The start of the range in this array.</param>
        /// <param name="other">The second array.</param>
        /// <param name="otherOffset">The start of the range in <paramref name="other" />.</param>
        /// <param name="count">The number of elements to compare.</param>
        /// <returns>A negative number, zero or a positive number, as <see cref="IComparable{T}.CompareTo" />.</returns>
        /// <exception cref="ArgumentOutOfRangeException">A range is negative or exceeds its array.</exception>
        public int CompareTo(int sourceOffset, T[]? other, int otherOffset, int count)
        {
            if (source is null || other is null)
            {
                return CompareNulls(source, other);
            }

            source.ThrowIfRangeInvalid(sourceOffset, count);
            other.ThrowIfRangeInvalid(otherOffset, count);

            for (var i = 0; i < count; i++)
            {
                // Comparer<T>.Default sorts null elements first instead of calling CompareTo on them.
                var comparison = Comparer<T>.Default.Compare(source[sourceOffset + i], other[otherOffset + i]);
                if (comparison != 0)
                {
                    return comparison;
                }
            }

            return 0;
        }
    }

    /// <typeparam name="T">The element type.</typeparam>
    /// <param name="source">The first array; <see langword="null" /> sorts before any array.</param>
    extension<T>(T[]? source)
    {
        /// <summary>
        ///     Compares two arrays with <see cref="Comparer{T}.Default" />: <see langword="null" /> sorts first,
        ///     then the shorter array, then the first element that differs decides.
        /// </summary>
        /// <param name="other">The second array.</param>
        /// <param name="orderIsImportant">
        ///     <see langword="false" /> to compare the arrays as unordered collections (both are sorted copies
        ///     first, so <c>[2, 1]</c> equals <c>[1, 2]</c>).
        /// </param>
        /// <returns>A negative number, zero or a positive number.</returns>
        /// <exception cref="ArgumentException">An element is not comparable and the order is important.</exception>
        /// <exception cref="InvalidOperationException">An element is not comparable and the arrays are sorted to ignore the order.</exception>
        public int CompareTo(T[]? other, bool orderIsImportant)
        {
            if (source is null || other is null)
            {
                return CompareNulls(source, other);
            }

            if (source.Length != other.Length)
            {
                return source.Length.CompareTo(other.Length);
            }

            var comparer = Comparer<T>.Default;
            var left = source;
            var right = other;
            if (!orderIsImportant)
            {
                left = [.. source];
                right = [.. other];
                Array.Sort(left, comparer);
                Array.Sort(right, comparer);
            }

            for (var i = 0; i < left.Length; i++)
            {
                var comparison = comparer.Compare(left[i], right[i]);
                if (comparison != 0)
                {
                    return comparison;
                }
            }

            return 0;
        }
    }

    private static int CompareNulls<T>(T[]? left, T[]? right)
    {
        return (left, right) switch
        {
            (null, null) => 0,
            (null, _) => -1,
            _ => 1,
        };
    }
}
