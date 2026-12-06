namespace Viga.Collections;

/// <summary>
///     Extension members for dictionaries: merging, lookups with defaults, and get-or-add /
///     add-or-update for any <see cref="IDictionary{TKey, TValue}" />.
/// </summary>
/// <remarks>
///     These members are not thread-safe. <see cref="System.Collections.Concurrent.ConcurrentDictionary{TKey, TValue}" />
///     has its own atomic <c>GetOrAdd</c> and <c>AddOrUpdate</c>, which take precedence when called on it.
/// </remarks>
public static class DictionaryExtensions
{
    /// <typeparam name="TKey">The key type.</typeparam>
    /// <typeparam name="TValue">The value type.</typeparam>
    /// <param name="source">The dictionary.</param>
    extension<TKey, TValue>(IDictionary<TKey, TValue> source)
        where TKey : notnull
    {
        /// <summary>
        ///     Merges this dictionary and <paramref name="others" /> into a new dictionary. When a key
        ///     appears more than once, the first value wins.
        /// </summary>
        /// <param name="others">The dictionaries (or key/value sequences) to merge after this one.</param>
        /// <returns>
        ///     A new <see cref="Dictionary{TKey, TValue}" />; it keeps this dictionary's key comparer when this
        ///     dictionary is a <see cref="Dictionary{TKey, TValue}" />.
        /// </returns>
        /// <exception cref="ArgumentNullException">The dictionary or any of <paramref name="others" /> is null.</exception>
        public Dictionary<TKey, TValue> Merge(params ReadOnlySpan<IEnumerable<KeyValuePair<TKey, TValue>>> others)
        {
            return source.Merge(false, others);
        }

        /// <summary>
        ///     Merges this dictionary and <paramref name="others" /> into a new dictionary.
        /// </summary>
        /// <param name="overwriteExisting">
        ///     <see langword="true" /> for the last value of a repeated key to win; <see langword="false" /> for the first.
        /// </param>
        /// <param name="others">The dictionaries (or key/value sequences) to merge after this one.</param>
        /// <returns>
        ///     A new <see cref="Dictionary{TKey, TValue}" />; it keeps this dictionary's key comparer when this
        ///     dictionary is a <see cref="Dictionary{TKey, TValue}" />.
        /// </returns>
        /// <exception cref="ArgumentNullException">The dictionary or any of <paramref name="others" /> is null.</exception>
        public Dictionary<TKey, TValue> Merge(bool overwriteExisting,
            params ReadOnlySpan<IEnumerable<KeyValuePair<TKey, TValue>>> others)
        {
            ArgumentNullException.ThrowIfNull(source);

            var comparer = (source as Dictionary<TKey, TValue>)?.Comparer;
            var merged = new Dictionary<TKey, TValue>(source, comparer);
            foreach (var other in others)
            {
                ArgumentNullException.ThrowIfNull(other, nameof(others));

                foreach (var (key, value) in other)
                {
                    if (overwriteExisting)
                    {
                        merged[key] = value;
                    }
                    else
                    {
                        merged.TryAdd(key, value);
                    }
                }
            }

            return merged;
        }

        /// <summary>
        ///     Gets the value for <paramref name="key" />, or the default of <typeparamref name="TValue" />
        ///     when the key is missing. Works on any <see cref="IDictionary{TKey, TValue}" />, unlike
        ///     <see cref="CollectionExtensions.GetValueOrDefault{TKey, TValue}(IReadOnlyDictionary{TKey, TValue}, TKey)" />.
        /// </summary>
        /// <param name="key">The key to look up.</param>
        /// <returns>The value, or the default when the key is missing.</returns>
        /// <exception cref="ArgumentNullException">The dictionary is null.</exception>
        public TValue? GetOrDefault(TKey key)
        {
            ArgumentNullException.ThrowIfNull(source);

            return source.TryGetValue(key, out var value) ? value : default;
        }

        /// <summary>
        ///     Gets the value for <paramref name="key" />, or a default computed from the key when the key is
        ///     missing. The dictionary is not changed.
        /// </summary>
        /// <param name="key">The key to look up.</param>
        /// <param name="defaultValueFactory">Computes the default; called only when the key is missing.</param>
        /// <returns>The value, or the computed default.</returns>
        /// <exception cref="ArgumentNullException">The dictionary or <paramref name="defaultValueFactory" /> is null.</exception>
        public TValue GetOrDefault(TKey key, Func<TKey, TValue> defaultValueFactory)
        {
            ArgumentNullException.ThrowIfNull(source);
            ArgumentNullException.ThrowIfNull(defaultValueFactory);

            return source.TryGetValue(key, out var value) ? value : defaultValueFactory(key);
        }

        /// <summary>
        ///     Gets the value for <paramref name="key" />, adding one created by <paramref name="valueFactory" />
        ///     when the key is missing.
        /// </summary>
        /// <param name="key">The key to look up.</param>
        /// <param name="valueFactory">Creates the value; called only when the key is missing.</param>
        /// <returns>The existing or added value.</returns>
        /// <exception cref="ArgumentNullException">The dictionary or <paramref name="valueFactory" /> is null.</exception>
        /// <exception cref="NotSupportedException">The key is missing and the dictionary is read-only.</exception>
        public TValue GetOrAdd(TKey key, Func<TKey, TValue> valueFactory)
        {
            ArgumentNullException.ThrowIfNull(source);
            ArgumentNullException.ThrowIfNull(valueFactory);

            if (!source.TryGetValue(key, out var value))
            {
                value = valueFactory(key);
                source.Add(key, value);
            }

            return value;
        }

        /// <summary>
        ///     Gets the value for <paramref name="key" />, adding <paramref name="value" /> when the key is missing.
        /// </summary>
        /// <param name="key">The key to look up.</param>
        /// <param name="value">The value to add when the key is missing.</param>
        /// <returns>The existing or added value.</returns>
        /// <exception cref="ArgumentNullException">The dictionary is null.</exception>
        /// <exception cref="NotSupportedException">The key is missing and the dictionary is read-only.</exception>
        public TValue GetOrAdd(TKey key, TValue value)
        {
            ArgumentNullException.ThrowIfNull(source);

            if (source.TryGetValue(key, out var existing))
            {
                return existing;
            }

            source.Add(key, value);
            return value;
        }

        /// <summary>
        ///     Adds a value created by <paramref name="addValueFactory" /> when the key is missing, or replaces
        ///     the existing value with the result of <paramref name="updateValueFactory" />.
        /// </summary>
        /// <param name="key">The key to add or update.</param>
        /// <param name="addValueFactory">Creates the value for a missing key.</param>
        /// <param name="updateValueFactory">Computes the new value from the key and the existing value.</param>
        /// <returns>The value now stored for the key.</returns>
        /// <exception cref="ArgumentNullException">The dictionary or a factory is null.</exception>
        /// <exception cref="NotSupportedException">The dictionary is read-only.</exception>
        public TValue AddOrUpdate(TKey key, Func<TKey, TValue> addValueFactory,
            Func<TKey, TValue, TValue> updateValueFactory)
        {
            ArgumentNullException.ThrowIfNull(source);
            ArgumentNullException.ThrowIfNull(addValueFactory);
            ArgumentNullException.ThrowIfNull(updateValueFactory);

            var value = source.TryGetValue(key, out var existing)
                ? updateValueFactory(key, existing)
                : addValueFactory(key);
            source[key] = value;
            return value;
        }

        /// <summary>
        ///     Adds <paramref name="addValue" /> when the key is missing, or replaces the existing value with the
        ///     result of <paramref name="updateValueFactory" />.
        /// </summary>
        /// <param name="key">The key to add or update.</param>
        /// <param name="addValue">The value for a missing key.</param>
        /// <param name="updateValueFactory">Computes the new value from the key and the existing value.</param>
        /// <returns>The value now stored for the key.</returns>
        /// <exception cref="ArgumentNullException">The dictionary or <paramref name="updateValueFactory" /> is null.</exception>
        /// <exception cref="NotSupportedException">The dictionary is read-only.</exception>
        public TValue AddOrUpdate(TKey key, TValue addValue, Func<TKey, TValue, TValue> updateValueFactory)
        {
            ArgumentNullException.ThrowIfNull(source);
            ArgumentNullException.ThrowIfNull(updateValueFactory);

            var value = source.TryGetValue(key, out var existing) ? updateValueFactory(key, existing) : addValue;
            source[key] = value;
            return value;
        }
    }
}
