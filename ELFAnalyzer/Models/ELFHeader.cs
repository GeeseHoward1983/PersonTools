namespace PersonalTools.ELFAnalyzer.Models
{
    internal readonly record struct ELFIdentification(byte EI_CLASS, byte EI_DATA, byte EI_VERSION,
        byte EI_OSABI, byte EI_ABIVERSION, byte[] EI_PAD);

    internal readonly record struct ELFObjectIdentity(ushort Type, ushort Machine, uint Version);
    internal readonly record struct ELFObjectAddresses(ulong Entry, ulong ProgramHeaders, ulong SectionHeaders);
    internal readonly record struct ELFHeaderSizes(uint Flags, ushort HeaderSize, ushort ProgramEntrySize, ushort ProgramCount);
    internal readonly record struct ELFSectionTableHeader(ushort EntrySize, ushort Count, ushort NameIndex);

    internal readonly record struct ELFHeader(ELFIdentification Identification, ELFObjectIdentity Identity,
        ELFObjectAddresses Addresses, ELFHeaderSizes Sizes, ELFSectionTableHeader Sections)
    {
        public const byte EI_MAG0 = 0x7f;
        public const byte EI_MAG1 = (byte)'E';
        public const byte EI_MAG2 = (byte)'L';
        public const byte EI_MAG3 = (byte)'F';
        public byte EI_CLASS => Identification.EI_CLASS;
        public byte EI_DATA => Identification.EI_DATA;
        public byte EI_VERSION => Identification.EI_VERSION;
        public byte EI_OSABI => Identification.EI_OSABI;
        public byte EI_ABIVERSION => Identification.EI_ABIVERSION;
        public byte[] EI_PAD => Identification.EI_PAD;
        public ushort e_type => Identity.Type;
        public ushort e_machine => Identity.Machine;
        public uint e_version => Identity.Version;
        public ulong e_entry => Addresses.Entry;
        public ulong e_phoff => Addresses.ProgramHeaders;
        public ulong e_shoff => Addresses.SectionHeaders;
        public uint e_flags => Sizes.Flags;
        public ushort e_ehsize => Sizes.HeaderSize;
        public ushort e_phentsize => Sizes.ProgramEntrySize;
        public ushort e_phnum => Sizes.ProgramCount;
        public ushort e_shentsize => Sections.EntrySize;
        public ushort e_shnum => Sections.Count;
        public ushort e_shstrndx => Sections.NameIndex;
    }
}
