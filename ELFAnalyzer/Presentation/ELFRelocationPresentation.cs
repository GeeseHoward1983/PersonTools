using PersonalTools.ELFAnalyzer.Core;
using PersonalTools.ELFAnalyzer.Models;
using PersonalTools.Enums;
using System.Globalization;

namespace PersonalTools.ELFAnalyzer.Presentation
{
    internal static class ELFRelocationPresentation
    {
        internal static List<ELFRelocationInfo> GetRelocationInfoForSpecificSection(ELFParser parser, string name)
        {
            return FormatSection(parser, ELFRelocationReader.ReadSection(parser, name));
        }

        private static List<ELFRelocationInfo> FormatSection(ELFParser parser, ELFRelocationSectionData? section)
        {
            return section == null ? [] : FormatEntries(parser, section);
        }

        internal static List<ELFRelocationInfo> FormatEntries(ELFParser parser, ELFRelocationSectionData section)
        {
            return section.Entries.ConvertAll(new RelocationFormatter(parser, section).Format);
        }

        private sealed record RelocationFormatter(ELFParser Parser, ELFRelocationSectionData Section)
        {
            private string Target { get; } = Label(Parser, Section.Target);
            private string Symbols { get; } = Label(Parser, Section.SymbolTable);
            private static string Label(ELFParser parser, uint index) => index == 0 ? "—" : $"[{index}] {ELFSymbolNameResolver.GetSectionName(parser, (int)index)}";
            internal ELFRelocationInfo Format(ELFRelocationEntryData entry) => CreateInfo(Parser, Section, entry) with
            { SectionIndex = Section.Index, TargetSection = Target, SymbolTable = Symbols };
        }

        private static ELFRelocationInfo CreateInfo(ELFParser parser, ELFRelocationSectionData section, ELFRelocationEntryData entry)
        {
            return CreateInfo(section, entry, ResolveSymbol(parser, section, entry.SymbolIndex));
        }

        private static ELFRelocationInfo CreateInfo(ELFRelocationSectionData section, ELFRelocationEntryData entry,
            (string Name, string Value) symbol) => new(Offset(section, entry), Info(section, entry), RelocationType(section, entry),
                symbol.Value.PadLeft(16), symbol.Name, FormatAddend(entry.Addend), section.Name);

        private static string Offset(ELFRelocationSectionData section, ELFRelocationEntryData entry) => ELFValueFormatting.Hex(entry.Offset, section.Is64Bit);
        private static string Info(ELFRelocationSectionData section, ELFRelocationEntryData entry) => ELFValueFormatting.Hex(entry.Info, section.Is64Bit);
        private static string RelocationType(ELFRelocationSectionData section, ELFRelocationEntryData entry) => ELFRelocation.GetRelocationTypeName(entry.Type, section.Machine);
        private static string FormatAddend(long? value) => value?.ToString(CultureInfo.InvariantCulture) ?? "";

        internal static (string Name, string Value) ResolveSymbol(ELFParser parser, ELFRelocationSectionData section, uint index)
        {
            return index < section.Symbols.Count ? GetSymbol(parser, section.Symbols[(int)index], (int)index, section.SymbolType)
                : (string.Empty, ELFValueFormatting.Hex(0, section.Is64Bit));
        }

        private static (string Name, string Value) GetSymbol(ELFParser parser, ELFSymbol symbol, int index, SectionType type)
        {
            return (ELFSymbolDisplayNameResolver.Resolve(parser, symbol, type, index), ELFValueFormatting.Hex(symbol.StValue, parser.Is64Bit));
        }
    }
}
