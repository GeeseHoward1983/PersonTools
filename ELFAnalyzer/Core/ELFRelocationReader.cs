using PersonalTools.ELFAnalyzer.Models;
using PersonalTools.Enums;
using PersonalTools.ConstString;

namespace PersonalTools.ELFAnalyzer.Core
{
    internal static class ELFRelocationReader
    {
        private sealed record RelocationContext(ELFParser Parser, int Index, ELFSectionHeader Section, string Name,
            byte[] Data, List<ELFSymbol> Symbols, SectionType SymbolType)
        {
            internal ELFRelocationEntryData Read(int index) => ReadEntry(this, index);
        }

        internal static IEnumerable<ELFRelocationSectionData> ReadAll(ELFParser parser) =>
            Enumerable.Range(0, parser.SectionHeaders.Count).Select(new SectionReader(parser).Read).OfType<ELFRelocationSectionData>();

        internal static IEnumerable<ELFRelocationReference> References(ELFRelocationSectionData section) =>
            section.Entries.Select(new ReferencesForSection(section).Create);

        private sealed record ReferencesForSection(ELFRelocationSectionData Section)
        {
            internal ELFRelocationReference Create(ELFRelocationEntryData entry) => new(entry, Section);
        }

        private sealed record SectionReader(ELFParser Parser)
        {
            internal ELFRelocationSectionData? Read(int index) => IsRelocationSection(Parser.SectionHeaders[index]) ? ReadAt(index) : null;
            private ELFRelocationSectionData? ReadAt(int index) => Parser.SectionHeaders[index].sh_entsize == 0 ? null : Parser.GetRelocations(index);
        }

        internal static ELFRelocationSectionData ReadByIndex(ELFParser parser, int index) =>
            parser.SectionHeaders[index].sh_type == ELFLabels.SHT_RELR
                ? ELFRelrReader.Read(parser, index) : ReadRegular(parser, index);

        private static ELFRelocationSectionData ReadRegular(ELFParser parser, int index) =>
            ReadSectionData(CreateContext(parser, index, ELFSymbolNameResolver.GetSectionName(parser, index)));

        internal static ELFRelocationSectionData? ReadSection(ELFParser parser, string name)
        {
            return ReadSectionAtIndex(parser, FindRelocationSection(parser, name));
        }

        private static int FindRelocationSection(ELFParser parser, string sectionName)
        {
            // 同名但非 REL/RELA/RELR 的节不能遮挡后面的真正重定位节。
            return ELFSectionLocator.FindIndex(parser,
                new RelocationFilter(parser, sectionName).Matches);
        }

        private sealed record RelocationFilter(ELFParser Parser, string Name)
        {
            internal bool Matches(int index) => ELFRelocationReader.Matches(Parser, index, Name);
        }

        private static bool Matches(ELFParser parser, int index, string name) =>
            IsRelocationSection(parser.SectionHeaders[index]) && ELFSectionLocator.NameMatches(parser, index, name);

        private static bool IsRelocationSection(ELFSectionHeader section)
        {
            return section.sh_type is ((uint)SectionType.SHT_RELA) or ((uint)SectionType.SHT_REL) or ELFLabels.SHT_RELR;
        }

        private static ELFRelocationSectionData? ReadSectionAtIndex(ELFParser parser, int index)
        {
            return index >= 0 && parser.SectionHeaders[index].sh_entsize != 0 ? parser.GetRelocations(index) : null;
        }

        private static RelocationContext CreateContext(ELFParser parser, int index, string name)
        {
            return new RelocationContext(parser, index, parser.SectionHeaders[index], name, parser.GetSectionData(index),
                ReadRelocationSymbols(parser, (int)parser.SectionHeaders[index].sh_link),
                ResolveSymbolTableType(parser, (int)parser.SectionHeaders[index].sh_link));
        }

        private static ELFRelocationSectionData ReadSectionData(RelocationContext context)
        {
            return CreateSection(context, ReadEntries(context));
        }

        private static ELFRelocationSectionData CreateSection(RelocationContext context, List<ELFRelocationEntryData> entries) =>
            DescribeSection(context, entries) with
            { Index = context.Index, Target = context.Section.sh_info, SymbolTable = context.Section.sh_link };

        private static ELFRelocationSectionData DescribeSection(RelocationContext context, List<ELFRelocationEntryData> entries) =>
            new(context.Name, context.Parser.Is64Bit, context.Parser.Header.E_machine, context.SymbolType, context.Symbols, entries);

