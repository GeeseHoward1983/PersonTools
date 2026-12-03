namespace PersonalTools.ELFAnalyzer.Core
{
    internal static class ELFAttributeLabels
    {
        // Columns: tag number, display name, optional display values starting at zero.
        // Keep format-specific parsing and special tags in ELFAttributeInfo.
        internal const string Arm = """
            4	Tag_CPU_raw_name
            5	Tag_CPU_name
            6	Tag_CPU_arch	Pre-v4	v4	v4T	v5T	v5TE	v5TEJ	v6	v6KZ	v6T2	v6K	v7	v6-M	v6S-M	v7E-M	v8-A	v8-R	v8-M.baseline	v8-M.mainline	v8.1-A	v8.2-A	v8.3-A	v8.1-M.mainline	v9
            7	Tag_CPU_arch_profile
            8	Tag_ARM_ISA_use	No	Yes
            9	Tag_THUMB_ISA_use	No	Thumb-1	Thumb-2	Yes
            10	Tag_FP_arch	No	VFPv1	VFPv2	VFPv3	VFPv3-D16	VFPv4	VFPv4-D16	FP for ARMv8	FPv5/FP-D16 for ARMv8
            11	Tag_WMMX_arch	No	WMMXv1	WMMXv2
            12	Tag_Advanced_SIMD_arch	No	NEONv1	NEONv1 with Fused-MAC	NEON for ARMv8	NEON for ARMv8.1
            13	Tag_PCS_config	None	Bare platform	Linux application	Linux DSO	PalmOS 2004	PalmOS (reserved)	SymbianOS 2004	SymbianOS (reserved)
            14	Tag_ABI_PCS_R9_use	V6	SB	TLS	Unused
            15	Tag_ABI_PCS_RW_data	Absolute	PC-relative	SB-relative	None
            16	Tag_ABI_PCS_RO_data	Absolute	PC-relative	None
            17	Tag_ABI_PCS_GOT_use	None	direct	GOT-indirect
            18	Tag_ABI_PCS_wchar_t	None	??? 1	2	??? 3	4
            19	Tag_ABI_FP_rounding	Unused	Needed
            20	Tag_ABI_FP_denormal	Unused	Needed	Sign only
            21	Tag_ABI_FP_exceptions	Unused	Needed
            22	Tag_ABI_FP_user_exceptions	Unused	Needed
            23	Tag_ABI_FP_number_model	Unused	Finite	RTABI	IEEE 754
            24	Tag_ABI_align_needed
            25	Tag_ABI_align_preserved
            26	Tag_ABI_enum_size	Unused	small	int	forced to int
            27	Tag_ABI_HardFP_use	As Tag_FP_arch	SP only	Reserved	Deprecated
            28	Tag_ABI_VFP_args	AAPCS	VFP registers	custom	compatible
            29	Tag_ABI_WMMX_args	AAPCS	WMMX registers	custom
            30	Tag_ABI_optimization_goals	None	Prefer Speed	Aggressively prefer Speed	Prefer Size	Aggressively prefer Size	Prefer Debug	Aggressively prefer Debug	Reserved
            31	Tag_ABI_FP_optimization_goals	None	Prefer Speed	Aggressively prefer Speed	Prefer Size	Aggressively prefer Size	Prefer Accuracy	Aggressively prefer Accuracy	Reserved
            32	Tag_compatibility
            34	Tag_CPU_unaligned_access	None	v6
            36	Tag_FP_HP_extension	Not Allowed	Allowed
            38	Tag_ABI_FP_16bit_format	None	IEEE 754	Alternative Format
            42	Tag_MPextension_use	Not Allowed	Allowed
            44	Tag_DIV_use	Allowed in Thumb-ISA, v7-R or v7-M	Not allowed	Allowed in v7-A with integer division extension
            46	Tag_DSP_extension	Follow architecture	Allowed
            48	Tag_MVE_arch	No MVE	MVE Integer only	MVE Integer and Floating Point
            64	Tag_nodefaults
            65	Tag_also_compatible_with
            66	Tag_T2EE_use	Not Allowed	Allowed
            67	Tag_conformance
            68	Tag_Virtualization_use	Not Allowed	TrustZone	Virtualization Extensions	TrustZone and Virtualization Extensions
            70	Tag_MPextension_use	Not Allowed	Allowed
            """;

        internal const string Riscv = """
            4	Tag_RISCV_stack_align
            5	Tag_RISCV_arch
            6	Tag_RISCV_unaligned_access
            8	Tag_RISCV_priv_spec
            10	Tag_RISCV_priv_spec_minor
            12	Tag_RISCV_priv_spec_revision
            14	Tag_RISCV_atomic_abi
            16	Tag_RISCV_x3_reg_usage
            """;

        internal const string PowerPc = """
            4	Tag_GNU_Power_ABI_FP
            8	Tag_GNU_Power_ABI_Vector
            12	Tag_GNU_Power_ABI_Struct_Return
            """;

        internal const string Mips = """
            4	Tag_GNU_MIPS_ABI_FP	Hard or soft float	Hard float (double precision)	Hard float (single precision)	Soft float	Hard float (MIPS32r2 64-bit FPU 12 callee-saved)	Hard float (32-bit CPU, Any FPU)	Hard float (32-bit CPU, 64-bit FPU)	Hard float compat (32-bit CPU, 64-bit FPU)
            8	Tag_GNU_MIPS_ABI_MSA	Any	128-bit MSA
            """;
    }
}
