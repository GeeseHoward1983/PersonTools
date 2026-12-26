namespace PersonalTools.ELFAnalyzer.Models
{
    internal record struct ELFSymbol(uint StName, ulong StValue, ulong StSize, byte StInfo,
        byte StOther, ushort StShndx)
    {
        public readonly bool IsExtended => StShndx == ushort.MaxValue;
        internal uint SymbolTable { get; init; }
        internal uint? StringTable { get; init; }
        public uint? ExtendedIndex { get; init; }
        public readonly uint SectionIndex => IsExtended ? ExtendedIndex ?? 0 : StShndx;
    }
}
