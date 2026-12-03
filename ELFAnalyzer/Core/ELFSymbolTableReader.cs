using PersonalTools.ELFAnalyzer.Models;
using PersonalTools.Enums;

namespace PersonalTools.ELFAnalyzer.Core
{
    internal static class ELFSymbolTableReader
    {
        internal static void ReadSymbolTables(ELFParser parser)
        {
            for (int i = 0; i < parser.SectionHeaders.Count; i++) ReadPrimaryTable(parser, i);
        }

        private static void ReadPrimaryTable(ELFParser parser, int index)
        {
            ReadPrimaryTable(parser, parser.SectionHeaders[index], index);
        }

        private static void ReadPrimaryTable(ELFParser parser, ELFSectionHeader section, int index)
        {
            if (CanRegister(parser, section)) RegisterTable(parser, section, ReadTable(parser, index));
        }

        private static bool CanRegister(ELFParser parser, ELFSectionHeader section) =>
            IsSymbolTable(section) && !parser.Symbols.ContainsKey((SectionType)section.sh_type) && Layout(parser, section).Count > 0;

        private static void RegisterTable(ELFParser parser, ELFSectionHeader section, List<ELFSymbol> symbols)
        {
            RegisterTable(parser, new SymbolTableLink((SectionType)section.sh_type, section.sh_link), symbols);
        }

        private readonly record struct SymbolTableLink(SectionType Type, uint Index);

        private static void RegisterTable(ELFParser parser, SymbolTableLink link, List<ELFSymbol> symbols)
        {
            StoreSymbols(parser, link, symbols);
            StoreLink(parser, link);
        }

        private static void StoreSymbols(ELFParser parser, SymbolTableLink link, List<ELFSymbol> symbols) => parser.Symbols[link.Type] = symbols;
        private static void StoreLink(ELFParser parser, SymbolTableLink link) => parser.LinkedStrTabIdx[link.Type] = link.Index;

        internal static bool IsSymbolTable(ELFSectionHeader section) =>
            section.sh_type is (uint)SectionType.SHT_SYMTAB or (uint)SectionType.SHT_DYNSYM;

        internal static List<ELFSymbol> ReadTable(ELFParser parser, int index) =>
            parser.GetOrParseSymbols(index, () => ParseTableAt(parser, index));

        private static List<ELFSymbol> ParseTableAt(ELFParser parser, int index) => ParseTable(parser, parser.SectionHeaders[index]);
        private static List<ELFSymbol> ParseTable(ELFParser parser, ELFSectionHeader section) => ReadEntries(parser, Layout(parser, section));

        private static List<ELFSymbol> ReadEntries(ELFParser parser, ELFTableLayout table)
            => table.Read(new TableReader(parser, table).Read);

        private static ELFTableLayout Layout(ELFParser parser, ELFSectionHeader section) =>
            ELFTableLayout.Create(parser.FileData, section.sh_offset, section.sh_entsize, Count(section), EntrySize(parser));

        private sealed record TableReader(ELFParser Parser, ELFTableLayout Table)
        {
            internal ELFSymbol Read(int index) => ReadEntry(Parser, Table, index);
        }

        private static ulong Count(ELFSectionHeader section) => section.sh_entsize == 0 ? 0 : section.sh_size / section.sh_entsize;
        private static int EntrySize(ELFParser parser) => parser.Is64Bit ? ELFConstants.SymbolEntrySize64 : ELFConstants.SymbolEntrySize32;

        private static ELFSymbol ReadEntry(ELFParser parser, ELFTableLayout table, int index) =>
            ReadSymbol(new ELFRecordReader(table.Entry(parser.FileData, index), parser.Header), parser.Is64Bit);

        private static ELFSymbol ReadSymbol(ELFRecordReader reader, bool wide) => wide ? Read64(reader) : Read32(reader);
        private static ELFSymbol Read64(ELFRecordReader reader) => Read64(ref reader, reader.UInt32(), reader.Byte(), reader.Byte(), reader.Half());
        private static ELFSymbol Read64(ref ELFRecordReader reader, uint name, byte info, byte other, ushort section) =>
            new(name, reader.Word(), reader.Word(), info, other, section);
        private static ELFSymbol Read32(ELFRecordReader reader) => new(reader.UInt32(), reader.Word(), reader.Word(), reader.Byte(), reader.Byte(), reader.Half());
    }
}
