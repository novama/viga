namespace Viga.Collections;

/// <summary>
///     Extension members for <see cref="IList{T}" />: range operations, searching, loading delimited
///     text and reversible scrambling.
/// </summary>
/// <remarks>
///     <see cref="List{T}" /> has its own <c>AddRange</c> and <c>GetRange</c>, which take precedence when
///     called on it; these members bring the same operations to any <see cref="IList{T}" />.
/// </remarks>
public static class ListExtensions
{
    /// <typeparam name="T">The item type.</typeparam>
    /// <param name="list">The list.</param>
    extension<T>(IList<T> list)
    {
        /// <summary>
        ///     Adds every item of <paramref name="items" /> to the end of the list.
        /// </summary>
        /// <param name="items">The items to add.</param>
        /// <exception cref="ArgumentNullException">The list or <paramref name="items" /> is null.</exception>
        /// <exception cref="NotSupportedException">The list is read-only or has a fixed size, such as an array.</exception>
        public void AddRange(IEnumerable<T> items)
        {
            ArgumentNullException.ThrowIfNull(list);
            ArgumentNullException.ThrowIfNull(items);

            if (list is List<T> concrete)
            {
                // A lazy view of this list (list.Where(...)) would be invalidated while List<T>.AddRange reads it.
                concrete.AddRange(items as ICollection<T> ?? items.ToArray());
                return;
            }

            // Copy first: items may be this list or a lazy view of it, which adding would invalidate.
            foreach (var item in items.ToArray())
            {
                list.Add(item);
            }
        }

        /// <summary>
        ///     Overwrites consecutive items, starting at <paramref name="index" />, with <paramref name="items" />.
        /// </summary>
        /// <param name="index">The index of the first item to overwrite.</param>
        /// <param name="items">The new items.</param>
        /// <exception cref="ArgumentNullException">The list or <paramref name="items" /> is null.</exception>
        /// <exception cref="ArgumentOutOfRangeException">
        ///     The items do not fit in the list from <paramref name="index" />; nothing is written then.
        /// </exception>
        /// <exception cref="NotSupportedException">The list is read-only (arrays are accepted).</exception>
        public void UpdateRange(int index, IEnumerable<T> items)
        {
            ArgumentNullException.ThrowIfNull(list);
            ArgumentNullException.ThrowIfNull(items);
            EnsureItemsCanBeSet(list);
            ArgumentOutOfRangeException.ThrowIfNegative(index);
            ArgumentOutOfRangeException.ThrowIfGreaterThan(index, list.Count);

            // Copy before writing: a range that does not fit leaves the list unchanged, and items that are a
            // lazy view of this list (list.Take(3)) are read before they are overwritten.
            var values = items.ToArray();
            ArgumentOutOfRangeException.ThrowIfGreaterThan(values.Length, list.Count - index, nameof(items));
            foreach (var item in values)
            {
                list[index++] = item;
            }
        }

        /// <summary>
        ///     Copies <paramref name="count" /> items starting at <paramref name="index" /> into a new list.
        /// </summary>
        /// <param name="index">The index of the first item.</param>
        /// <param name="count">The number of items.</param>
        /// <returns>A new list with the items.</returns>
        /// <exception cref="ArgumentNullException">The list is null.</exception>
        /// <exception cref="ArgumentOutOfRangeException">The range is outside the list.</exception>
        public List<T> GetRange(int index, int count)
        {
            ArgumentNullException.ThrowIfNull(list);
            ArgumentOutOfRangeException.ThrowIfNegative(index);
            ArgumentOutOfRangeException.ThrowIfNegative(count);
            ArgumentOutOfRangeException.ThrowIfGreaterThan(index, list.Count);
            ArgumentOutOfRangeException.ThrowIfGreaterThan(count, list.Count - index);

            var result = new List<T>(count);
            for (var i = index; i < index + count; i++)
            {
                result.Add(list[i]);
            }

            return result;
        }

        /// <summary>
        ///     Finds the index of the first item that matches <paramref name="predicate" />, like
        ///     <see cref="List{T}.FindIndex(Predicate{T})" /> for any <see cref="IList{T}" />.
        /// </summary>
        /// <param name="predicate">The condition to test.</param>
        /// <returns>The index of the first match, or <c>-1</c>.</returns>
        /// <exception cref="ArgumentNullException">The list or <paramref name="predicate" /> is null.</exception>
        public int FindIndex(Func<T, bool> predicate)
        {
            ArgumentNullException.ThrowIfNull(list);
            ArgumentNullException.ThrowIfNull(predicate);

            for (var i = 0; i < list.Count; i++)
            {
                if (predicate(list[i]))
                {
                    return i;
                }
            }

            return -1;
        }

        /// <summary>
        ///     Splits <paramref name="delimitedString" /> on <c>|</c> and adds each trimmed part, converted by
        ///     <paramref name="convertFromString" />, to the list.
        /// </summary>
        /// <param name="delimitedString">The text to split.</param>
        /// <param name="convertFromString">Converts each part to an item.</param>
        /// <exception cref="ArgumentNullException">An argument is null.</exception>
        /// <exception cref="NotSupportedException">The list is read-only or has a fixed size, such as an array.</exception>
        public void LoadDelimitedString(string delimitedString, Func<string, T> convertFromString)
        {
            list.LoadDelimitedString(delimitedString, '|', convertFromString);
        }

