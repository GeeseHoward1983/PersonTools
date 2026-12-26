using PersonalTools.PEAnalyzer.Models;
using System.IO;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text;

namespace PersonalTools.PEAnalyzer.Parsers
{
    /// <summary>将内容目录中的 RVA 转为有文件数据且可读取的范围。</summary>
    internal sealed class PEImageReader(BinaryReader reader, PEInfo info)
    {
        private const int NamePageBytes = 1024;
        private const int MaxNameBytes = 64 * 1024;
        internal DirectoryReport Report => info.CurrentDirectory;
        internal void Begin(DirectoryReport report, int index)
        {
            SetReport(report);
            Inspect(Directory(index));
        }

        private void SetReport(DirectoryReport report) => info.CurrentDirectory = report;

        private void Inspect(IMAGE_DATA_DIRECTORY directory)
        {
            Report.Declare(directory);
            InspectDeclared(directory);
        }

        private void InspectDeclared(IMAGE_DATA_DIRECTORY directory)
        {
            if (Report.State != DirectoryState.Absent) ValidateRange(Report, directory);
        }

        private void ValidateRange(DirectoryReport report, IMAGE_DATA_DIRECTORY directory)
        {
            if (directory.Size == 0 || MapDirectory(directory).Length < directory.Size) report.Warn("目录范围无效或被截断");
        }

        internal bool Is64Bit => PEParserUtils.Is64Bit(info.OptionalHeader);
        internal ulong ImageBase => info.OptionalHeader.ImageBase;

        internal IMAGE_DATA_DIRECTORY Directory(int index)
            => index < info.OptionalHeader.DataDirectory.Length ? info.OptionalHeader.DataDirectory[index] : default;

        internal PEFileRange MapDirectory(IMAGE_DATA_DIRECTORY directory)
            => Map(directory.VirtualAddress).Limit(directory.Size);

        internal PEFileRange Map(uint rva) => rva == 0 ? default : MapNonZeroRva(rva);

        private PEFileRange MapNonZeroRva(uint rva)
            => rva < info.OptionalHeader.SizeOfHeaders ? MapHeader(rva) : PEParserUtils.FindSectionData(rva, info.SectionHeaders, reader.BaseStream.Length);

        private PEFileRange MapHeader(uint rva)
            => PEParserUtils.LimitToFile(new(rva, info.OptionalHeader.SizeOfHeaders - rva), reader.BaseStream.Length);

        internal T ReadStruct<T>(long offset) where T : unmanaged
            => MemoryMarshal.Read<T>(ReadBytes(offset, Unsafe.SizeOf<T>()));

        // 按节/文件/条目数上限做一次块读取，不依赖其他表读取之后的流位置。
        internal T[] ReadTable<T>(PEFileRange range, int maximum) where T : unmanaged
            => ReadValues<T>(range.Offset, range.Count(Unsafe.SizeOf<T>(), maximum));

        internal IEnumerable<T[]> ReadPages<T>(PEFileRange range, int pageSize) where T : unmanaged
            => Pages<T>(range, pageSize).Select(PageReader<T>(range, pageSize));

        private static IEnumerable<int> Pages<T>(PEFileRange range, int pageSize) where T : unmanaged
            => Enumerable.Range(0, PageCount(range.Count(Unsafe.SizeOf<T>(), int.MaxValue), pageSize));

        private static int PageCount(int count, int size) => (count + size - 1) / size;

        private Func<int, T[]> PageReader<T>(PEFileRange range, int size) where T : unmanaged
            => index => ReadPage<T>(range, size, index);

        private T[] ReadPage<T>(PEFileRange range, int size, int index) where T : unmanaged
            => ReadTable<T>(range.Advance(index * size * Unsafe.SizeOf<T>()), size);

        private T[] ReadValues<T>(long offset, int count) where T : unmanaged
            => count == 0 ? [] : FillTable(offset, new T[count]);

        private T[] FillTable<T>(long offset, T[] values) where T : unmanaged
        {
            ReadBytesInto(offset, MemoryMarshal.AsBytes(values.AsSpan()));
            return values;
        }

        private void ReadBytesInto(long offset, Span<byte> buffer)
            => ReadAt(reader.BaseStream, offset, buffer);

        private static void ReadAt(Stream stream, long offset, Span<byte> buffer)
        {
            Utils.AnalysisBudget.Charge(buffer.Length);
            ReadExact(stream, offset, buffer);
        }

        private static void ReadExact(Stream stream, long offset, Span<byte> buffer)
        {
            stream.Position = offset;
            stream.ReadExactly(buffer);
        }

        internal byte[] ReadBytes(long offset, int count) => count == 0 ? [] : ReadBlock(offset, count);

        private byte[] ReadBlock(long offset, int count)
            => ReadTable<byte>(new(offset, count), count);

        internal string ReadName(uint rva) => ReadName(Map(rva));

        internal string ReadName(PEFileRange range)
            => ReadName(range, true);

        // A truncated symbol remains a named entry. Never use a prefix as a DLL or forwarder target.
        internal string ReadReference(PEFileRange range) => ReadName(range, false);

        private string ReadName(PEFileRange range, bool keepPrefix)
            => range.Length <= 0 ? string.Empty : ReadFirstPage(range.Limit(MaxNameBytes + 1), keepPrefix);

        private byte[] ReadPage(PEFileRange range) => ReadBytes(range.Offset, range.Count(1, NamePageBytes));

        private string ReadFirstPage(PEFileRange range, bool keepPrefix)
            => ReadFirstPage(range, ReadPage(range), keepPrefix);

        private string ReadFirstPage(PEFileRange range, byte[] bytes, bool keepPrefix)
            => bytes.Contains((byte)0) ? DecodeName(bytes) : ReadLongName(range, bytes, keepPrefix);

        private string ReadLongName(PEFileRange range, byte[] first, bool keepPrefix)
            => ReadTail(range.Advance(first.Length), new StringBuilder(Encoding.ASCII.GetString(first)), keepPrefix);

        private string ReadTail(PEFileRange range, StringBuilder name, bool keepPrefix)
            => AppendUntilNull(range, name) ? name.ToString() : TruncatedName(name, keepPrefix);

        private bool AppendUntilNull(PEFileRange range, StringBuilder name)
            => ReadPages<byte>(range, NamePageBytes).Any(PageAppender(name));

        private static Func<byte[], bool> PageAppender(StringBuilder name) => bytes => AppendPage(name, bytes);

        private static bool AppendPage(StringBuilder name, byte[] bytes)
            => AppendPage(name, bytes, Array.IndexOf(bytes, (byte)0));

        private static bool AppendPage(StringBuilder name, byte[] bytes, int end)
            => AppendText(name, PageText(bytes, end), end >= 0);

        private static bool AppendText(StringBuilder name, string part, bool complete)
        {
            name.Append(part);
            return complete;
        }

        private static string PageText(byte[] bytes, int end)
            => Encoding.ASCII.GetString(bytes, 0, end < 0 ? bytes.Length : end);

        private string TruncatedName(StringBuilder name, bool keepPrefix)
            => Report.Skip("名称截断", keepPrefix ? Prefix(name) : string.Empty);

        private static string Prefix(StringBuilder name) => name.ToString(0, Math.Min(name.Length, MaxNameBytes)) + "…";

        private static string DecodeName(byte[] bytes)
            => Array.IndexOf(bytes, (byte)0) is > 0 and var end ? Encoding.ASCII.GetString(bytes, 0, end) : string.Empty;
    }
}
