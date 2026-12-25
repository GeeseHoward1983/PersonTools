using PersonalTools.ELFAnalyzer.Core;
using PersonalTools.ELFAnalyzer.Models;
using PersonalTools.Enums;

namespace PersonalTools.ELFAnalyzer.Presentation
{
    internal static class ELFSymbolPresentation
    {


        internal static List<ELFSymbolTableInfo> GetSymbolTableInfoList(ELFParser parser, SectionType type) =>
            FormatSymbols(parser, type, parser.Symbols.GetValueOrDefault(type) ?? []);

        private static List<ELFSymbolTableInfo> FormatSymbols(ELFParser parser, SectionType type, List<ELFSymbol> symbols) =>
            ELFSequence.Read(symbols.Count, new SymbolFormatter(parser, type, symbols).Format);

        private sealed record SymbolFormatter(ELFParser Parser, SectionType Type, List<ELFSymbol> Symbols)
        {
            internal ELFSymbolTableInfo Format(int index) => CreateSymbolInfo(Parser, Symbols[index], Type, index);
        }

        private static ELFSymbolTableInfo CreateSymbolInfo(ELFParser parser, ELFSymbol symbol, SectionType type, int index) =>
            FormatSymbol(parser.Is64Bit, symbol, index, ELFSymbolDisplayNameResolver.Resolve(parser, symbol, type, index));

        private static ELFSymbolTableInfo FormatSymbol(bool wide, ELFSymbol symbol, int index, string name) =>
            new(index, Address(wide, symbol), Size(symbol), Type(symbol), Binding(symbol), Visibility(symbol), IndexName(symbol), name) { NumericSize = symbol.StSize };

        private static string IndexName(ELFSymbol symbol) => symbol.IsExtended ? ExtendedName(symbol) : GetSectionIndexName(symbol.StShndx);
        private static string ExtendedName(ELFSymbol symbol) => symbol.ExtendedIndex is uint value ? $"{value}" : "XINDEX (缺失或无效)";

        private static string Address(bool wide, ELFSymbol symbol) => ELFValueFormatting.Address(symbol.StValue, wide);
        private static string Size(ELFSymbol symbol) => ELFValueFormatting.Number(symbol.StSize);
        private static string Type(ELFSymbol symbol) => StripSymbolPrefix(ELFSymbolInfo.GetSymbolType(symbol.StInfo));
        private static string Binding(ELFSymbol symbol) => StripSymbolPrefix(ELFSymbolInfo.GetSymbolBinding(symbol.StInfo));
        private static string Visibility(ELFSymbol symbol) => StripSymbolPrefix(ELFSymbolInfo.GetSymbolVisibility(symbol.StOther));

        private static string GetSectionIndexName(ushort index)
        {
            return index switch
            {
                ELFConstants.SHN_UNDEF => "UND",
                ELFConstants.SHN_ABS => "ABS",
                ELFConstants.SHN_COMMON => "COM",
                _ => $"{index}"
            };
        }

        // 去掉 STT_/STB_/STV_ 前缀，与 readelf 输出一致。
        private static string StripSymbolPrefix(string value)
        {
            return HasSymbolPrefix(value) ? value[4..] : value;
        }

        private static bool HasSymbolPrefix(string value)
        {
            return value.Length > 4 && StartsWithKnownPrefix(value);
        }
        private static bool StartsWithKnownPrefix(string value) => value.AsSpan(0, 4) is "STT_" or "STB_" or "STV_";
    }
}
