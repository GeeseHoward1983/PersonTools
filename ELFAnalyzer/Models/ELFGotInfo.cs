namespace PersonalTools.ELFAnalyzer.Models
{
    internal sealed record ELFGotInfo(string Number, string Offset, string Value, string Type,
        string Symbol, string SectionName);
}
