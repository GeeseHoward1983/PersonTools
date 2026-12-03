namespace PersonalTools.ELFAnalyzer.Models
{
    internal sealed record ProgramHeaderInfo(string Type, string Offset, string VirtAddr, string PhysAddr,
        string FileSize, string MemSize, string Flags, string Align);
}
