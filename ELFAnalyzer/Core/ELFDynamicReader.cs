using PersonalTools.ELFAnalyzer.Models;
using PersonalTools.Enums;

namespace PersonalTools.ELFAnalyzer.Core
{
    internal static class ELFDynamicReader
    {
        internal static void ReadDynamicEntries(ELFParser parser) => ReadEntries(parser, FindTable(parser));

        private static ELFTableLayout FindTable(ELFParser parser) => FindSectionTable(parser) ?? FindSegmentTable(parser);

        private static ELFTableLayout? FindSectionTable(ELFParser parser) => Nonempty(SectionTables(parser).FirstOrDefault(HasEntries));
        private static ELFTableLayout? Nonempty(ELFTableLayout table) => HasEntries(table) ? table : null;
        private static bool HasEntries(ELFTableLayout table) => table.Count > 0;
        private static IEnumerable<ELFTableLayout> SectionTables(ELFParser parser) => DynamicSections(parser).Select(new SectionTablesReader(parser).Read);
        private sealed record SectionTablesReader(ELFParser Parser)
        {
            internal ELFTableLayout Read(ELFSectionHeader section) => SectionLayout(Parser, section);
        }

        private static IEnumerable<ELFSectionHeader> DynamicSections(ELFParser parser) => parser.SectionHeaders.Where(IsDynamicSection);
        private static bool IsDynamicSection(ELFSectionHeader section) => section.sh_type == (uint)SectionType.SHT_DYNAMIC;

        private static ELFTableLayout SectionLayout(ELFParser parser, ELFSectionHeader section) =>
            Layout(parser, section.sh_offset, section.sh_size, section.sh_entsize);

        private static ELFTableLayout FindSegmentTable(ELFParser parser) =>
            SegmentLayout(parser, parser.ProgramHeaders!.Find(IsDynamicSegment));

        private static bool IsDynamicSegment(ELFProgramHeader header) => header.p_type == (uint)ProgramHeaderType.PT_DYNAMIC;

        private static ELFTableLayout SegmentLayout(ELFParser parser, ELFProgramHeader header) =>
            Layout(parser, header.p_offset, header.p_filesz, (ulong)EntrySize(parser));

        private static ELFTableLayout Layout(ELFParser parser, ulong offset, ulong size, ulong stride) =>
            ELFTableLayout.Create(parser.FileData, offset, stride, Count(size, stride), EntrySize(parser));

        private static ulong Count(ulong size, ulong stride) => stride == 0 ? 0 : size / stride;
        private static int EntrySize(ELFParser parser) => parser.Is64Bit ? ELFConstants.DynamicEntrySize64 : ELFConstants.DynamicEntrySize32;

        private static void ReadEntries(ELFParser parser, ELFTableLayout table)
        {
            parser.DynamicEntries.AddRange(UntilNull(parser, table));
        }

        private static IEnumerable<ELFDynamic> UntilNull(ELFParser parser, ELFTableLayout table) =>
            ReadTable(parser, table).TakeWhile(new DynamicTerminator().Include);

        private static IEnumerable<ELFDynamic> ReadTable(ELFParser parser, ELFTableLayout table) => table.Select(new TableReader(parser, table).Read);

        private sealed record TableReader(ELFParser Parser, ELFTableLayout Table)
        {
            internal ELFDynamic Read(int index) => ReadEntry(Parser, Table, index);
        }

        private sealed class DynamicTerminator
        {
            private bool _ended;
            internal bool Include(ELFDynamic entry) => !_ended && Observe(entry);

            private bool Observe(ELFDynamic entry)
            {
                _ended = IsTerminator(entry);
                return true;
            }
        }
        internal static bool IsTerminator(ELFDynamic entry) => entry.d_tag == (long)DynamicTag.DT_NULL;

        private static ELFDynamic ReadEntry(ELFParser parser, ELFTableLayout table, int index) =>
            ReadDynamic(new ELFRecordReader(table.Entry(parser.FileData, index), parser.Header));

        private static ELFDynamic ReadDynamic(ELFRecordReader reader) => new() { d_tag = reader.SignedWord(), d_val = reader.Word() };
    }
}
