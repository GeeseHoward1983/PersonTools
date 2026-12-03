using System.Runtime.InteropServices;

namespace PersonalTools.PEAnalyzer.Models
{
    // 节头
    [StructLayout(LayoutKind.Sequential)]
    internal struct IMAGE_SECTION_HEADER
    {
        // The COFF inline name is exactly eight bytes, not a pointer.
        public ulong NameBytes;
        public uint VirtualSize;
        public uint VirtualAddress;
        public uint SizeOfRawData;
        public uint PointerToRawData;
        public uint PointerToRelocations;
        public uint PointerToLinenumbers;
        public ushort NumberOfRelocations;
        public ushort NumberOfLinenumbers;
        public uint Characteristics;
    }
}