namespace PersonalTools.ELFAnalyzer.Core
{
    internal static class ELFSectionLabels
    {
        // Ordered as displayed in the section flags column.
        internal const string Flags = """
            SHF_WRITE	W
            SHF_ALLOC	A
            SHF_EXECINSTR	X
            SHF_MERGE	M
            SHF_STRINGS	S
            SHF_INFO_LINK	I
            SHF_LINK_ORDER	L
            SHF_OS_NONCONFORMING	O
            SHF_GROUP	G
            SHF_TLS	T
            SHF_COMPRESSED	C
            SHF_ARM_PURECODE	y
            """;
    }
}
