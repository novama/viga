namespace Viga.Reflection;

/// <summary>
///     Extension members for testing type relationships (inheritance, interfaces, generics).
/// </summary>
public static class TypeExtensions
{
    /// <param name="type">The type to inspect.</param>
    extension(Type type)
    {
        /// <summary>
        ///     Determines whether the type is a concrete class deriving from the abstract class
        ///     <typeparamref name="TAbstractType" />.
        /// </summary>
        /// <typeparam name="TAbstractType">An abstract class.</typeparam>
        /// <returns>
        ///     <see langword="true" /> if the type is concrete (not abstract, not an interface),
        ///     <typeparamref name="TAbstractType" /> is an abstract class, and the type derives from it.
        /// </returns>
        /// <exception cref="ArgumentNullException">The type is null.</exception>
        public bool IsConcreteSubclassOf<TAbstractType>()
        {
            ArgumentNullException.ThrowIfNull(type);

            var abstractType = typeof(TAbstractType);
            return !type.IsInterface && !type.IsAbstract &&
                   !abstractType.IsInterface && abstractType.IsAbstract &&
                   abstractType.IsAssignableFrom(type);
        }

        /// <summary>
        ///     Determines whether the type is an interface that is, or extends, <typeparamref name="TInterface" />.
        /// </summary>
        /// <typeparam name="TInterface">The base interface.</typeparam>
        /// <returns><see langword="true" /> if the type is an interface assignable to <typeparamref name="TInterface" />.</returns>
        /// <exception cref="ArgumentNullException">The type is null.</exception>
        public bool ExtendsInterface<TInterface>()
            where TInterface : class
        {
            ArgumentNullException.ThrowIfNull(type);
            return type.IsInterface && typeof(TInterface).IsAssignableFrom(type);
        }

        /// <summary>
        ///     Determines whether the type is a class or struct (not an interface) implementing
        ///     <typeparamref name="TInterface" />.
        /// </summary>
        /// <typeparam name="TInterface">The interface.</typeparam>
        /// <returns><see langword="true" /> if the type implements the interface.</returns>
        /// <exception cref="ArgumentNullException">The type is null.</exception>
        public bool ImplementsInterface<TInterface>()
            where TInterface : class
        {
            ArgumentNullException.ThrowIfNull(type);

            var interfaceType = typeof(TInterface);
            return !type.IsInterface && interfaceType.IsInterface && interfaceType.IsAssignableFrom(type);
        }

        /// <summary>
        ///     Determines whether the type is an open generic interface, such as <c>IEnumerable&lt;&gt;</c>.
        /// </summary>
        /// <returns><see langword="true" /> for open generic interfaces.</returns>
        /// <exception cref="ArgumentNullException">The type is null.</exception>
        public bool IsOpenGenericInterface()
        {
            ArgumentNullException.ThrowIfNull(type);
            return type.IsInterface && (type.IsGenericTypeDefinition || type.ContainsGenericParameters);
        }

    }
}
