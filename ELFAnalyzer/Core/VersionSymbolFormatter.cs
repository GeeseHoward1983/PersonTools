using PersonalTools.ELFAnalyzer.Models;
using PersonalTools.Enums;
using System.Globalization;

namespace PersonalTools.ELFAnalyzer.Core
{
    internal static class VersionSymbolFormatter
    {
        internal static string GetFormattedVersionSymbolInfo(ELFParser parser) =>
            FormatSymbols(parser, Section(parser, SectionType.SHT_GNU_versym));

        private static string FormatSymbols(ELFParser parser, ELFSectionHeader section) => section.sh_type == 0
            ? "Version symbols section '.gnu.version' not found or empty." + Environment.NewLine : SymbolTitle(parser, section) + SymbolRows(parser);

        private static string SymbolTitle(ELFParser parser, ELFSectionHeader section) =>
            Title("symbols", ".gnu.version", parser.VersionSymbols.Length) + Location(parser, section, 6);

        private static string Title(string kind, string name, long count) => FormattableString.Invariant($"Version {kind} section '{name}' contains {count} entries:{Environment.NewLine}");

        private static string Location(ELFParser parser, ELFSectionHeader section, int offsetWidth) =>
            FormattableString.Invariant($"  地址: 0x{section.sh_addr:x16}  Offset: 0x{Offset(section, offsetWidth)}  Link: {section.sh_link} ({LinkedName(parser, section)}){Environment.NewLine}");

        private static string Offset(ELFSectionHeader section, int width) => section.sh_offset.ToString("x" + width.ToString(CultureInfo.InvariantCulture), CultureInfo.InvariantCulture);
        private static string LinkedName(ELFParser parser, ELFSectionHeader section) => ELFSymbolNameResolver.GetSectionName(parser, unchecked((int)section.sh_link));
        private static ELFSectionHeader Section(ELFParser parser, SectionType type) => VersionSymbolParser.Sections(parser, type).FirstOrDefault();

        private static string SymbolRows(ELFParser parser) => FormatRows(new SymbolFormatter(parser), SymbolGroups(parser));
        private static IEnumerable<ushort[]> SymbolGroups(ELFParser parser) => parser.VersionSymbols.Chunk(4);
        private static string FormatRows(SymbolFormatter formatter, IEnumerable<ushort[]> groups) => string.Concat(groups.Select(formatter.Row));

        private sealed record SymbolFormatter(ELFParser Parser)
        {
            internal string Row(ushort[] row, int index) => FormatSymbolRow(index * 4, ELFSequence.Join(row, Entry));
            private string Entry(ushort raw) => Symbol(Parser, raw);
        }

        private static string FormatSymbolRow(int startIndex, string entries) => FormattableString.Invariant($" {startIndex:x3}:{entries}{Environment.NewLine}");

        private static string Symbol(ELFParser parser, ushort raw) => FormatSymbol(parser, ELFSymbolNameResolver.VersionIndex(raw), Hidden(raw));
        private static string Hidden(ushort raw) => (raw & 0x8000) != 0 ? "h" : "";
        private static string FormatSymbol(ELFParser parser, ushort index, string hidden) => FormattableString.Invariant($" {index:D3}{hidden} ({VersionLabel(parser, index)})");
        private static string VersionLabel(ELFParser parser, ushort index) => index switch { 0 => "*本地*", 1 => "*全局*", _ => ELFSymbolNameResolver.VersionName(parser, index) };

        internal static string GetFormattedVersionDependencyInfo(ELFParser parser) => FormatNeeds(parser, Section(parser, SectionType.SHT_GNU_verneed));
        private static string FormatNeeds(ELFParser parser, ELFSectionHeader section) => section.sh_type == 0 ? "" : FormatNeeds(parser, section, VersionSymbolParser.ReadNeeds(parser, section).ToArray());
        private static string FormatNeeds(ELFParser parser, ELFSectionHeader section, VersionSymbolParser.Need[] needs) =>
            Title("needs", ".gnu.version_r", needs.Length) + Location(parser, section, 8) + NeedRows(needs);

        private static string NeedRows(VersionSymbolParser.Need[] needs) => needs.Length == 0
            ? "  No version dependencies found." + Environment.NewLine : string.Concat(needs.Select(NeedRow));

        private static string NeedRow(VersionSymbolParser.Need need) => NeedTitle(need) + string.Concat(need.Versions.Select(AuxRow));
        private static string NeedTitle(VersionSymbolParser.Need need) => FormattableString.Invariant($"  {VersionOffset(need.Offset)}: 版本: {need.Revision}  文件: {need.File}  计数: {need.Count}{Environment.NewLine}");
        private static string AuxRow(VersionSymbolParser.NeedAux aux) => FormattableString.Invariant($"  {VersionOffset(aux.Offset)}: 名称: {aux.Name}  标志: {Flags(aux.Flags)}  版本: {aux.Index}{Environment.NewLine}");
        private static string VersionOffset(int offset) => offset == 0 ? "000000" : $"0x{offset:x4}";

        internal static string GetFormattedVersionDefinitionInfo(ELFParser parser) => FormatDefinitions(parser, Section(parser, SectionType.SHT_GNU_verdef));
        private static string FormatDefinitions(ELFParser parser, ELFSectionHeader section) =>
            section.sh_type == 0 ? "" : FormatDefinitions(parser, section, VersionSymbolParser.ReadDefinitions(parser, section).ToArray());

        private static string FormatDefinitions(ELFParser parser, ELFSectionHeader section, VersionSymbolParser.Definition[] entries) =>
            Title("definition", ".gnu.version_d", entries.Length) + Location(parser, section, 6) + string.Concat(entries.Select(DefinitionRow));

        private static string DefinitionRow(VersionSymbolParser.Definition item) =>
            FormattableString.Invariant($"  {VersionOffset(item.Offset)}: Rev: {item.Revision}  Flags: {Flags(item.Flags)}  Index: {item.Index}  Cnt: {item.Count}  名称：{item.Name}{Environment.NewLine}")
            + string.Concat(item.Parents.Select(ParentRow));

        private static string ParentRow(string parent, int index) =>
            FormattableString.Invariant($"    Parent {index + 1}: {parent}{Environment.NewLine}");

        private static string Flags(ushort flags) => flags == 0 ? "none" : JoinFlags(flags);
        private static string JoinFlags(ushort flags) => string.Join(" | ", FlagNames(flags).Where(HasText));
        private static string[] FlagNames(ushort flags) => [BaseFlag(flags), WeakFlag(flags), UnknownFlags(flags)];
        private static bool HasText(string part) => part.Length != 0;
        private static string BaseFlag(ushort flags) => (flags & 1) != 0 ? "BASE" : "";
        private static string WeakFlag(ushort flags) => (flags & 2) != 0 ? "WEAK" : "";
        private static string UnknownFlags(ushort flags) => Unknown(flags & ~3);
        private static string Unknown(int flags) => flags == 0 ? "" : $"<unknown: {flags:x}>";
    }
}
