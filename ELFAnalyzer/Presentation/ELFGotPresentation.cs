using PersonalTools.ELFAnalyzer.Core;
using PersonalTools.ELFAnalyzer.Models;

namespace PersonalTools.ELFAnalyzer.Presentation
{
    internal static class ELFGotPresentation
    {
        internal static List<ELFGotInfo> GetGotInfoList(ELFParser parser, string name) => FormatEntries(parser, name, ELFGotReader.ReadSection(parser, name));

        private static List<ELFGotInfo> FormatEntries(ELFParser parser, string name, List<ELFGotEntryData> entries) =>
            entries.ConvertAll(new GotFormatter(parser, name).Format);

        private sealed record GotFormatter(ELFParser Parser, string Section)
        {
            internal ELFGotInfo Format(ELFGotEntryData entry) => CreateInfo(Parser, Section, entry);
        }

        private static ELFGotInfo CreateInfo(ELFParser parser, string name, ELFGotEntryData entry) =>
            CreateInfo(parser.Is64Bit, name, entry, ResolveRelocation(parser, entry));

        private static ELFGotInfo CreateInfo(bool wide, string name, ELFGotEntryData entry, (string Type, string Symbol) relocation) =>
            new(FormatIndex(entry), ELFValueFormatting.Address(entry.Address, wide), FormatValue(entry.Value, wide), relocation.Type, relocation.Symbol, name) { NumericIndex = entry.Index };

        private static string FormatIndex(ELFGotEntryData entry) => ELFValueFormatting.Number((ulong)entry.Index);

        private static string FormatValue(ulong? value, bool is64Bit)
        {
            return value.HasValue ? ELFValueFormatting.Address(value.Value, is64Bit) : string.Empty;
        }

        private static (string Type, string Symbol) ResolveRelocation(ELFParser parser, ELFGotEntryData entry)
        {
            return entry.Relocation.HasValue ? GetRelocation(parser, entry.Relocation.Value)
                : (entry.IsReserved ? "保留" : string.Empty, string.Empty);
        }

        private static (string Type, string Symbol) GetRelocation(ELFParser parser, ELFRelocationReference reference)
        {
            return reference.Section.IsRelr ? ("RELR", "") : (ELFRelocation.GetRelocationTypeName(reference.Entry.Type, reference.Section.Machine) ?? "",
                ELFRelocationPresentation.ResolveSymbol(parser, reference.Section, reference.Entry.SymbolIndex).Name);
        }
    }
}
