namespace PersonalTools.ELFAnalyzer.Models
{
    internal record struct ELFSectionHeader(uint sh_name, uint sh_type, ulong sh_flags, ulong sh_addr,
        ulong sh_offset, ulong sh_size, uint sh_link, uint sh_info,
        ulong sh_addralign, ulong sh_entsize);
}
