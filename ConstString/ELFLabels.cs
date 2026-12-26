using PersonalTools.Enums;

namespace PersonalTools.ConstString;

// Processor-specific numbers overlap. Only use these names for the matching ABI.
internal static class ELFLabels
{
    internal const uint SHT_RELR = 19;
    internal const uint Attributes = 0x70000003;
    internal const uint ExceptionIndex = 0x70000001;

    internal static bool ProcessorSpecific(ulong value) => value is >= 0x70000000 and <= 0x7fffffff;
    internal static bool Mips(EMachine machine) => machine is EMachine.EM_MIPS or EMachine.EM_MIPS_RS3_LE;
    internal static string Unknown(ulong value) => $"UNKNOWN({value})";

    internal static string Section(uint type, EMachine machine) => (machine, type) switch
    {
        (EMachine.EM_RISCV, Attributes) => "SHT_RISCV_ATTRIBUTES",
        _ => Unknown(type)
    };

    internal static string Segment(uint type, EMachine machine) => (machine, type) switch
    {
        (EMachine.EM_RISCV, Attributes) => "PT_RISCV_ATTRIBUTES",
        (_, ExceptionIndex) when Mips(machine) => "PT_MIPS_RTPROC",
        _ => Unknown(type)
    };

    internal static string Dynamic(ulong tag, EMachine machine) => (machine, tag) switch
    {
        (EMachine.EM_PPC64, 0x70000001) => "DT_PPC64_OPD",
        (EMachine.EM_PPC64, 0x70000002) => "DT_PPC64_OPDSZ",
        _ => Unknown(tag)
    };

    internal static string? RelativeTag(ulong tag) => tag switch
    {
        35 => "DT_RELRSZ",
        36 => "DT_RELR",
        37 => "DT_RELRENT",
        _ => null
    };

    internal static string ProcessorFlag(EMachine machine) => machine switch
    {
        EMachine.EM_ARM => "y",
        _ when Mips(machine) => " (SHF_MIPS_MERGE)",
        _ => " (0x20000000)"
    };
}
