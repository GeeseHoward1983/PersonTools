namespace PersonalTools.ELFAnalyzer.Models
{
    internal sealed record ELFSymbolTableInfo(int Number, string Value, string Size, string Type,
        string Bind, string Vis, string Ndx, string Name)
    {
        public ulong NumericSize { get; init; }
    }
}
