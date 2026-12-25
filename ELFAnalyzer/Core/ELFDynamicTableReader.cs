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

        internal static ELFDynamicStringData ReadString(ReadOnlySpan<byte> table, ulong offset) =>
            new(!table.IsEmpty, offset < (ulong)table.Length ? ELFParserUtils.ReadCString(table[(int)offset..]) : string.Empty);

        internal static ReadOnlyMemory<byte> StringMemory(ELFParser parser) =>
            StringMemory(parser, FindValue(parser, DynamicTag.DT_STRTAB), FindValue(parser, DynamicTag.DT_STRSZ));

        private static ReadOnlyMemory<byte> StringMemory(ELFParser parser, ulong? address, ulong? size) =>
            address is ulong start && size is > 0 ? MapStrings(parser, start, size.Value) : default;

        private static ReadOnlyMemory<byte> MapStrings(ELFParser parser, ulong address, ulong size) =>
            Slice(parser, ELFVirtualAddressReader.FindOffset(parser, address, size, SectionType.SHT_STRTAB), size);

        private static ReadOnlyMemory<byte> Slice(ELFParser parser, ulong? offset, ulong size) =>
            offset is ulong start ? parser.FileData.AsMemory((int)start, (int)size) : default;

        private static ReadOnlySpan<byte> StringTable(ELFParser parser) => StringMemory(parser).Span;
    }
}
