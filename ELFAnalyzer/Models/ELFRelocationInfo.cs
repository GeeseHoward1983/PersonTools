namespace PersonalTools.ELFAnalyzer.Models
{
    internal sealed record ELFRelocationInfo(string Offset, string Info, string Type, string SymbolValue,
        string Symbol, string Addend, string SectionName)
    {
        public long? NumericAddend { get; init; }
        public int SectionIndex { get; init; }
        public string TargetSection { get; init; } = "";
        public string SymbolTable { get; init; } = "";
    }
}
