namespace PersonalTools.ELFAnalyzer.Models
{
    internal record struct ELFProgramHeader(uint p_type, ulong p_offset, ulong p_vaddr, ulong p_paddr,
        ulong p_filesz, ulong p_memsz, uint p_flags, ulong p_align);
}
