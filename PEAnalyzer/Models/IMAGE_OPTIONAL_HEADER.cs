namespace PersonalTools.PEAnalyzer.Models
{
    // 可选头聚合视图：含引用类型数组 DataDirectory 且为属性式结构，不可用 Marshal.PtrToStructure
    // 整体映射，由 PEHeaderParser 手工逐字段读取后填充（非内存布局体，故不标注 [StructLayout]）。
    internal struct IMAGE_OPTIONAL_HEADER
    {
        public ushort Magic { get; set; }
        public byte MajorLinkerVersion { get; set; }
        public byte MinorLinkerVersion { get; set; }
        public uint SizeOfCode { get; set; }
        public uint SizeOfInitializedData { get; set; }
        public uint SizeOfUninitializedData { get; set; }
        public uint AddressOfEntryPoint { get; set; }
        public uint BaseOfCode { get; set; }
        public uint BaseOfData { get; set; }
        public ulong ImageBase { get; set; }
        internal PEWindowsImageLayout WindowsLayout;
        public uint SectionAlignment
        {
            readonly get => WindowsLayout.SectionAlignment;
            set => WindowsLayout.SectionAlignment = value;
        }
        public uint FileAlignment
        {
            readonly get => WindowsLayout.FileAlignment;
            set => WindowsLayout.FileAlignment = value;
        }
        public ushort MajorOperatingSystemVersion
        {
            readonly get => WindowsLayout.MajorOperatingSystemVersion;
            set => WindowsLayout.MajorOperatingSystemVersion = value;
        }
        public ushort MinorOperatingSystemVersion
        {
            readonly get => WindowsLayout.MinorOperatingSystemVersion;
            set => WindowsLayout.MinorOperatingSystemVersion = value;
        }
        public ushort MajorImageVersion
        {
            readonly get => WindowsLayout.MajorImageVersion;
            set => WindowsLayout.MajorImageVersion = value;
        }
        public ushort MinorImageVersion
        {
            readonly get => WindowsLayout.MinorImageVersion;
            set => WindowsLayout.MinorImageVersion = value;
        }
        public ushort MajorSubsystemVersion
        {
            readonly get => WindowsLayout.MajorSubsystemVersion;
            set => WindowsLayout.MajorSubsystemVersion = value;
        }
        public ushort MinorSubsystemVersion
        {
            readonly get => WindowsLayout.MinorSubsystemVersion;
            set => WindowsLayout.MinorSubsystemVersion = value;
        }
        public uint Win32VersionValue
        {
            readonly get => WindowsLayout.Win32VersionValue;
            set => WindowsLayout.Win32VersionValue = value;
        }
        public uint SizeOfImage
        {
            readonly get => WindowsLayout.SizeOfImage;
            set => WindowsLayout.SizeOfImage = value;
        }
        public uint SizeOfHeaders
        {
            readonly get => WindowsLayout.SizeOfHeaders;
            set => WindowsLayout.SizeOfHeaders = value;
        }
        public uint CheckSum
        {
            readonly get => WindowsLayout.CheckSum;
            set => WindowsLayout.CheckSum = value;
        }
        public ushort Subsystem
        {
            readonly get => WindowsLayout.Subsystem;
            set => WindowsLayout.Subsystem = value;
        }
        public ushort DllCharacteristics
        {
            readonly get => WindowsLayout.DllCharacteristics;
            set => WindowsLayout.DllCharacteristics = value;
        }
        public ulong SizeOfStackReserve { get; set; }
        public ulong SizeOfStackCommit { get; set; }
        public ulong SizeOfHeapReserve { get; set; }
        public ulong SizeOfHeapCommit { get; set; }
        public uint LoaderFlags { get; set; }
        public uint NumberOfRvaAndSizes { get; set; }
        public IMAGE_DATA_DIRECTORY[] DataDirectory { get; set; }
    }
}