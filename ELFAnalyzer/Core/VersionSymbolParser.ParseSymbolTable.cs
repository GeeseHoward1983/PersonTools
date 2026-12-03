using PersonalTools.ELFAnalyzer.Models;
using PersonalTools.Enums;

namespace PersonalTools.ELFAnalyzer.Core
{
    internal static partial class VersionSymbolParser
    {
        private static void ParseVersionSymbolTable(ELFParser parser) =>
            parser.VersionSymbols = ReadSymbols(parser, FindSymbolSection(parser));

        private static ELFSectionHeader FindSymbolSection(ELFParser parser) => SymbolSections(parser).FirstOrDefault(new VersymLink(parser).Matches);
        private static IEnumerable<ELFSectionHeader> SymbolSections(ELFParser parser) => Sections(parser, SectionType.SHT_GNU_versym);
        private sealed record VersymLink(ELFParser Parser)
        {
            internal bool Matches(ELFSectionHeader section) => LinksDynamicSymbols(Parser, section);
        }

        private static bool LinksDynamicSymbols(ELFParser parser, ELFSectionHeader section) =>
            section.sh_link < parser.SectionHeaders.Count && IsDynamicSymbols(parser.SectionHeaders[(int)section.sh_link]);

        private static bool IsDynamicSymbols(ELFSectionHeader section) => section.sh_type == (uint)SectionType.SHT_DYNSYM;

        private static ushort[] ReadSymbols(ELFParser parser, ELFSectionHeader section) =>
            ReadSymbols(parser.CopySectionData(section), parser.Header.IsLittleEndian());

        private static ushort[] ReadSymbols(byte[] bytes, bool little) =>
            ReadSymbols(new VersymReader(bytes, little));

        private static ushort[] ReadSymbols(VersymReader reader) => ELFSequence.Select(reader.Count, reader.Read).ToArray();
        private sealed record VersymReader(byte[] Bytes, bool Little)
        {
            internal int Count => Bytes.Length / 2;
            internal ushort Read(int index) => ReadVersion(Bytes, index, Little);
        }

        private static ushort ReadVersion(byte[] bytes, int index, bool little) => ELFParserUtils.ReadUInt16(bytes, index * 2, little);
    }
}
