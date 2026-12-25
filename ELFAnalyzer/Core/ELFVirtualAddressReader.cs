using PersonalTools.ELFAnalyzer.Models;
using PersonalTools.Enums;

namespace PersonalTools.ELFAnalyzer.Core
{
    internal static class ELFVirtualAddressReader
    {
        internal static ReadOnlySpan<byte> ReadFileBytes(ELFParser parser, ulong address, ulong size, SectionType type) =>
            ELFParserUtils.FileRange(parser.FileData, FindOffset(parser, address, size, type) ?? ulong.MaxValue, size);

        // Dynamic addresses are virtual; stripped binaries may only have PT_LOAD mappings.
        internal static ulong? FindOffset(ELFParser parser, ulong address, ulong size, SectionType type) =>
            FindSegmentOffset(parser, address, size) ?? FindSectionOffset(parser, address, size, type);

        private static ulong? FindSegmentOffset(ELFParser parser, ulong address, ulong size) => SegmentOffsets(parser, address, size).FirstOrDefault(HasOffset);

        private static IEnumerable<ulong?> SegmentOffsets(ELFParser parser, ulong address, ulong size) =>
            LoadSegments(parser).Select(new AddressQuery(parser, address, size).Offset);
        private static IEnumerable<ELFProgramHeader> LoadSegments(ELFParser parser) => parser.ProgramHeaders?.Where(IsLoadSegment) ?? [];
        private static bool IsLoadSegment(ELFProgramHeader header) => header.p_type == (uint)ProgramHeaderType.PT_LOAD;
        private static bool HasOffset(ulong? offset) => offset.HasValue;

        private static ulong? SegmentOffset(ELFParser parser, ELFProgramHeader header, ulong address, ulong size) =>
            Resolve(parser, new(header.p_vaddr, header.p_offset, header.p_filesz), address, size);

        private static ulong? FindSectionOffset(ELFParser parser, ulong address, ulong size, SectionType type) => SectionOffsets(parser, address, size, type).FirstOrDefault(HasOffset);

        private static IEnumerable<ulong?> SectionOffsets(ELFParser parser, ulong address, ulong size, SectionType type) =>
            ELFSectionLocator.FindByType(parser, type).Select(new AddressQuery(parser, address, size).Offset);

        private sealed record AddressQuery(ELFParser Parser, ulong Address, ulong Size)
        {
            internal ulong? Offset(ELFProgramHeader header) => SegmentOffset(Parser, header, Address, Size);
            internal ulong? Offset(ELFSectionHeader section) => SectionOffset(Parser, section, Address, Size);
        }

        private static ulong? SectionOffset(ELFParser parser, ELFSectionHeader section, ulong address, ulong size) =>
            HasVirtualAddress(section) ? Resolve(parser, MapSection(section), address, size) : null;

        private static Mapping MapSection(ELFSectionHeader section) => new(section.sh_addr, section.sh_offset, section.sh_size);
        private static bool HasVirtualAddress(ELFSectionHeader section) => section.sh_addr != 0 || IsAllocated(section.sh_flags);
        private static bool IsAllocated(ulong flags) => (flags & (ulong)SectionAttributes.SHF_ALLOC) != 0;

        private static ulong? Resolve(ELFParser parser, Mapping map, ulong address, ulong size) =>
            address >= map.Address ? ResolveRelative(parser, map, address - map.Address, size) : null;

        private static ulong? ResolveRelative(ELFParser parser, Mapping map, ulong relative, ulong size) =>
            IsMapped(parser, map, relative, size) ? map.Offset + relative : null;

        private static bool IsMapped(ELFParser parser, Mapping map, ulong relative, ulong size) =>
            ELFParserUtils.IsRangeWithin(relative, size, map.Length) && IsFileBacked(parser, map);

        private static bool IsFileBacked(ELFParser parser, Mapping map) => ELFParserUtils.IsRangeWithin(map.Offset, map.Length, (ulong)parser.FileData.Length);
        private readonly record struct Mapping(ulong Address, ulong Offset, ulong Length);
    }
}
