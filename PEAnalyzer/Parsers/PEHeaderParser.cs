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
            info.NtHeaders = ReadNtHeader(reader, dos.e_lfanew);
            ParseOptionalAndSectionHeaders(reader, info, info.NtHeaders.FileHeader);
        }

        private static IMAGE_NT_HEADERS ReadNtHeader(BinaryReader reader, uint offset)
        {
            reader.BaseStream.Position = offset;
            return ParseNtHeaders(reader);
        }

        private static IMAGE_NT_HEADERS ParseNtHeaders(BinaryReader reader)
            => reader.ReadUInt32() == PEConstants.NtSignature
                ? new() { Signature = PEConstants.NtSignature, FileHeader = ReadStruct<IMAGE_FILE_HEADER>(reader) }
                : throw new InvalidDataException("NT 头签名错误。");

        private static void ParseOptionalAndSectionHeaders(BinaryReader reader, PEInfo info, IMAGE_FILE_HEADER file)
        {
            info.OptionalHeader = ParseOptionalHeader(reader, file.SizeOfOptionalHeader);
            info.SectionHeaders = ParseSectionHeaders(reader, file.NumberOfSections);
        }

        private static IMAGE_OPTIONAL_HEADER ParseOptionalHeader(BinaryReader reader, ushort size)
        {
            long end = ValidateOptionalHeaderRange(reader.BaseStream, size);
            return ReadOptionalHeader(reader, size, end);
        }

        private static long ValidateOptionalHeaderRange(Stream stream, ushort size)
            => size >= sizeof(ushort) && size <= stream.Length - stream.Position
                ? stream.Position + size : throw new InvalidDataException("可选头大小不正确。");

        private static IMAGE_OPTIONAL_HEADER ReadOptionalHeader(BinaryReader reader, ushort size, long end)
        {
            ushort magic = reader.ReadUInt16();
            return ReadOptionalFields(reader, end, ValidateOptionalMagic(magic, size));
        }

        private static bool ValidateOptionalMagic(ushort magic, ushort size) => magic switch
        {
            PEConstants.Pe32Magic when size >= PEConstants.Pe32OptionalHeaderBaseSize => false,
            PEConstants.Pe32PlusMagic when size >= PEConstants.Pe32PlusOptionalHeaderBaseSize => true,
            _ => throw new InvalidDataException($"可选头魔数无效或长度不足：0x{magic:X4}。"),
        };

        private static IMAGE_OPTIONAL_HEADER ReadOptionalFields(BinaryReader reader, long end, bool is64Bit)
        {
            IMAGE_OPTIONAL_HEADER header = ReadStandardFields(reader, is64Bit);
            ReadWindowsFields(reader, ref header, is64Bit);
            return FinishOptionalHeader(reader, header, end);
        }

        private static IMAGE_OPTIONAL_HEADER ReadStandardFields(BinaryReader reader, bool is64Bit) => new()
        {
            Magic = is64Bit ? PEConstants.Pe32PlusMagic : PEConstants.Pe32Magic,
            MajorLinkerVersion = reader.ReadByte(), MinorLinkerVersion = reader.ReadByte(),
            SizeOfCode = reader.ReadUInt32(), SizeOfInitializedData = reader.ReadUInt32(), SizeOfUninitializedData = reader.ReadUInt32(),
            AddressOfEntryPoint = reader.ReadUInt32(), BaseOfCode = reader.ReadUInt32(),
            BaseOfData = is64Bit ? 0 : reader.ReadUInt32(), ImageBase = ReadNativeWord(reader, is64Bit),
        };

        private static void ReadWindowsFields(BinaryReader reader, ref IMAGE_OPTIONAL_HEADER header, bool is64Bit)
        {
            ReadAlignmentAndVersions(reader, ref header);
            ReadImageLayout(reader, ref header);
            ReadMemoryLimits(reader, ref header, is64Bit);
        }

        private static void ReadAlignmentAndVersions(BinaryReader reader, ref IMAGE_OPTIONAL_HEADER header)
            => (header.SectionAlignment, header.FileAlignment, header.MajorOperatingSystemVersion, header.MinorOperatingSystemVersion,
                header.MajorImageVersion, header.MinorImageVersion, header.MajorSubsystemVersion, header.MinorSubsystemVersion)
                = (reader.ReadUInt32(), reader.ReadUInt32(), reader.ReadUInt16(), reader.ReadUInt16(),
                   reader.ReadUInt16(), reader.ReadUInt16(), reader.ReadUInt16(), reader.ReadUInt16());

        private static void ReadImageLayout(BinaryReader reader, ref IMAGE_OPTIONAL_HEADER header)
            => (header.Win32VersionValue, header.SizeOfImage, header.SizeOfHeaders, header.CheckSum, header.Subsystem, header.DllCharacteristics)
                = (reader.ReadUInt32(), reader.ReadUInt32(), reader.ReadUInt32(), reader.ReadUInt32(), reader.ReadUInt16(), reader.ReadUInt16());

        private static void ReadMemoryLimits(BinaryReader reader, ref IMAGE_OPTIONAL_HEADER header, bool is64Bit)
            => (header.SizeOfStackReserve, header.SizeOfStackCommit, header.SizeOfHeapReserve, header.SizeOfHeapCommit)
                = (ReadNativeWord(reader, is64Bit), ReadNativeWord(reader, is64Bit), ReadNativeWord(reader, is64Bit), ReadNativeWord(reader, is64Bit));

        private static ulong ReadNativeWord(BinaryReader reader, bool is64Bit)
            => is64Bit ? reader.ReadUInt64() : reader.ReadUInt32();

        private static IMAGE_OPTIONAL_HEADER FinishOptionalHeader(BinaryReader reader, IMAGE_OPTIONAL_HEADER header, long end)
        {
            ReadDirectoryFields(reader, ref header, end);
            reader.BaseStream.Position = end; // 节表从声明的可选头末尾开始，不能把填充当成节头。
            return header;
        }

        private static void ReadDirectoryFields(BinaryReader reader, ref IMAGE_OPTIONAL_HEADER header, long end)
            => (header.LoaderFlags, header.NumberOfRvaAndSizes, header.DataDirectory) = ReadDirectoryTable(reader, end);

        private static (uint LoaderFlags, uint Count, IMAGE_DATA_DIRECTORY[] Entries) ReadDirectoryTable(BinaryReader reader, long end)
            => ReadDirectoryEntries(reader, end, reader.ReadUInt32(), reader.ReadUInt32());

        private static (uint, uint, IMAGE_DATA_DIRECTORY[]) ReadDirectoryEntries(BinaryReader reader, long end, uint flags, uint count)
            => (flags, count, ReadDirectories(reader, DirectoryCount(end - reader.BaseStream.Position, count)));

        private static int DirectoryCount(long available, uint declared)
            => (int)Math.Min(Math.Min(declared, PEConstants.MaxDataDirectories), available / PEConstants.DataDirectoryEntrySize);

        private static IMAGE_DATA_DIRECTORY[] ReadDirectories(BinaryReader reader, int count)
            => Enumerable.Range(0, count).Select(_ => ReadStruct<IMAGE_DATA_DIRECTORY>(reader)).ToArray();

        private static List<IMAGE_SECTION_HEADER> ParseSectionHeaders(BinaryReader reader, ushort count)
            => Enumerable.Range(0, count).Select(_ => ReadLayout<IMAGE_SECTION_HEADER>(reader)).ToList();

        // 固定布局只用于 Windows 支持的小端平台。含 ByValArray 的 DOS/节头须使用 Marshal 展开内联数组。
        private static T ReadLayout<T>(BinaryReader reader) where T : struct
            => ReadPinnedLayout<T>(reader.BaseStream, GC.AllocateUninitializedArray<byte>(Marshal.SizeOf<T>(), pinned: true));

        private static T ReadPinnedLayout<T>(Stream stream, byte[] buffer) where T : struct
        {
            stream.ReadExactly(buffer);
            T value = Marshal.PtrToStructure<T>(Marshal.UnsafeAddrOfPinnedArrayElement(buffer, 0));
            GC.KeepAlive(buffer);
            return value;
        }

        private static T ReadStruct<T>(BinaryReader reader) where T : unmanaged
            => MemoryMarshal.Read<T>(reader.ReadBytes(Unsafe.SizeOf<T>()));
    }
}
