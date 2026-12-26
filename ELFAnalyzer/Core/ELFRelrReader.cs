using System.Numerics;
using PersonalTools.ELFAnalyzer.Models;

namespace PersonalTools.ELFAnalyzer.Core;

// RELR carries addresses only. An odd word selects slots relative to the previous
// cursor; even an empty bitmap consumes all 31 or 63 slots.
internal sealed class ELFRelrReader(ELFParser parser)
{
    private readonly int width = parser.Is64Bit ? 8 : 4;
    private readonly ulong maximum = parser.Is64Bit ? ulong.MaxValue : uint.MaxValue;
    private readonly List<ELFRelocationEntryData> entries = [];
    private UInt128? cursor; // keep the end of a bitmap from wrapping at the class limit

    internal static ELFRelocationSectionData Read(ELFParser parser, int index) =>
        new ELFRelrReader(parser).ReadSection(index, parser.SectionHeaders[index]);

    private ELFRelocationSectionData ReadSection(int index, ELFSectionHeader section) =>
        Describe(index, ELFSymbolNameResolver.GetSectionName(parser, index), ReadWords(section));

    private ELFRelocationSectionData Describe(int index, string name, List<ELFRelocationEntryData> rows) =>
        new(name, parser.Is64Bit, parser.Header.E_machine, default, [], rows) { Index = index, IsRelr = true };

    private List<ELFRelocationEntryData> ReadWords(ELFSectionHeader section)
    {
        Decode(Words(section));
        return entries;
    }

    private ReadOnlySpan<byte> Words(in ELFSectionHeader section) =>
        section.sh_entsize == (ulong)width ? parser.SectionBytes(section) : [];

    private void Decode(ReadOnlySpan<byte> bytes) => Decode(new ELFRecordReader(bytes, parser.Header), bytes.Length / width);
    private void Decode(ELFRecordReader reader, int count)
    {
        while (count-- > 0) DecodeWord(Next(ref reader));
    }

    private static ulong Next(ref ELFRecordReader reader)
    {
        Utils.BackgroundWork.CheckCancellation();
        return reader.Word();
    }

    private void DecodeWord(ulong word)
    {
        if ((word & 1) == 0) SetAddress(word);
        else DecodeBitmap(word >> 1);
    }

    private void SetAddress(ulong word)
    {
        Append(word);
        cursor = Slot(word, 1);
    }

    private void DecodeBitmap(ulong bits)
    {
        if (cursor is UInt128 start) DecodeBitmap(start, bits);
    }

    private void DecodeBitmap(UInt128 start, ulong bits)
    {
        AppendSlots(start, bits);
        cursor = NextBitmap(start);
    }

    private UInt128 NextBitmap(UInt128 start) => Slot(start, width * 8 - 1);
    private void AppendSlots(UInt128 start, ulong bits)
    {
        for (; bits != 0; bits &= bits - 1) Append(Slot(start, BitOperations.TrailingZeroCount(bits)));
    }

    private UInt128 Slot(UInt128 start, int bit) => start + (uint)(width * bit);
    private void Append(UInt128 address)
    {
        if (address <= maximum) Add(Relative((ulong)address));
    }

    private void Add(ELFRelocationEntryData entry)
    {
        Utils.AnalysisBudget.Rows(1);
        entries.Add(entry);
    }

    private static ELFRelocationEntryData Relative(ulong offset) => new(offset, 0, 0, 0, null);
}
