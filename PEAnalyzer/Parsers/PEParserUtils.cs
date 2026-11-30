using PersonalTools.PEAnalyzer.Models;

namespace PersonalTools.PEAnalyzer.Parsers
{
    internal static class PEParserUtils
    {
        internal static bool Is64Bit(IMAGE_OPTIONAL_HEADER header) => header.Magic == PEConstants.Pe32PlusMagic;
        internal static bool Is32Bit(IMAGE_OPTIONAL_HEADER header) => header.Magic == PEConstants.Pe32Magic;
        internal static PEFileRange FindSectionData(uint rva, List<IMAGE_SECTION_HEADER> sections, long fileLength)
            => MapSection(FindSection(sections, rva), rva, fileLength);

        private static IMAGE_SECTION_HEADER FindSection(List<IMAGE_SECTION_HEADER> sections, uint rva)
            => sections.Find(section => ContainsRva(section, rva));

        private static bool ContainsRva(IMAGE_SECTION_HEADER section, uint rva)
            => rva != 0 && section.PointerToRawData != 0 && (long)rva - section.VirtualAddress is var delta && delta >= 0 && delta < VirtualLength(section);

        private static uint VirtualLength(IMAGE_SECTION_HEADER section)
            => section.VirtualSize == 0 ? section.SizeOfRawData : section.VirtualSize;

        private static PEFileRange MapSection(IMAGE_SECTION_HEADER section, uint rva, long fileLength)
            => LimitToFile(SectionData(section, (long)rva - section.VirtualAddress), fileLength);

        private static PEFileRange SectionData(IMAGE_SECTION_HEADER section, long delta)
            => new(section.PointerToRawData + delta, Math.Min(section.SizeOfRawData, VirtualLength(section)) - delta);

        internal static PEFileRange LimitToFile(PEFileRange range, long fileLength)
            => fileLength < 0 ? range : range.Limit(fileLength - range.Offset);

    }

    internal readonly record struct PEFileRange(long Offset, long Length)
    {
        internal long GetOffset(uint requiredLength) => Length >= Math.Max(1, requiredLength) ? Offset : -1;
        internal PEFileRange Advance(int bytes) => new(Offset + bytes, Length - bytes);
        internal PEFileRange Limit(long length) => new(Offset, Math.Min(Length, length));
        internal int Count(int width, int maximum) => (int)Math.Clamp(Length / width, 0, maximum);
    }
}
