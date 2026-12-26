using System.Reflection.PortableExecutable;

namespace PersonalTools.PEAnalyzer.Models
{
    /// <summary>
    /// CLR信息
    /// </summary>
    internal sealed class CLRInfo
    {
        public ushort MajorRuntimeVersion { get; set; }
        public ushort MinorRuntimeVersion { get; set; }
        public uint Flags { get; set; }
        public uint EntryPointTokenOrRva { get; set; }
        public bool HasMetaData { get; set; }
        public bool HasResources { get; set; }
        public bool HasStrongNameSignature { get; set; }
        public bool IsILonly => HasFlag(CorFlags.ILOnly);
        public bool Is32BitRequired => HasFlag(CorFlags.Requires32Bit);
        public bool Is32BitPreferred => HasFlag(CorFlags.Prefers32Bit);
        public bool IsStrongNameSigned => HasFlag(CorFlags.StrongNameSigned);

        private bool HasFlag(CorFlags flag) => ((CorFlags)Flags & flag) != 0;

        // 保存PE头中的Machine字段，用于更准确地判断架构
        public ushort PEMachineType { get; set; }

        // 获取运行时版本描述
        public string RuntimeVersion => $"{MajorRuntimeVersion}.{MinorRuntimeVersion}";

        // Only an IL-only I386 image can use the architecture-neutral CorFlags interpretation.
        public string Architecture => PEMachineType == 0x014C ? I386Architecture() : NativeArchitecture(PEMachineType);

        private string I386Architecture()
            => IsILonly ? ILArchitecture(Is32BitRequired, Is32BitPreferred) : "x86";

        private static string ILArchitecture(bool required, bool preferred) => (required, preferred) switch
        {
            (true, true) => "Any CPU (32-bit preferred)",
            (true, false) => "x86",
            (false, false) => "Any CPU",
            _ => "Unknown", // 32BITPREFERRED without 32BITREQUIRED is reserved.
        };

        private static string NativeArchitecture(ushort machine) => machine switch
        {
            0x8664 => "x64",
            0xAA64 => "ARM64",
            0x01C0 or 0x01C2 or 0x01C4 => "ARM",
            0x0200 => "IA64",
            _ => "Unknown",
        };

        public List<string> FlagDescriptions => [.. EnumerateFlagDescriptions()];

        private static readonly (CorFlags Flag, string Description)[] FlagLabels = CreateFlagLabels();

        private static (CorFlags Flag, string Description)[] CreateFlagLabels() =>
        [
            (CorFlags.ILOnly, "IL Only"), .. BitnessLabels(), (CorFlags.StrongNameSigned, "Strong Name Signed"),
        ];

        private IEnumerable<string> EnumerateFlagDescriptions() => FlagLabels.Where(IsSet).Select(DescribeFlag);

        // 32BITREQUIRED and 32BITPREFERRED encode a single mode, not two independent labels.
        private const CorFlags BitnessMask = CorFlags.Requires32Bit | CorFlags.Prefers32Bit;
        private static (CorFlags Flag, string Description)[] BitnessLabels() =>
        [
            (CorFlags.Requires32Bit, "32-Bit Required"), (BitnessMask, "32-Bit Preferred"),
            (CorFlags.Prefers32Bit, "32-Bit Reserved"),
        ];

        private bool IsSet((CorFlags Flag, string Description) entry)
            => (entry.Flag & BitnessMask) == 0 ? HasFlag(entry.Flag) : BitnessMode == entry.Flag;
        private CorFlags BitnessMode => (CorFlags)Flags & BitnessMask;
        private static string DescribeFlag((CorFlags Flag, string Description) entry) => entry.Description;
    }
}
