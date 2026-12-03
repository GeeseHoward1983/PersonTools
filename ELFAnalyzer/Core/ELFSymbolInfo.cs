using PersonalTools.Enums;

namespace PersonalTools.ELFAnalyzer.Core
{
    internal static class ELFSymbolInfo
    {
        public static string GetSymbolType(byte stInfo)
        {
            return ELFParserUtils.GetTypeName(typeof(SymbolType), Type(stInfo), "");
        }

        public static string GetSymbolBinding(byte stInfo)
        {
            return ELFParserUtils.GetTypeName(typeof(SymbolBinding), Binding(stInfo), "");
        }

        public static string GetSymbolVisibility(byte stOther)
        {
            return ELFParserUtils.GetTypeName(typeof(SymbolVisibility), Visibility(stOther), "");
        }
        private static byte Type(byte info) => (byte)(info & 15);
        private static byte Binding(byte info) => (byte)(info >> 4);
        private static byte Visibility(byte other) => (byte)(other & 3);
    }
}