        private static List<ELFRelocationEntryData> ReadEntries(RelocationContext context)
        {
            return ELFSequence.Read(GetRelocationEntryCount(context), context.Read);
        }

        private static ELFRelocationEntryData ReadEntry(RelocationContext context, int index) => CreateEntry(context, ReadRelocationEntry(context, index));

        private static int GetRelocationEntryCount(RelocationContext context) =>
            ValidStride(context) ? EntryCount(context.Data.Length, context.Section.sh_entsize) : 0;

        private static bool ValidStride(RelocationContext context) => context.Section.sh_entsize >= (ulong)RecordSize(context);
        private static int EntryCount(int length, ulong stride) => (int)((ulong)length / stride);
        private static bool IsRela(RelocationContext context) => context.Section.sh_type == (uint)SectionType.SHT_RELA;
        private static int RecordSize(RelocationContext context) => WordSize(context.Parser) * WordCount(context);
        private static int WordSize(ELFParser parser) => parser.Is64Bit ? 8 : 4;
        private static int WordCount(RelocationContext context) => IsRela(context) ? 3 : 2;

        private static ELFRelocationEntryData CreateEntry(RelocationContext context, (ulong Offset, ulong Info, long Addend) entry)
        {
            return CreateEntry(context, entry, SplitRelocInfo(context.Parser, entry.Info));
        }

        private static ELFRelocationEntryData CreateEntry(RelocationContext context,
            (ulong Offset, ulong Info, long Addend) entry, (uint Symbol, uint Type) info)
        {
            return new ELFRelocationEntryData(entry.Offset, entry.Info, info.Symbol, info.Type, IsRela(context) ? entry.Addend : null);
        }

        private static List<ELFSymbol> ReadRelocationSymbols(ELFParser parser, int index) =>
            ValidSymbolIndex(parser, index) ? ELFSymbolTableReader.ReadTable(parser, index) : [];

        private static bool ValidSymbolIndex(ELFParser parser, int index) =>
            (uint)index < parser.SectionHeaders.Count && ELFSymbolTableReader.IsSymbolTable(parser.SectionHeaders[index]);

        private static (ulong Offset, ulong Info, long Addend) ReadRelocationEntry(RelocationContext context, int index) =>
            ReadRelocationEntry(context, EntryOffset(context, index));

        private static ulong EntryOffset(RelocationContext context, int index) => (ulong)index * context.Section.sh_entsize;

        private static (ulong Offset, ulong Info, long Addend) ReadRelocationEntry(RelocationContext context, ulong offset) =>
            ReadEntry(ReaderAt(context, offset), IsRela(context));

        private static ELFRecordReader ReaderAt(RelocationContext context, ulong offset) => new(context.Data.AsSpan((int)offset), context.Parser.Header);
        private static (ulong Offset, ulong Info, long Addend) ReadEntry(ELFRecordReader reader, bool addend) => (reader.Word(), reader.Word(), ReadAddend(ref reader, addend));
        private static long ReadAddend(ref ELFRecordReader reader, bool present) => present ? reader.SignedWord() : 0;

        private static (uint Symbol, uint Type) SplitRelocInfo(ELFParser parser, ulong info)
        {
            return parser.Is64Bit ? SplitRelocInfo64(parser, info) : ((uint)(info >> 8), (uint)(info & 0xff));
        }

        private static (uint Symbol, uint Type) SplitRelocInfo64(ELFParser parser, ulong info)
        {
            return parser.Header.E_machine is ((ushort)EMachine.EM_MIPS) or ((ushort)EMachine.EM_MIPS_RS3_LE)
                ? SplitMipsRelocInfo(parser.Header.IsLittleEndian(), info) : ((uint)(info >> 32), (uint)(info & 0xffffffff));
        }

        private static (uint Symbol, uint Type) SplitMipsRelocInfo(bool littleEndian, ulong info)
        {
            // N64 r_info 是 {r_sym, r_ssym, r_type3, r_type2, r_type}，主类型随字节序取不同字节。
            return littleEndian ? ((uint)(info & 0xffffffff), (uint)((info >> 56) & 0xff))
                : ((uint)(info >> 32), (uint)(info & 0xff));
        }

        private static SectionType ResolveSymbolTableType(ELFParser parser, int index)
        {
            return IsStaticSymbolTable(parser, index) ? SectionType.SHT_SYMTAB : SectionType.SHT_DYNSYM;
        }

        private static bool IsStaticSymbolTable(ELFParser parser, int index)
        {
            return ValidSymbolIndex(parser, index) && parser.SectionHeaders[index].sh_type == (uint)SectionType.SHT_SYMTAB;
        }
    }
}
