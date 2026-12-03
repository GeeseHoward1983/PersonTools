using PersonalTools.Enums;
using PersonalTools.ELFAnalyzer.Models;

namespace PersonalTools.ELFAnalyzer.Core
{
    internal static class ELFSectionHeaderReader
    {
        public static string GetSectionType(uint shType)
        {
            // 同值别名：边界标记(SHT_HIOS/SHT_HISUNW、SHT_LOSUNW)与真实段类型共值，Enum.GetName 对重复值返回不确定；
            // 对常见真实段类型显式优先返回与 readelf 一致的名字（.gnu.version 段 sh_type=0x6fffffff 为常见情形）。
            return shType switch
            {
                0x6fffffff => "SHT_GNU_versym",
                0x6ffffffa => "SHT_SUNW_move",
                _ => ELFParserUtils.GetTypeName(typeof(SectionType), shType, ""),
            };
        }

        // 节标志位 → 字符（顺序与 readelf 一致）
        private static readonly (SectionAttributes Flag, char Char)[] s_sectionFlagChars = ELFLabelTable.SectionFlags(ELFSectionLabels.Flags);

        public static string GetSectionFlags(ulong flags) => new(FlagChars(flags).ToArray());
        private static IEnumerable<char> FlagChars(ulong flags) => MatchingFlags(flags).Select(FlagChar);
        private static IEnumerable<(SectionAttributes Flag, char Char)> MatchingFlags(ulong flags) => s_sectionFlagChars.Where(new FlagFilter(flags).Matches);
        private static char FlagChar((SectionAttributes Flag, char Char) item) => item.Char;
        private readonly record struct FlagFilter(ulong Flags)
        {
            internal bool Matches((SectionAttributes Flag, char Char) item) => Includes(item.Flag);
            private bool Includes(SectionAttributes flag) => (Flags & (ulong)flag) != 0;
        }

        internal static void ReadSectionHeaders(ELFParser parser)
        {
            StoreSections(parser, SectionLayout(parser));
        }

        private static ELFTableLayout SectionLayout(ELFParser parser) => Layout(parser, SectionCount(parser));
        private static void StoreSections(ELFParser parser, ELFTableLayout table) => parser.SectionHeaders = ReadTable(parser, table);
        private static List<ELFSectionHeader> ReadTable(ELFParser parser, ELFTableLayout table) => table.Read(new TableReader(parser, table).Read);

        internal static ELFSectionHeader ReadSectionZero(ELFParser parser) => ReadFirstEntry(parser, Layout(parser, 1));
        private static ELFSectionHeader ReadFirstEntry(ELFParser parser, ELFTableLayout table) => table.Count == 1 ? ReadEntry(parser, table, 0) : default;
        private static ulong SectionCount(ELFParser parser) => parser.Header.e_shnum != 0 ? parser.Header.e_shnum : parser.SectionZero.sh_size;

        private sealed record TableReader(ELFParser Parser, ELFTableLayout Table)
        {
            internal ELFSectionHeader Read(int index) => ReadEntry(Parser, Table, index);
        }

        private static ELFTableLayout Layout(ELFParser parser, ulong count) =>
            ELFTableLayout.Create(parser.FileData, parser.Header.e_shoff, parser.Header.e_shentsize, count, RecordSize(parser));

        private static int RecordSize(ELFParser parser) => parser.Is64Bit ? ELFConstants.SectionHeaderSize64 : ELFConstants.SectionHeaderSize32;

        private static ELFSectionHeader ReadEntry(ELFParser parser, ELFTableLayout table, int index) =>
            ReadSection(new ELFRecordReader(table.Entry(parser.FileData, index), parser.Header));

        private static ELFSectionHeader ReadSection(ELFRecordReader reader) =>
            ReadSection(ref reader, reader.UInt32(), reader.UInt32(), reader.Word());

        private static ELFSectionHeader ReadSection(ref ELFRecordReader reader, uint name, uint type, ulong flags) =>
            new(name, type, flags, reader.Word(), reader.Word(), reader.Word(), reader.UInt32(), reader.UInt32(), reader.Word(), reader.Word());
    }
}
