using PersonalTools.ELFAnalyzer.Models;
using PersonalTools.Enums;

namespace PersonalTools.ELFAnalyzer.Core
{
    internal static class ELFSymbolNameResolver
    {
        internal static string GetSymbolName(ELFParser parser, ELFSymbol symbol, SectionType type, int index) =>
            WithVersion(ReadName(parser, type, symbol), parser, symbol, type, index);

        private static string ReadName(ELFParser parser, SectionType type, ELFSymbol symbol) =>
            ReadString(parser, symbol.StringTable ?? parser.LinkedStrTabIdx.GetValueOrDefault(type), symbol.StName);

        private static string WithVersion(string name, ELFParser parser, ELFSymbol symbol, SectionType type, int index) =>
            name + (name.Length != 0 && type == SectionType.SHT_DYNSYM ? VersionSuffix(parser, symbol, index) : "");

        private static string VersionSuffix(ELFParser parser, ELFSymbol symbol, int index) =>
            (uint)index < parser.VersionSymbols.Length ? FormatVersion(parser, symbol, parser.VersionSymbols[index]) : "";

        private static string FormatVersion(ELFParser parser, ELFSymbol symbol, ushort raw) =>
            VersionIndex(raw) < 2 ? "" : Separator(symbol, raw) + VersionName(parser, VersionIndex(raw));

        internal static ushort VersionIndex(ushort raw) => (ushort)(raw & 0x7fff);
        private static string Separator(ELFSymbol symbol, ushort raw) => symbol.StShndx != 0 && (raw & 0x8000) == 0 ? "@@" : "@";

        internal static string VersionName(ELFParser parser, ushort index) => parser.VersionDefinitions.GetValueOrDefault(index)
            ?? parser.VersionDependencies.GetValueOrDefault(index) ?? $"VER_{index}";

        internal static string GetSectionName(ELFParser parser, int index) =>
            (uint)index < parser.SectionHeaders.Count ? ReadSectionName(parser, parser.SectionHeaders[index]) : "";

        private static string ReadSectionName(ELFParser parser, ELFSectionHeader section) =>
            ReadString(parser, parser.SectionNameIndex, section.sh_name);

        private static string ReadString(ELFParser parser, uint table, uint offset) =>
            ELFParserUtils.ExtractStringFromBytes(ELFParserUtils.GetLinkedStringTable(parser, table), unchecked((int)offset));
    }
}
