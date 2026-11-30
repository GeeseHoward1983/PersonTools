using PersonalTools.PEAnalyzer.Models;
using System.IO;
using System.Text;

namespace PersonalTools.PEAnalyzer.Parsers
{
    internal static class PEParserUtils
    {
        internal static bool Is64Bit(IMAGE_OPTIONAL_HEADER header) => header.Magic == PEConstants.Pe32PlusMagic;
        internal static bool Is32Bit(IMAGE_OPTIONAL_HEADER header) => header.Magic == PEConstants.Pe32Magic;
        internal static long AlignTo4(long position) => (position + 3) & ~3L;

        // 资源解析器使用的节内映射；其他内容目录还有 SizeOfHeaders，可通过 PEImageReader 映射头部。
        internal static long RvaToOffset(uint rva, List<IMAGE_SECTION_HEADER> sections)
            => RvaToOffset(rva, sections, 1);

        internal static long RvaToOffset(uint rva, List<IMAGE_SECTION_HEADER> sections, uint requiredLength)
            => RvaToOffset(rva, sections, requiredLength, -1);

        internal static long RvaToOffset(uint rva, List<IMAGE_SECTION_HEADER> sections, uint requiredLength, long fileLength)
            => FindSectionData(rva, sections, fileLength).GetOffset(requiredLength);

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

        /// <summary>读取最多指定字节数的 UTF-16LE 资源字符串。</summary>
        internal static string ReadUnicodeStringWithMaxBytes(BinaryReader reader, int maxBytes)
            => ReadUnicode(reader, UnicodeByteCount(reader.BaseStream, maxBytes));

        private static int UnicodeByteCount(Stream stream, int maxBytes)
            => (int)Math.Clamp(Math.Min(maxBytes, stream.Length - stream.Position), 0, 2000) & ~1;

        private static string ReadUnicode(BinaryReader reader, int count)
            => FinishUnicode(reader.BaseStream, Encoding.Unicode.GetString(reader.ReadBytes(count)));

        private static string FinishUnicode(Stream stream, string text)
            => text.IndexOf('\0', StringComparison.Ordinal) is >= 0 and var end ? KeepThroughTerminator(stream, text, end) : text;

        private static string KeepThroughTerminator(Stream stream, string text, int end)
        {
            stream.Position -= (text.Length - end - 1) * sizeof(char);
            return text[..end];
        }
    }

    internal readonly record struct PEFileRange(long Offset, long Length)
    {
        internal long GetOffset(uint requiredLength) => Length >= Math.Max(1, requiredLength) ? Offset : -1;
        internal PEFileRange Advance(int bytes) => new(Offset + bytes, Length - bytes);
        internal PEFileRange Limit(long length) => new(Offset, Math.Min(Length, length));
        internal int Count(int width, int maximum) => (int)Math.Clamp(Length / width, 0, maximum);
    }
}
