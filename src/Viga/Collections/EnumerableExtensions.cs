namespace Viga.Collections;

/// <summary>
///     Extension members for sequences: most and least frequent items.
/// </summary>
public static class EnumerableExtensions
{
    /// <typeparam name="T">The item type.</typeparam>
    /// <param name="source">The sequence.</param>
    extension<T>(IEnumerable<T> source)
        where T : notnull
    {
        /// <summary>
        ///     Gets the most frequent item. See <see cref="Majority{T}(IEnumerable{T}, T)" />.
        /// </summary>
        /// <returns>The most frequent item, or the default of <typeparamref name="T" />.</returns>
        /// <exception cref="ArgumentNullException">The sequence is null.</exception>
        public T? Majority()
        {
            return source.Majority(default!);
        }

        /// <summary>
        ///     Gets the most frequent item. A single-item sequence returns that item; otherwise the most
        ///     frequent item must appear at least twice. Ties go to the item seen first.
        /// </summary>
        /// <param name="defaultValue">
        ///     The result for an empty sequence, or when no item appears more than once.
        /// </param>
        /// <returns>The most frequent item, or <paramref name="defaultValue" />.</returns>
        /// <exception cref="ArgumentNullException">The sequence is null.</exception>
        public T Majority(T defaultValue)
        {
            var counts = CountInOrder(source);
            if (counts.Count == 0)
            {
                return defaultValue;
            }

            if (counts.Count == 1 && counts[0].Count == 1)
            {
                return counts[0].Item;
            }

            var best = counts[0];
            foreach (var entry in counts)
            {
                if (entry.Count > best.Count)
                {
                    best = entry;
                }
            }

            return best.Count > 1 ? best.Item : defaultValue;
        }

        /// <summary>
        ///     Gets the least frequent item. See <see cref="Minority{T}(IEnumerable{T}, T)" />.
        /// </summary>
        /// <returns>The least frequent item, or the default of <typeparamref name="T" />.</returns>
        /// <exception cref="ArgumentNullException">The sequence is null.</exception>
        public T? Minority()
        {
            return source.Minority(default!);
        }

        /// <summary>
        ///     Gets the least frequent item. Ties go to the item seen first.
        /// </summary>
        /// <param name="defaultValue">The result for an empty sequence.</param>
        /// <returns>The least frequent item, or <paramref name="defaultValue" />.</returns>
        /// <exception cref="ArgumentNullException">The sequence is null.</exception>
        public T Minority(T defaultValue)
        {
            var counts = CountInOrder(source);
            if (counts.Count == 0)
            {
                return defaultValue;
            }

            var best = counts[0];
            foreach (var entry in counts)
            {
                if (entry.Count < best.Count)
                {
                    best = entry;
                }
            }

            return best.Item;
        }
    }

    private static List<(T Item, int Count)> CountInOrder<T>(IEnumerable<T> source)
        where T : notnull
    {
        ArgumentNullException.ThrowIfNull(source);

        var counts = new List<(T Item, int Count)>();
        var positions = new Dictionary<T, int>();
        foreach (var item in source)
        {
            if (positions.TryGetValue(item, out var position))
            {
                counts[position] = (item, counts[position].Count + 1);
            }
            else
            {
                positions.Add(item, counts.Count);
                counts.Add((item, 1));
            }
        }

        return counts;
    }
}
