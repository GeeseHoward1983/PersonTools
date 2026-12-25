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
        public const byte EI_MAG1 = 0x45;
        public const byte EI_MAG2 = 0x4c;
        public const byte EI_MAG3 = 0x46;
        public byte EI_CLASS => Identification.EI_CLASS;
        public byte EI_DATA => Identification.EI_DATA;
        public byte EI_VERSION => Identification.EI_VERSION;
        public byte EI_OSABI => Identification.EI_OSABI;
        public byte EI_ABIVERSION => Identification.EI_ABIVERSION;
        public byte[] EI_PAD => Identification.EI_PAD;
        public ushort E_type => Identity.Type;
        public ushort E_machine => Identity.Machine;
        public uint E_version => Identity.Version;
        public ulong E_entry => Addresses.Entry;
        public ulong E_phoff => Addresses.ProgramHeaders;
        public ulong E_shoff => Addresses.SectionHeaders;
        public uint E_flags => Sizes.Flags;
        public ushort E_ehsize => Sizes.HeaderSize;
        public ushort E_phentsize => Sizes.ProgramEntrySize;
        public ushort E_phnum => Sizes.ProgramCount;
        public ushort E_shentsize => Sections.EntrySize;
        public ushort E_shnum => Sections.Count;
        public ushort E_shstrndx => Sections.NameIndex;
    }
}
