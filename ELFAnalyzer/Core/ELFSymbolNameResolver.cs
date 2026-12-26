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
            type == SectionType.SHT_DYNSYM ? VersionedName(name, parser, symbol, index) : name;

        private static string VersionedName(string name, ELFParser parser, ELFSymbol symbol, int index) =>
            VersionedName(name, parser, symbol, index, Versions(parser, symbol));

        private static ushort[] Versions(ELFParser parser, ELFSymbol symbol) => parser.VersionTables.Count == 0
            ? parser.VersionSymbols : parser.VersionTables.GetValueOrDefault(symbol.SymbolTable) ?? [];

        private static string VersionedName(string name, ELFParser parser, ELFSymbol symbol, int index, ushort[] versions) =>
            HasVersion(name, versions, index) ? FormatVersion(name, parser, symbol, versions[index]) : name;

        private static bool HasVersion(string name, ushort[] versions, int index) =>
            name.Length != 0 && (uint)index < versions.Length;

        internal static ushort VersionIndex(ushort raw) => (ushort)(raw & 0x7fff);

        private static string FormatVersion(string name, ELFParser parser, ELFSymbol symbol, ushort raw) =>
            FormatVersion(name, parser, symbol, raw, VersionIndex(raw));

        private static string FormatVersion(string name, ELFParser parser, ELFSymbol symbol, ushort raw, ushort index) =>
            index < 2 ? name : AppendVersion(name, VersionName(parser, index), IsDefault(parser, symbol, raw));

        private static string AppendVersion(string name, string version, bool isDefault) =>
            name == version ? name : name + (isDefault ? "@@" : "@") + version;

        private static bool IsDefault(ELFParser parser, ELFSymbol symbol, ushort raw) =>
            symbol.StShndx != 0 && parser.VersionDefinitions.ContainsKey(raw); // 隐藏位未清除时不匹配默认定义。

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