        /// <summary>
        ///     Splits <paramref name="delimitedString" /> on <paramref name="delimiter" /> and adds each trimmed
        ///     part, converted by <paramref name="convertFromString" />, to the list. An empty string adds
        ///     one item, converted from an empty string.
        /// </summary>
        /// <param name="delimitedString">The text to split.</param>
        /// <param name="delimiter">The separator.</param>
        /// <param name="convertFromString">Converts each part to an item.</param>
        /// <exception cref="ArgumentNullException">An argument is null.</exception>
        /// <exception cref="NotSupportedException">The list is read-only or has a fixed size, such as an array.</exception>
        public void LoadDelimitedString(string delimitedString, char delimiter, Func<string, T> convertFromString)
        {
            ArgumentNullException.ThrowIfNull(delimitedString);

            list.AddParts(delimitedString.Split(delimiter), convertFromString);
        }

        /// <summary>
        ///     Splits <paramref name="delimitedString" /> on any of <paramref name="delimiters" /> and adds each
        ///     trimmed part, converted by <paramref name="convertFromString" />, to the list.
        /// </summary>
        /// <param name="delimitedString">The text to split.</param>
        /// <param name="delimiters">The separators; at least one.</param>
        /// <param name="convertFromString">Converts each part to an item.</param>
        /// <exception cref="ArgumentNullException">An argument is null.</exception>
        /// <exception cref="ArgumentException"><paramref name="delimiters" /> is empty.</exception>
        /// <exception cref="NotSupportedException">The list is read-only or has a fixed size, such as an array.</exception>
        public void LoadDelimitedString(string delimitedString, string[] delimiters,
            Func<string, T> convertFromString)
        {
            ArgumentNullException.ThrowIfNull(delimitedString);
            ArgumentNullException.ThrowIfNull(delimiters);
            if (delimiters.Length == 0)
            {
                // string.Split would split on white space instead.
                throw new ArgumentException("At least one delimiter is required.", nameof(delimiters));
            }

            list.AddParts(delimitedString.Split(delimiters, StringSplitOptions.None), convertFromString);
        }

        /// <summary>
        ///     Mixes up the list in place in an order determined by <paramref name="seed" />, so that
        ///     <see cref="Unscramble{T}(IList{T}, int)" /> with the same seed restores it. Lists scrambled by
        ///     Novutils 1.x unscramble with Viga and vice versa. This is a reversible obfuscation, not a uniform
        ///     shuffle and not encryption; use <see cref="Random.Shuffle{T}(Span{T})" /> to shuffle.
        /// </summary>
        /// <param name="seed">The seed that determines the order.</param>
        /// <exception cref="ArgumentNullException">The list is null.</exception>
        /// <exception cref="NotSupportedException">The list is read-only (arrays are accepted).</exception>
        public void Scramble(int seed)
        {
            EnsureItemsCanBeSet(list);

#pragma warning disable CA5394 // Seeded Random is required to reproduce the order; this is not security code.
            var random = new Random(seed);
            for (var x = 0; x < list.Count; x++)
            {
                var y = random.Next(list.Count);
                (list[x], list[y]) = (list[y], list[x]);
            }
#pragma warning restore CA5394
        }

        /// <summary>
        ///     Restores the order of a list mixed up by <see cref="Scramble{T}(IList{T}, int)" /> with the same
        ///     <paramref name="seed" />.
        /// </summary>
        /// <param name="seed">The seed used to scramble the list.</param>
        /// <exception cref="ArgumentNullException">The list is null.</exception>
        /// <exception cref="NotSupportedException">The list is read-only (arrays are accepted).</exception>
        public void Unscramble(int seed)
        {
            EnsureItemsCanBeSet(list);

#pragma warning disable CA5394 // Seeded Random is required to reproduce the order; this is not security code.
            var random = new Random(seed);
            var swaps = new int[list.Count];
            for (var x = 0; x < swaps.Length; x++)
            {
                swaps[x] = random.Next(list.Count);
            }
#pragma warning restore CA5394

            for (var x = swaps.Length - 1; x >= 0; x--)
            {
                var y = swaps[x];
                (list[x], list[y]) = (list[y], list[x]);
            }
        }

        private void AddParts(string[] parts, Func<string, T> convertFromString)
        {
            ArgumentNullException.ThrowIfNull(convertFromString);
            ArgumentNullException.ThrowIfNull(list);
            if (list.IsReadOnly)
            {
                throw new NotSupportedException("The list is read-only or has a fixed size.");
            }

            foreach (var part in parts)
            {
                list.Add(convertFromString(part.Trim()));
            }
        }
    }

    // Arrays report IsReadOnly through IList<T> because of their fixed size, but their items can be set.
    private static void EnsureItemsCanBeSet<T>(IList<T> list)
    {
        ArgumentNullException.ThrowIfNull(list);

        if (list.IsReadOnly && list is not T[])
        {
            throw new NotSupportedException("The list is read-only.");
        }
    }
}
