using PersonalTools.ELFAnalyzer.Models;

namespace PersonalTools.ELFAnalyzer.Core
{
    // Layout and cursor for one previously bounded record; Word follows the ELF class.
    internal ref struct ELFRecordReader(ReadOnlySpan<byte> data, bool littleEndian, bool is64Bit)
    {
        private ReadOnlySpan<byte> _remaining = data;
        internal ELFRecordReader(ReadOnlySpan<byte> data, ELFHeader header) : this(data, header.IsLittleEndian(), header.Is64Bit()) { }

        internal byte Byte() => Take(1)[0];
        internal ushort Half() => ELFParserUtils.ReadUInt16(Take(2), littleEndian);
        internal uint UInt32() => ELFParserUtils.ReadUInt32(Take(4), littleEndian);
        internal ulong UInt64() => ELFParserUtils.ReadUInt64(Take(8), littleEndian);
        internal ulong Word() => is64Bit ? UInt64() : UInt32();
        internal long SignedWord() => is64Bit ? unchecked((long)UInt64()) : unchecked((int)UInt32());

        internal void Skip(int size) => _remaining = _remaining[size..];

        internal ReadOnlySpan<byte> Take(int size) => Consume(size, _remaining[..size]);

        private ReadOnlySpan<byte> Consume(int size, ReadOnlySpan<byte> value)
        {
            _remaining = _remaining[size..];
            return value;
        }
    }
}
