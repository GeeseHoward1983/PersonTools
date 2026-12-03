namespace PersonalTools.ELFAnalyzer.Models
{
    internal record struct ELFSymbol(uint StName, ulong StValue, ulong StSize, byte StInfo,
        byte StOther, ushort StShndx);
}
