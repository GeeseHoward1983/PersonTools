using PersonalTools.ELFAnalyzer.Models;
using PersonalTools.Enums;

namespace PersonalTools.ELFAnalyzer.Core
{
    internal static class ELFSegmentMapper
    {
        private const long MaxMappingChecks = 2_000_000;
        private sealed class MappingState(ELFParser parser)
        {
            internal List<ELFProgramHeader> Segments { get; } = parser.ProgramHeaders ?? [];
            internal ELFParser Parser { get; } = parser;
            internal long Budget { get; set; } = MaxMappingChecks;
            internal bool BeforeSegment(int _) => HasBudget(this);
            internal bool BeforeSection(int _) => Spend(this);
            internal ELFSegmentMappingData MapSegment(int index) => ReadMapping(this, index);
            internal string Name(int index) => ReadName(this, index);
        }

        internal static ELFSegmentMappingResult Map(ELFParser parser) => CreateResult(new MappingState(parser));
        private static ELFSegmentMappingResult CreateResult(MappingState state) => Result(ReadMappings(state), state);
        private static ELFSegmentMappingResult Result(List<ELFSegmentMappingData> rows, MappingState state) => new(rows, IsTruncated(rows, state));
        private static bool IsTruncated(List<ELFSegmentMappingData> rows, MappingState state) => state.Budget < 0 || rows.Count < state.Segments.Count;
        private static List<ELFSegmentMappingData> ReadMappings(MappingState state) => Mappings(state).ToList();
        private static IEnumerable<ELFSegmentMappingData> Mappings(MappingState state) => SegmentIndices(state).Select(state.MapSegment);
        private static IEnumerable<int> SegmentIndices(MappingState state) => Indices(state.Segments.Count).TakeWhile(state.BeforeSegment);
        private static bool HasBudget(MappingState state) => state.Budget > 0;
        private static IEnumerable<int> Indices(int count) => Enumerable.Range(0, count);

        private static ELFSegmentMappingData ReadMapping(MappingState state, int index) =>
            new(index, SectionNames(state, state.Segments[index]));

        private static List<string> SectionNames(MappingState state, ELFProgramHeader segment) =>
            MappedNames(state, segment).Where(HasName).ToList();

        private static IEnumerable<string> MappedNames(MappingState state, ELFProgramHeader segment) => IncludedSections(state, segment).Select(state.Name);

        private static string ReadName(MappingState state, int index) => ELFSymbolNameResolver.GetSectionName(state.Parser, index);
        private static bool HasName(string name) => name.Length > 0;
        private static IEnumerable<int> IncludedSections(MappingState state, ELFProgramHeader segment) => CheckedSections(state).Where(new SegmentFilter(state, segment).Matches);
        private sealed record SegmentFilter(MappingState State, ELFProgramHeader Segment)
        {
            internal bool Matches(int index) => IsMapped(State, Segment, index);
        }

        private static IEnumerable<int> CheckedSections(MappingState state) => SectionIndices(state.Parser).TakeWhile(state.BeforeSection);
        private static IEnumerable<int> SectionIndices(ELFParser parser) => Indices(parser.SectionHeaders.Count);
        private static bool Spend(MappingState state) => --state.Budget >= 0;
        private static bool IsMapped(MappingState state, ELFProgramHeader segment, int index) => Contains(segment, state.Parser.SectionHeaders[index]);
        private static bool Contains(ELFProgramHeader segment, ELFSectionHeader section) =>
            Eligible(segment, section) && HasMemory(segment, section) && HasFileContent(segment, section);

        private static bool Eligible(ELFProgramHeader segment, ELFSectionHeader section) =>
            IsAllocated(section) && MatchesTls((ProgramHeaderType)segment.p_type, section);

        private static bool MatchesTls(ProgramHeaderType type, ELFSectionHeader section) =>
            IsTls(section) ? TlsSegment(type, section) : type != ProgramHeaderType.PT_TLS;

        private static bool IsTls(ELFSectionHeader section) => (section.sh_flags & (ulong)SectionAttributes.SHF_TLS) != 0;
        private static bool TlsSegment(ProgramHeaderType type, ELFSectionHeader section) =>
            type == ProgramHeaderType.PT_TLS || InitializedTls(type, section);

        private static bool InitializedTls(ProgramHeaderType type, ELFSectionHeader section) =>
            section.sh_type != (uint)SectionType.SHT_NOBITS && type is ProgramHeaderType.PT_LOAD or ProgramHeaderType.PT_GNU_RELRO;

        private static bool IsAllocated(ELFSectionHeader section) => section.sh_size != 0 && IsAllocFlag(section.sh_flags);
        private static bool IsAllocFlag(ulong flags) => (flags & (ulong)SectionAttributes.SHF_ALLOC) != 0;
        private static bool HasMemory(ELFProgramHeader segment, ELFSectionHeader section) =>
            ContainsRange(segment.p_vaddr, segment.p_memsz, section.sh_addr, section.sh_size);

        private static bool HasFileContent(ELFProgramHeader segment, ELFSectionHeader section) =>
            section.sh_type == (uint)SectionType.SHT_NOBITS || HasFileRange(segment, section);

        private static bool HasFileRange(ELFProgramHeader segment, ELFSectionHeader section) =>
            ContainsRange(segment.p_offset, segment.p_filesz, section.sh_offset, section.sh_size);

        private static bool ContainsRange(ulong start, ulong size, ulong offset, ulong count) =>
            offset >= start && ELFParserUtils.IsRangeWithin(offset - start, count, size);
    }
}
