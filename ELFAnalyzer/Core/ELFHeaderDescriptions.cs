using PersonalTools.ELFAnalyzer.Models;
using PersonalTools.Utils;
using PersonalTools.Enums;
using System.Collections.Frozen;

namespace PersonalTools.ELFAnalyzer.Core
{
    internal static class ELFHeaderDescriptions
    {
        internal static string GetArchitectureName(ELFHeader header)
        {
            return ELFParserUtils.GetTypeName(typeof(EMachine), header.e_machine, "");
        }

        internal static string GetELFClassName(ELFHeader header)
        {
            return ELFParserUtils.GetTypeName(typeof(ELFClass), header.EI_CLASS, "");
        }

        internal static string GetELFDataName(ELFHeader header)
        {
            return ELFParserUtils.GetTypeName(typeof(ELFData), header.EI_DATA, "");
        }

        internal static string GetELFTypeName(ELFHeader header)
        {
            return ELFParserUtils.GetTypeName(typeof(ELFType), header.e_type, "");
        }

        // EI_OSABI 码 → 名称（数据表取代原 switch；未命中回退到 "OS/ABI Unknown"）
        private static readonly FrozenDictionary<ulong, string> s_osabiNames = ELFLabelTable.Numbered(ELFHeaderLabels.OsAbi);

        internal static string GetOSABIName(ELFHeader header)
        {
            return s_osabiNames.TryGetValue(header.EI_OSABI, out string? name) ? name : "OS/ABI Unknown";
        }

        // e_ident 的 EI_VERSION（ELF 版本，EV_CURRENT=1），与 readelf 头部第一处 "Version:" 一致。
        // 注意不要与 32 位 e_version 混用——后者由调用方另行以 0x 形式单独展示。
        internal static string GetReadableVersion(ELFHeader header)
        {
            return header.EI_VERSION switch
            {
                1 => $"{header.EI_VERSION} (current)",
                0 => $"{header.EI_VERSION} (none)",
                _ => $"{header.EI_VERSION}",
            };
        }

        // e_machine 码 → 人类可读描述（数据表取代原 ~230 臂 switch；未命中回退到 GetArchitectureName）
        private static readonly FrozenDictionary<EMachine, string> s_machineDescriptions = ELFLabelTable.Named<EMachine>(ELFHeaderLabels.Machines);

        internal static string GetMachineDescription(ELFHeader header)
        {
            return s_machineDescriptions.TryGetValue((EMachine)header.e_machine, out string? description)
                ? description
                : GetArchitectureName(header);
        }

        internal static string GetFileTypeDescription(ELFHeader header)
        {
            return (ELFType)header.e_type switch
            {
                ELFType.ET_NONE => "未指定类型",
                ELFType.ET_REL => "可重定位文件",
                ELFType.ET_EXEC => "可执行文件",
                ELFType.ET_DYN => "共享对象文件",
                ELFType.ET_CORE => "核心转储文件",
                _ => GetELFTypeName(header),
            };
        }

        internal static string GetEntryPointAddress(ELFHeader header)
        {
            return ELFParserUtils.FormatAddress(header.e_entry);
        }

        internal static string GetHeaderSize(ELFHeader header)
        {
            return $"{header.e_ehsize} (bytes)";
        }

        private static string GetMIPSArchitectureName(uint flags) => MipsArchitecture(flags & 0xF0000000);
        private static string MipsArchitecture(uint value) => value switch
        {
            0x00000000 => "mips1", 0x10000000 => "mips2", 0x20000000 => "mips3", 0x30000000 => "mips4",
            0x40000000 => "mips5", 0x50000000 => "mips32", 0x60000000 => "mips64", 0x70000000 => "mips32r2",
            0x80000000 => "mips64r2", 0x90000000 => "mips32r6", 0xA0000000 => "mips64r6", _ => "unknown"
        };

        private static IEnumerable<string> FormatFlagBits(uint flags, (uint Mask, string Label)[] table) =>
            MatchingBits(flags, table).Select(BitLabel);

        private static IEnumerable<(uint Mask, string Label)> MatchingBits(uint flags, (uint Mask, string Label)[] table) =>
            table.Where(new FlagFilter(flags).Matches);

        private readonly record struct FlagFilter(uint Flags)
        {
            internal bool Matches((uint Mask, string Label) bit) => HasBit(Flags, bit.Mask);
        }

