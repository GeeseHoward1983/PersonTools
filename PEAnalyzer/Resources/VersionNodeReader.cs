using System.Runtime.InteropServices;
using static System.Buffers.Binary.BinaryPrimitives;

namespace PersonalTools.PEAnalyzer.Resources;

/// <summary>A VS_VERSIONINFO node, bounded by its own length and its parent's extent.</summary>
internal readonly ref struct VersionNodeReader(ReadOnlySpan<byte> data, int valueStart, int valueLength)
{
    private readonly ReadOnlySpan<byte> buffer = data;
    private const int HeaderSize = 6;

    internal bool IsValid => !buffer.IsEmpty;
    internal ReadOnlySpan<char> Key => KeyBuffer(buffer)[..KeyLength(buffer)];
    internal bool IsText => ReadType(buffer) == 1;
    internal ReadOnlySpan<byte> Value => buffer.Slice(valueStart, valueLength);
    internal ReadOnlySpan<byte> Children => GetChildren(Align(valueStart + valueLength));

    internal static bool TryRead(ref ReadOnlySpan<byte> siblings, out VersionNodeReader node)
        => TryReadNode(ref siblings, out node, DeclaredLength(siblings));

    private static int DeclaredLength(ReadOnlySpan<byte> data) => data.Length < HeaderSize ? 0 : ReadUInt16LittleEndian(data);

    private static bool TryReadNode(ref ReadOnlySpan<byte> siblings, out VersionNodeReader node, int size)
        => IsNodeBounded(siblings, size) ? TryReadFields(TakeNode(ref siblings, size), out node) : StopReading(ref siblings, out node);

    private static bool StopReading(ref ReadOnlySpan<byte> siblings, out VersionNodeReader node)
    {
        siblings = [];
        return NoNode(out node);
    }

    private static bool IsNodeBounded(ReadOnlySpan<byte> siblings, int size) => size >= HeaderSize && size <= siblings.Length;

    private static ReadOnlySpan<byte> TakeNode(ref ReadOnlySpan<byte> siblings, int size)
    {
        return TakeNode(ref siblings, size, siblings);
    }

    private static ReadOnlySpan<byte> TakeNode(ref ReadOnlySpan<byte> siblings, int size, ReadOnlySpan<byte> data)
    {
        siblings = AfterNode(data, size);
        return data[..size];
    }

    private static ReadOnlySpan<byte> AfterNode(ReadOnlySpan<byte> data, int size) => data[Math.Min(Align(size), data.Length)..];

    private static bool TryReadFields(ReadOnlySpan<byte> data, out VersionNodeReader node)
        => TryReadFields(data, out node, KeyLength(data));

    private static bool TryReadFields(ReadOnlySpan<byte> data, out VersionNodeReader node, int keyLength)
        => HasValidFields(data, keyLength) ? ReadValue(data, out node, ValueStart(keyLength)) : NoNode(out node);

    private static bool HasValidFields(ReadOnlySpan<byte> data, int keyLength) => keyLength >= 0 && ReadType(data) <= 1;
    private static int ValueStart(int keyLength) => Align(HeaderSize + sizeof(char) * (keyLength + 1));

    private static bool ReadValue(ReadOnlySpan<byte> data, out VersionNodeReader node, int start)
        => ReadValue(data, out node, Math.Min(start, data.Length), ValueLength(data));

    private static bool ReadValue(ReadOnlySpan<byte> data, out VersionNodeReader node, int start, int length)
        => length <= data.Length - start ? MakeNode(data, out node, start, length) : NoNode(out node);

    private static bool MakeNode(ReadOnlySpan<byte> data, out VersionNodeReader node, int start, int length)
        => SetNode(out node, new(data, start, length));

    private static bool SetNode(out VersionNodeReader node, VersionNodeReader value)
    {
        node = value;
        return true;
    }

    private static bool NoNode(out VersionNodeReader node)
    {
        node = default;
        return false;
    }

    private static int ValueLength(ReadOnlySpan<byte> data) => ReadUInt16LittleEndian(data[2..]) * ValueUnit(data);
    private static int ValueUnit(ReadOnlySpan<byte> data) => ReadType(data) == 1 ? sizeof(char) : 1;
    private static int ReadType(ReadOnlySpan<byte> data) => ReadUInt16LittleEndian(data[4..]);
    private ReadOnlySpan<byte> GetChildren(int start) => start < buffer.Length ? buffer[start..] : [];
    private static int KeyLength(ReadOnlySpan<byte> data) => KeyBuffer(data).IndexOf('\0');
    private static ReadOnlySpan<char> KeyBuffer(ReadOnlySpan<byte> data) => MemoryMarshal.Cast<byte, char>(data[HeaderSize..]);
    private static int Align(int size) => (size + 3) & ~3;
}
