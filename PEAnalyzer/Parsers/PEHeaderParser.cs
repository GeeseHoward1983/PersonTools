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
            => info.OptionalHeader = ParseOptionalHeader(reader, file.SizeOfOptionalHeader);

        private static void ReadSectionTable(BinaryReader reader, PEInfo info, IMAGE_FILE_HEADER file)
            => info.SectionHeaders = ParseSectionHeaders(reader, file.NumberOfSections);

        private static IMAGE_OPTIONAL_HEADER ParseOptionalHeader(BinaryReader reader, ushort size)
            => ReadOptionalHeader(reader, size, ValidateOptionalHeaderRange(reader.BaseStream, size));

        private static long ValidateOptionalHeaderRange(Stream stream, ushort size)
            => size >= sizeof(ushort) && size <= stream.Length - stream.Position
                ? stream.Position + size : throw new InvalidDataException("可选头大小不正确。");

        private static IMAGE_OPTIONAL_HEADER ReadOptionalHeader(BinaryReader reader, ushort size, long end)
            => ReadOptionalFields(reader, end, ReadOptionalBitness(reader, size));

        private static bool ReadOptionalBitness(BinaryReader reader, ushort size) => ValidateOptionalMagic(reader.ReadUInt16(), size);

        private static bool ValidateOptionalMagic(ushort magic, ushort size) => magic switch
        {
            PEConstants.Pe32Magic when size >= PEConstants.Pe32OptionalHeaderBaseSize => false,
            PEConstants.Pe32PlusMagic when size >= PEConstants.Pe32PlusOptionalHeaderBaseSize => true,
            _ => throw new InvalidDataException($"可选头魔数无效或长度不足：0x{magic:X4}。"),
        };

        private static IMAGE_OPTIONAL_HEADER ReadOptionalFields(BinaryReader reader, long end, bool is64Bit)
        {
            return ReadOptionalFields(reader, end, is64Bit, ReadStandardFields(reader, is64Bit));
        }

        private static IMAGE_OPTIONAL_HEADER ReadOptionalFields(BinaryReader reader, long end, bool is64Bit, IMAGE_OPTIONAL_HEADER header)
        {
            return FinishOptionalHeader(reader, ReadWindowsFields(reader, header, is64Bit), end);
        }

        private static IMAGE_OPTIONAL_HEADER ReadStandardFields(BinaryReader reader, bool is64Bit)
            => ReadImageBases(reader, is64Bit, ReadStandardFields(reader, OptionalMagic(is64Bit)));

        private static ushort OptionalMagic(bool is64Bit) => is64Bit ? PEConstants.Pe32PlusMagic : PEConstants.Pe32Magic;

        private static IMAGE_OPTIONAL_HEADER ReadStandardFields(BinaryReader reader, ushort magic) => WithCodeFields(reader, new()
        {
            Magic = magic, MajorLinkerVersion = reader.ReadByte(), MinorLinkerVersion = reader.ReadByte(),
        });

        private static IMAGE_OPTIONAL_HEADER WithCodeFields(BinaryReader reader, IMAGE_OPTIONAL_HEADER header)
        {
            FillCodeFields(reader, ref header);
            return header;
        }

        private static void FillCodeFields(BinaryReader reader, ref IMAGE_OPTIONAL_HEADER header)
            => (header.SizeOfCode, header.SizeOfInitializedData, header.SizeOfUninitializedData, header.AddressOfEntryPoint, header.BaseOfCode)
                = (reader.ReadUInt32(), reader.ReadUInt32(), reader.ReadUInt32(), reader.ReadUInt32(), reader.ReadUInt32());

        private static IMAGE_OPTIONAL_HEADER ReadImageBases(BinaryReader reader, bool is64Bit, IMAGE_OPTIONAL_HEADER header)
        {
            return WithImageBase(ReadDataBase(reader, is64Bit, header), ReadNativeWord(reader, is64Bit));
        }

        private static IMAGE_OPTIONAL_HEADER ReadDataBase(BinaryReader reader, bool is64Bit, IMAGE_OPTIONAL_HEADER header)
            => is64Bit ? header : WithDataBase(header, reader.ReadUInt32());

        private static IMAGE_OPTIONAL_HEADER WithDataBase(IMAGE_OPTIONAL_HEADER header, uint address)
        {
            header.BaseOfData = address;
            return header;
        }

        private static IMAGE_OPTIONAL_HEADER WithImageBase(IMAGE_OPTIONAL_HEADER header, ulong address)
        {
            header.ImageBase = address;
            return header;
        }

        private static IMAGE_OPTIONAL_HEADER ReadWindowsFields(BinaryReader reader, IMAGE_OPTIONAL_HEADER header, bool is64Bit)
        {
            ReadWindowsFields(reader, ref header, is64Bit);
            return header;
        }

        private static void ReadWindowsFields(BinaryReader reader, ref IMAGE_OPTIONAL_HEADER header, bool is64Bit)
        {
            ReadLayoutFields(reader, ref header);
            ReadMemoryLimits(reader, ref header, is64Bit);
        }

        private static void ReadLayoutFields(BinaryReader reader, ref IMAGE_OPTIONAL_HEADER header)
        {
            ReadAlignment(reader, ref header);
            ReadVersionAndImageFields(reader, ref header);
        }

        private static void ReadVersionAndImageFields(BinaryReader reader, ref IMAGE_OPTIONAL_HEADER header)
        {
            ReadVersions(reader, ref header);
            ReadImageLayout(reader, ref header);
        }

        private static void ReadAlignment(BinaryReader reader, ref IMAGE_OPTIONAL_HEADER header)
            => (header.SectionAlignment, header.FileAlignment) = (reader.ReadUInt32(), reader.ReadUInt32());

        private static void ReadVersions(BinaryReader reader, ref IMAGE_OPTIONAL_HEADER header)
            => (header.MajorOperatingSystemVersion, header.MinorOperatingSystemVersion, header.MajorImageVersion,
                header.MinorImageVersion, header.MajorSubsystemVersion, header.MinorSubsystemVersion)
                = (reader.ReadUInt16(), reader.ReadUInt16(), reader.ReadUInt16(), reader.ReadUInt16(), reader.ReadUInt16(), reader.ReadUInt16());

        private static void ReadImageLayout(BinaryReader reader, ref IMAGE_OPTIONAL_HEADER header)
            => (header.Win32VersionValue, header.SizeOfImage, header.SizeOfHeaders, header.CheckSum, header.Subsystem, header.DllCharacteristics)
                = (reader.ReadUInt32(), reader.ReadUInt32(), reader.ReadUInt32(), reader.ReadUInt32(), reader.ReadUInt16(), reader.ReadUInt16());

        private static void ReadMemoryLimits(BinaryReader reader, ref IMAGE_OPTIONAL_HEADER header, bool is64Bit)
            => (header.SizeOfStackReserve, header.SizeOfStackCommit, header.SizeOfHeapReserve, header.SizeOfHeapCommit)
                = (ReadNativeWord(reader, is64Bit), ReadNativeWord(reader, is64Bit), ReadNativeWord(reader, is64Bit), ReadNativeWord(reader, is64Bit));

        private static ulong ReadNativeWord(BinaryReader reader, bool is64Bit)
            => is64Bit ? reader.ReadUInt64() : reader.ReadUInt32();

        private static IMAGE_OPTIONAL_HEADER FinishOptionalHeader(BinaryReader reader, IMAGE_OPTIONAL_HEADER header, long end)
            => FinishAtSectionTable(reader, ReadDirectoryFields(reader, header, end), end);

        private static IMAGE_OPTIONAL_HEADER FinishAtSectionTable(BinaryReader reader, IMAGE_OPTIONAL_HEADER header, long end)
        {
            MoveReader(reader, end); // The section table follows the declared optional header, including padding.
            return header;
        }

        private static IMAGE_OPTIONAL_HEADER ReadDirectoryFields(BinaryReader reader, IMAGE_OPTIONAL_HEADER header, long end)
        {
            ReadDirectoryFields(reader, ref header, end);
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
            => ReadRows(count, DirectoryReader(reader)).ToArray();

        private static Func<IMAGE_DATA_DIRECTORY> DirectoryReader(BinaryReader reader) => () => ReadStruct<IMAGE_DATA_DIRECTORY>(reader);

        private static List<IMAGE_SECTION_HEADER> ParseSectionHeaders(BinaryReader reader, ushort count)
            => ReadRows(count, SectionReader(reader)).ToList();

        private static Func<IMAGE_SECTION_HEADER> SectionReader(BinaryReader reader) => () => ReadLayout<IMAGE_SECTION_HEADER>(reader);

        private static IEnumerable<T> ReadRows<T>(int count, Func<T> read)
            => Enumerable.Repeat(read, count).Select(InvokeReader);

        private static T InvokeReader<T>(Func<T> read) => read();

        // 固定布局只用于 Windows 支持的小端平台。含 ByValArray 的 DOS/节头须使用 Marshal 展开内联数组。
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

        private static T ReadStruct<T>(BinaryReader reader) where T : unmanaged
            => MemoryMarshal.Read<T>(reader.ReadBytes(Unsafe.SizeOf<T>()));
    }
}
