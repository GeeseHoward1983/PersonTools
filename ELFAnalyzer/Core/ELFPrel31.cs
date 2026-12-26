using PersonalTools.ELFAnalyzer.Models;
using PersonalTools.Enums;

namespace PersonalTools.ELFAnalyzer.Core;

// In ET_REL the place P is a word in sh_info's section, not a virtual address.
// Keep S + A section-relative; never search overlapping address-zero mappings.
internal sealed class ELFPrel31(ELFParser parser)
{
    internal readonly record struct Target(uint Section, uint Offset);
    private readonly ILookup<(uint, ulong), ELFRelocationReference> words = References(parser).ToLookup(Place);

    private static IEnumerable<ELFRelocationReference> References(ELFParser parser) =>
        ELFRelocationReader.ReadAll(parser).SelectMany(ELFRelocationReader.References).Where(IsPatch);
    private static bool IsPatch(ELFRelocationReference reference) => reference.Entry.Type != (uint)ARMRelocationType.R_ARM_NONE;
    private static (uint, ulong) Place(ELFRelocationReference reference) => (reference.Section.Target, reference.Entry.Offset);

    internal bool HasPatch(uint section, ulong offset) => words.Contains((section, offset));
    internal Target? Resolve(uint section, ulong offset, uint encoded) => Resolve(words[(section, offset)].FirstOrDefault(), encoded);

    private Target? Resolve(ELFRelocationReference reference, uint encoded) =>
        reference.Entry.Type == (uint)ARMRelocationType.R_ARM_PREL31 ? ResolveSymbol(reference, encoded) : null;
    private Target? ResolveSymbol(ELFRelocationReference reference, uint encoded) =>
        ResolveSymbol(reference.Section.Symbols, reference.Entry.SymbolIndex, Addend(reference.Entry, encoded));

    private static long Addend(ELFRelocationEntryData entry, uint encoded) => entry.Addend ?? Displacement(encoded);
    internal static int Displacement(uint encoded) => ((int)encoded << 1) >> 1;
    private Target? ResolveSymbol(List<ELFSymbol> symbols, uint index, long addend) =>
        index < symbols.Count ? ResolveSymbol(symbols[(int)index], addend) : null;
    private Target? ResolveSymbol(ELFSymbol symbol, long addend) =>
        IsDefined(symbol) ? At(symbol.SectionIndex, (Int128)Value(symbol) + addend) : null;
    private static bool IsDefined(ELFSymbol symbol) => symbol.IsExtended
        ? symbol.ExtendedIndex.HasValue : symbol.StShndx is > 0 and < ELFConstants.SHN_LORESERVE;
    private static ulong Value(ELFSymbol symbol) => (symbol.StInfo & ELFConstants.ST_TYPE_MASK) == (byte)SymbolType.STT_FUNC
        ? symbol.StValue & ~1UL : symbol.StValue;
    private Target? At(uint section, Int128 offset) =>
        section < parser.SectionHeaders.Count && InRange(section, offset) ? new(section, (uint)offset) : null;
    private bool InRange(uint section, Int128 offset) => offset >= 0 && offset < parser.SectionHeaders[(int)section].sh_size;

    internal ReadOnlySpan<byte> Read(uint section, uint offset, ulong size) =>
        Read(parser.SectionHeaders[(int)section], offset, size);
    private ReadOnlySpan<byte> Read(ELFSectionHeader section, uint offset, ulong size) =>
        ValidData(section, offset, size) ? ELFParserUtils.FileRange(parser.FileData, section.sh_offset + offset, size) : [];
    private bool ValidData(ELFSectionHeader section, uint offset, ulong size) =>
        section.sh_type == (uint)SectionType.SHT_PROGBITS && ELFParserUtils.IsRangeWithin(offset, size, (ulong)parser.SectionBytes(section).Length);
}
