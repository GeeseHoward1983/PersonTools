using PersonalTools.PEAnalyzer.Models;
using System.IO;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace PersonalTools.PEAnalyzer.Parsers
{
    internal static class PEHeaderParser
    {
        private const int DosHeaderSize = 64;
        private const int NtHeaderSize = 24;

        internal static PEInfo ParseHeaders(BinaryReader reader, string filePath)
            => ParseHeaders(reader, new PEInfo { FilePath = filePath });

        private static PEInfo ParseHeaders(BinaryReader reader, PEInfo info)
        {
            ParseNtImage(reader, info, ReadDosHeader(reader));
            return info;
        }

        private static IMAGE_DOS_HEADER ReadDosHeader(BinaryReader reader)
            => ValidateDosHeader(ReadLayout<IMAGE_DOS_HEADER>(reader), reader.BaseStream.Length);

        private static IMAGE_DOS_HEADER ValidateDosHeader(IMAGE_DOS_HEADER dos, long length) => dos switch
        {
            { e_magic: not PEConstants.DosSignature } => throw new InvalidDataException("DOS 头签名错误。"),
            { e_lfanew: < DosHeaderSize } => throw new InvalidDataException("e_lfanew 指向 DOS 头内部。"),
            _ when dos.e_lfanew > length - NtHeaderSize => throw new InvalidDataException("NT 头不完整。"),
            _ => dos,
        };

        private static void ParseNtImage(BinaryReader reader, PEInfo info, IMAGE_DOS_HEADER dos)
        {
            info.DosHeader = dos;
            ParseNtImage(reader, info);
        }

        private static void ParseNtImage(BinaryReader reader, PEInfo info)
            => SetImageHeaders(reader, info, ReadImageNtHeader(reader, info.DosHeader));

        private static IMAGE_NT_HEADERS ReadImageNtHeader(BinaryReader reader, IMAGE_DOS_HEADER dos) => ReadNtHeader(reader, dos.e_lfanew);

        private static IMAGE_NT_HEADERS ReadNtHeader(BinaryReader reader, uint offset)
            => ParseNtHeaders(Seek(reader, offset));

        private static BinaryReader Seek(BinaryReader reader, long offset)
        {
            MoveReader(reader, offset);
            return reader;
        }

        private static void MoveReader(BinaryReader reader, long offset) => reader.BaseStream.Position = offset;

        private static void SetImageHeaders(BinaryReader reader, PEInfo info, IMAGE_NT_HEADERS header)
        {
            info.NtHeaders = header;
            ParseImageTables(reader, info);
        }

        private static IMAGE_NT_HEADERS ParseNtHeaders(BinaryReader reader)
            => reader.ReadUInt32() == PEConstants.NtSignature
                ? new() { Signature = PEConstants.NtSignature, FileHeader = ReadStruct<IMAGE_FILE_HEADER>(reader) }
                : throw new InvalidDataException("NT 头签名错误。");

        private static void ParseImageTables(BinaryReader reader, PEInfo info)
            => ParseOptionalAndSectionHeaders(reader, info, info.NtHeaders.FileHeader);

        private static void ParseOptionalAndSectionHeaders(BinaryReader reader, PEInfo info, IMAGE_FILE_HEADER file)
        {
            ReadOptionalTable(reader, info, file);
            ReadSectionTable(reader, info, file);
        }

        private static void ReadOptionalTable(BinaryReader reader, PEInfo info, IMAGE_FILE_HEADER file)
            => info.OptionalHeader = PEOptionalHeaderReader.Read(reader, file.SizeOfOptionalHeader);

        private static void ReadSectionTable(BinaryReader reader, PEInfo info, IMAGE_FILE_HEADER file)
            => info.SectionHeaders = ParseSectionHeaders(reader, file.NumberOfSections);

        private static List<IMAGE_SECTION_HEADER> ParseSectionHeaders(BinaryReader reader, ushort count)
            => ReadRows(ValidateSectionCount(reader.BaseStream, count), SectionReader(reader)).ToList();

        private static int ValidateSectionCount(Stream stream, int count)
            => count <= AvailableSections(stream) ? count : throw new EndOfStreamException("节表不完整。");

        private static long AvailableSections(Stream stream)
            => (stream.Length - stream.Position) / Unsafe.SizeOf<IMAGE_SECTION_HEADER>();

        private static Func<IMAGE_SECTION_HEADER> SectionReader(BinaryReader reader) => () => ReadStruct<IMAGE_SECTION_HEADER>(reader);

        private static IEnumerable<T> ReadRows<T>(int count, Func<T> read)
            => Enumerable.Repeat(read, count).Select(InvokeReader);

        private static T InvokeReader<T>(Func<T> read) => read();

        // 固定布局只用于 Windows 支持的小端平台。仅 DOS 头含 ByValArray，须使用 Marshal 展开内联数组。
        private static T ReadLayout<T>(BinaryReader reader) where T : struct
            => ReadPinnedLayout<T>(reader.BaseStream, GC.AllocateUninitializedArray<byte>(Marshal.SizeOf<T>(), pinned: true));

        private static T ReadPinnedLayout<T>(Stream stream, byte[] buffer) where T : struct
        {
            stream.ReadExactly(buffer);
            return DecodePinnedLayout<T>(buffer);
        }

        private static T DecodePinnedLayout<T>(byte[] buffer) where T : struct
        {
            return KeepAlive(buffer, Unmarshal<T>(buffer));
        }

        private static T KeepAlive<T>(byte[] buffer, T value)
        {
            GC.KeepAlive(buffer);
            return value;
        }

        private static T Unmarshal<T>(byte[] buffer) where T : struct
            => Marshal.PtrToStructure<T>(Marshal.UnsafeAddrOfPinnedArrayElement(buffer, 0));

        internal static T ReadStruct<T>(BinaryReader reader) where T : unmanaged
            => MemoryMarshal.Read<T>(reader.ReadBytes(Unsafe.SizeOf<T>()));
    }
}