        private static bool HasBit(uint flags, uint mask) => (flags & mask) != 0;
        private static string BitLabel((uint Mask, string Label) bit) => bit.Label;

        private static readonly (uint Mask, string Label)[] s_mipsFlagBits = ELFLabelTable.Flags(ELFHeaderLabels.MipsFlags);

        // ABI 是 0xF000 掩码下的字段值（非位标志），须整体比对
        private static string? GetMIPSAbiName(uint flags)
        {
            return (flags & 0x0000F000) switch
            {
                0x00001000 => "o32",    // E_MIPS_ABI_O32
                0x00002000 => "o64",    // E_MIPS_ABI_O64
                0x00003000 => "eabi32", // E_MIPS_ABI_EABI32
                0x00004000 => "eabi64", // E_MIPS_ABI_EABI64
                _ => null,
            };
        }

        private static readonly (uint Mask, string Label)[] s_ppcFlagBits = ELFLabelTable.Flags(ELFHeaderLabels.PowerPcFlags);

        // SPARC e_flags 位标志（EF_SPARC_*，与 binutils readelf 输出对齐）
        private static readonly (uint Mask, string Label)[] s_sparcFlagBits = ELFLabelTable.Flags(ELFHeaderLabels.SparcFlags);

        private static IEnumerable<string> GetMIPSFormattedELFFlags(uint flags) =>
            MipsFlagsWithAbi(flags).Append(GetMIPSArchitectureName(flags));

        private static IEnumerable<string> MipsFlagsWithAbi(uint flags) =>
            AppendLabel(FormatFlagBits(flags, s_mipsFlagBits), GetMIPSAbiName(flags));

        private static readonly (uint Mask, string Label)[] s_armFlagBits = ELFLabelTable.Flags(ELFHeaderLabels.ArmFlags);

        private static IEnumerable<string> GetARMSFormattedELFFlags(uint flags) => ArmAbi(flags).Concat(FormatFlagBits(flags, s_armFlagBits));
        private static IEnumerable<string> ArmAbi(uint flags) => Labels(ArmVersion(flags), ArmFloatAbi(flags));
        private static IEnumerable<string> Labels(params string?[] labels) => labels.OfType<string>();
        private static string? ArmVersion(uint flags) => (flags >> 24) switch
        {
            0 => "unknown", 1 => "Version1 EABI", 2 => "Version2 EABI", 3 => "Version3 EABI",
            4 => "Version4 EABI", 5 => "Version5 EABI", _ => null
        };
        private static string? ArmFloatAbi(uint flags) => HasBit(flags, 0x400) ? "hard-float ABI" : ArmSoftFloat(flags);
        private static string? ArmSoftFloat(uint flags) => HasBit(flags, 0x200) ? "soft-float ABI" : null;

        private static IEnumerable<string> GetPPCFormattedELFFlags(uint flags) => FormatFlagBits(flags, s_ppcFlagBits);
        private static IEnumerable<string> GetSPARCFormattedELFFlags(uint flags) => FormatFlagBits(flags, s_sparcFlagBits);
        private static IEnumerable<string> GetSPARCV9FormattedELFFlags(uint flags) => AppendLabel(GetSPARCFormattedELFFlags(flags), MemoryModel(flags));
        private static string? MemoryModel(uint flags) => (flags & 3) switch { 0 => "tso", 1 => "pso", 2 => "rmo", _ => null };
        private static IEnumerable<string> AppendLabel(IEnumerable<string> labels, string? label) => label == null ? labels : labels.Append(label);

        internal static string GetFormattedELFFlags(ELFHeader header) => string.Join(", ", ArchitectureFlags(header.e_machine, header.e_flags));
        private static IEnumerable<string> ArchitectureFlags(ushort machine, uint flags) => machine switch
        {
            (ushort)EMachine.EM_MIPS => GetMIPSFormattedELFFlags(flags),
            (ushort)EMachine.EM_ARM => GetARMSFormattedELFFlags(flags),
            (ushort)EMachine.EM_PPC or (ushort)EMachine.EM_PPC64 => GetPPCFormattedELFFlags(flags),
            (ushort)EMachine.EM_SPARCV9 => GetSPARCV9FormattedELFFlags(flags),
            (ushort)EMachine.EM_SPARC or (ushort)EMachine.EM_SPARC32PLUS => GetSPARCFormattedELFFlags(flags),
            _ => [$"0x{flags:X8}"]
        };
    }
}
