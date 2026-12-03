using PersonalTools.ELFAnalyzer.Models;
using PersonalTools.Enums;

namespace PersonalTools.ELFAnalyzer.Core
{
    internal static class ELFDynamicTableReader
    {
        internal static IEnumerable<ELFDynamic> GetEntries(ELFParser parser) =>
            parser.DynamicEntries.Take(CountThroughTerminator(parser.DynamicEntries));

        private static int CountThroughTerminator(List<ELFDynamic> entries) => Limit(entries.Count, entries.FindIndex(ELFDynamicReader.IsTerminator));
        private static int Limit(int count, int index) => index < 0 ? count : index + 1;

        internal static ulong? FindValue(ELFParser parser, DynamicTag tag) => GetValue(FindEntry(parser, tag));
        private static ELFDynamic FindEntry(ELFParser parser, DynamicTag tag) => GetEntries(parser).FirstOrDefault(new TagFilter(tag).Matches);
        private static ulong? GetValue(ELFDynamic entry) => entry.d_tag == 0 ? null : entry.d_val;
        private readonly record struct TagFilter(DynamicTag Tag)
        {
            internal bool Matches(ELFDynamic entry) => entry.d_tag == (long)Tag;
        }

        internal static ELFDynamicStringData ReadString(ELFParser parser, ulong offset) => ReadString(StringTable(parser), offset);

        private static ELFDynamicStringData ReadString(ReadOnlySpan<byte> table, ulong offset) =>
            new(!table.IsEmpty, offset < (ulong)table.Length ? ELFParserUtils.ReadCString(table[(int)offset..]) : string.Empty);

        private static ReadOnlySpan<byte> StringTable(ELFParser parser) =>
            ReadTable(parser, FindValue(parser, DynamicTag.DT_STRTAB), FindValue(parser, DynamicTag.DT_STRSZ));

        private static ReadOnlySpan<byte> ReadTable(ELFParser parser, ulong? address, ulong? size) =>
            address is ulong start && size is > 0 ? ReadTableAt(parser, start, size.Value) : [];

        private static ReadOnlySpan<byte> ReadTableAt(ELFParser parser, ulong address, ulong size) =>
            ELFVirtualAddressReader.ReadFileBytes(parser, address, size, SectionType.SHT_STRTAB);
    }
}
