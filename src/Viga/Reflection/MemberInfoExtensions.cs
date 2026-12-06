using System.Diagnostics.CodeAnalysis;
using System.Reflection;

namespace Viga.Reflection;

/// <summary>
///     Extension members for reading custom attributes from types, methods, properties, fields and other members.
/// </summary>
public static class MemberInfoExtensions
{
    /// <param name="member">The member to inspect.</param>
    extension(MemberInfo member)
    {
        /// <summary>
        ///     Gets the first <typeparamref name="TAttribute" /> applied to the member, including inherited ones.
        /// </summary>
        /// <typeparam name="TAttribute">The attribute type to retrieve.</typeparam>
        /// <param name="attribute">The attribute found, or <see langword="null" />.</param>
        /// <returns><see langword="true" /> if the attribute was found.</returns>
        /// <exception cref="ArgumentNullException">The member is null.</exception>
        public bool TryGetAttribute<TAttribute>([NotNullWhen(true)] out TAttribute? attribute)
            where TAttribute : Attribute
        {
            ArgumentNullException.ThrowIfNull(member);

            // GetCustomAttribute throws AmbiguousMatchException when the attribute is applied more than once.
            attribute = member.GetCustomAttributes<TAttribute>(true).FirstOrDefault();
            return attribute is not null;
        }

        /// <summary>
        ///     Gets every <typeparamref name="TAttribute" /> applied to the member, including inherited ones.
        /// </summary>
        /// <typeparam name="TAttribute">The attribute type to retrieve.</typeparam>
        /// <param name="attributes">The attributes found, or <see langword="null" /> when there are none.</param>
        /// <returns><see langword="true" /> if at least one attribute was found.</returns>
        /// <exception cref="ArgumentNullException">The member is null.</exception>
        public bool TryGetAttributes<TAttribute>([NotNullWhen(true)] out TAttribute[]? attributes)
            where TAttribute : Attribute
        {
            ArgumentNullException.ThrowIfNull(member);

            var found = member.GetCustomAttributes<TAttribute>(true).ToArray();
            attributes = found.Length > 0 ? found : null;
            return attributes is not null;
        }

        /// <summary>
        ///     Gets the first attribute of <paramref name="attributeType" /> applied to the member, including
        ///     inherited ones.
        /// </summary>
        /// <param name="attributeType">The attribute type to retrieve; must derive from <see cref="Attribute" />.</param>
        /// <param name="attribute">The attribute found, or <see langword="null" />.</param>
        /// <returns><see langword="true" /> if the attribute was found.</returns>
        /// <exception cref="ArgumentNullException">The member or <paramref name="attributeType" /> is null.</exception>
        /// <exception cref="ArgumentException"><paramref name="attributeType" /> is not an attribute type.</exception>
        public bool TryGetAttribute(Type attributeType, [NotNullWhen(true)] out Attribute? attribute)
        {
            ArgumentNullException.ThrowIfNull(member);
            EnsureAttributeType(attributeType);

            // Attribute.GetCustomAttributes, not the MemberInfo instance method, which ignores inherit for
            // properties and events.
            attribute = Attribute.GetCustomAttributes(member, attributeType, true).FirstOrDefault();
            return attribute is not null;
        }

        /// <summary>
        ///     Gets every attribute of <paramref name="attributeType" /> applied to the member, including
        ///     inherited ones.
        /// </summary>
        /// <param name="attributeType">The attribute type to retrieve; must derive from <see cref="Attribute" />.</param>
        /// <param name="attributes">The attributes found, or <see langword="null" /> when there are none.</param>
        /// <returns><see langword="true" /> if at least one attribute was found.</returns>
        /// <exception cref="ArgumentNullException">The member or <paramref name="attributeType" /> is null.</exception>
        /// <exception cref="ArgumentException"><paramref name="attributeType" /> is not an attribute type.</exception>
        public bool TryGetAttributes(Type attributeType, [NotNullWhen(true)] out Attribute[]? attributes)
        {
            ArgumentNullException.ThrowIfNull(member);
            EnsureAttributeType(attributeType);

            var found = Attribute.GetCustomAttributes(member, attributeType, true);
            attributes = found.Length > 0 ? found : null;
            return attributes is not null;
        }
    }

    private static void EnsureAttributeType(Type attributeType)
    {
        ArgumentNullException.ThrowIfNull(attributeType);

        if (!typeof(Attribute).IsAssignableFrom(attributeType))
        {
            throw new ArgumentException(
                $"Type '{attributeType.Name}' must derive from {nameof(Attribute)}.", nameof(attributeType));
        }
    }
}
