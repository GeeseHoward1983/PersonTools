namespace PersonalTools.ELFAnalyzer.Models
{
    internal sealed record ELFSectionHeaderInfo(int Index, string Name, string Type, string Address,
        string Offset, string Size, string EntSize, string Flags,
        string Link, string Info, string Align);
}
