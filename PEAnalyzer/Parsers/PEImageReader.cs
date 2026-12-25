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
        private const int MaxNameBytes = 1024;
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
            => DecodeName(ReadBytes(range.Offset, range.Count(1, MaxNameBytes)));

        private static string DecodeName(byte[] bytes)
            => Array.IndexOf(bytes, (byte)0) is > 0 and var end ? Encoding.ASCII.GetString(bytes, 0, end) : string.Empty;
    }
}
