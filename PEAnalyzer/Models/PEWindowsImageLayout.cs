namespace PersonalTools.PEAnalyzer.Models
{
    // The 40 bytes after ImageBase have an identical sequential layout in PE32 and PE32+.
    internal struct PEWindowsImageLayout
    {
        internal uint SectionAlignment;
        internal uint FileAlignment;
        internal ushort MajorOperatingSystemVersion;
        internal ushort MinorOperatingSystemVersion;
        internal ushort MajorImageVersion;
        internal ushort MinorImageVersion;
        internal ushort MajorSubsystemVersion;
        internal ushort MinorSubsystemVersion;
        internal uint Win32VersionValue;
        internal uint SizeOfImage;
        internal uint SizeOfHeaders;
        internal uint CheckSum;
        internal ushort Subsystem;
        internal ushort DllCharacteristics;
    }
}
