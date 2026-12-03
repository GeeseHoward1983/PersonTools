using PersonalTools.Enums;

namespace PersonalTools.ELFAnalyzer.Core
{
    internal static class ELFRelocation
    {
        private readonly record struct Architecture(Type Enum, string Prefix);

        public static string GetRelocationTypeName(uint type, ushort machine) => Format(type, FindArchitecture((EMachine)machine));
        private static string Format(uint type, Architecture? architecture) => architecture is Architecture known ? FormatKnown(type, known) : $"R_UNKNOWN({type})";
        private static string FormatKnown(uint type, Architecture architecture) => ELFParserUtils.GetTypeName(architecture.Enum, type, architecture.Prefix);

        private static Architecture For<TEnum>(string prefix) where TEnum : struct, Enum => new(typeof(TEnum), prefix);

        private static Architecture? FindArchitecture(EMachine machine) => GeneralPurpose(machine) ?? WorkstationAndServer(machine) ?? Embedded(machine);

        private static Architecture? GeneralPurpose(EMachine machine) => machine switch
        {
            EMachine.EM_X86_64 => For<X86_64RelocationType>("R_X86_64_"),
            EMachine.EM_386 => For<I386RelocationType>("R_386_"),
            EMachine.EM_ARM => For<ARMRelocationType>("R_ARM_"),
            EMachine.EM_AARCH64 => For<AArch64RelocationType>("R_AARCH64_"),
            EMachine.EM_MIPS or EMachine.EM_MIPS_RS3_LE => For<MipsRelocationType>("R_MIPS_"),
            EMachine.EM_LOONGARCH => For<LoongArchRelocationType>("R_LARCH_"),
            EMachine.EM_RISCV => For<RISCVRelocationType>("R_RISCV_"),
            _ => null
        };

        private static Architecture? WorkstationAndServer(EMachine machine) => machine switch
        {
            EMachine.EM_SPARC or EMachine.EM_SPARCV9 => For<SPARCRelocationType>("R_SPARC_"),
            EMachine.EM_PARISC => For<HPPARelocationType>("R_PARISC_"),
            EMachine.EM_ALPHA => For<AlphaRelocationType>("R_ALPHA_"),
            EMachine.EM_PPC => For<PowerPCRelocationType>("R_PPC_"),
            EMachine.EM_PPC64 => For<PowerPC64RelocationType>("R_PPC64_"),
            EMachine.EM_IA_64 => For<IA64RelocationType>("R_IA64_"),
            EMachine.EM_S390 => For<S390RelocationType>("R_390_"),
            _ => null
        };

        private static Architecture? Embedded(EMachine machine) => machine switch
        {
            EMachine.EM_68K => For<M68kRelocationType>("R_68K_"),
            EMachine.EM_CRIS => For<CRISRelocationType>("R_CRIS_"),
            EMachine.EM_MN10300 => For<AM33RelocationType>("R_MN10300_"),
            EMachine.EM_M32R => For<M32RRelocationType>("R_M32R_"),
            EMachine.EM_MICROBLAZE => For<MicroBlazeRelocationType>("R_MICROBLAZE_"),
            EMachine.EM_ALTERA_NIOS2 => For<Nios2RelocationType>("R_NIOS2_"),
            _ => Tile(machine)
        };

        private static Architecture? Tile(EMachine machine) => machine switch
        {
            EMachine.EM_TILEPRO => For<TILEProRelocationType>("R_TILEPRO_"),
            EMachine.EM_TILEGX => For<TILEGxRelocationType>("R_TILEGX_"),
            _ => null
        };
    }
}
