using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace Viga.Interop;

/// <summary>
///     Extension members to read fixed-layout structures from a <see cref="BinaryReader" />, for example
///     records written by native code or legacy binary file formats.
/// </summary>
/// <remarks>
///     <para>
///         Only <see langword="unmanaged" /> structures can be read: fields of primitive types, enums,
///         pointers and other unmanaged structures, including <see langword="fixed" /> buffers. Their bytes
///         are copied as they are, with no marshaling, so untrusted data can never be followed as an
///         address. The layout is the managed one (<see langword="bool" /> takes 1 byte,
///         <see langword="char" /> 2), honoring <see cref="StructLayoutAttribute" /> but not
///         <see cref="MarshalAsAttribute" />, and multi-byte values are in the machine's byte order. Bytes
///         are not validated: a <see langword="bool" /> field read from byte 2 is true for <c>if</c> but not
///         equal to <see langword="true" />, and an enum field can hold an undefined value.
///     </para>
///     <para>
///         To read from an array or span, use <see cref="MemoryMarshal.Read{T}(ReadOnlySpan{byte})" />.
///     </para>
/// </remarks>
public static class BinaryReaderExtensions
{
    /// <param name="reader">The reader to read from.</param>
    extension(BinaryReader reader)
    {
        /// <summary>
        ///     Reads the next structure of type <typeparamref name="T" /> from the reader.
        /// </summary>
        /// <typeparam name="T">The structure type.</typeparam>
        /// <returns>The structure.</returns>
        /// <exception cref="ArgumentNullException">The reader is null.</exception>
        /// <exception cref="EndOfStreamException">The stream ends before the whole structure is read.</exception>
        public T ReadStructure<T>()
            where T : unmanaged
        {
            ArgumentNullException.ThrowIfNull(reader);

            var size = Unsafe.SizeOf<T>();
            var bytes = reader.ReadBytes(size);
            if (bytes.Length < size)
            {
                throw new EndOfStreamException(
                    $"{typeof(T).Name} needs {size} bytes, but only {bytes.Length} remain in the stream.");
            }

            return MemoryMarshal.Read<T>(bytes);
        }
    }
}
