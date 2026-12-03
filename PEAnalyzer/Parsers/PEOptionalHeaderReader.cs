using PersonalTools.PEAnalyzer.Models;
using System.IO;

namespace PersonalTools.PEAnalyzer.Parsers
{
    internal static class PEOptionalHeaderReader
    {
        internal static IMAGE_OPTIONAL_HEADER Read(BinaryReader reader, ushort size)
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
            return PEOptionalDirectories.Read(reader, ReadWindowsFields(reader, header, is64Bit), end);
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
            => ReadMemoryFields(reader, WithLayout(header, ReadLayout(reader)), is64Bit);

        private static PEWindowsImageLayout ReadLayout(BinaryReader reader) => PEHeaderParser.ReadStruct<PEWindowsImageLayout>(reader);

        private static IMAGE_OPTIONAL_HEADER WithLayout(IMAGE_OPTIONAL_HEADER header, PEWindowsImageLayout layout)
        {
            header.WindowsLayout = layout;
            return header;
        }

        private static IMAGE_OPTIONAL_HEADER ReadMemoryFields(BinaryReader reader, IMAGE_OPTIONAL_HEADER header, bool is64Bit)
        {
            ReadMemoryLimits(reader, ref header, is64Bit);
            return header;
        }

        private static void ReadMemoryLimits(BinaryReader reader, ref IMAGE_OPTIONAL_HEADER header, bool is64Bit)
            => (header.SizeOfStackReserve, header.SizeOfStackCommit, header.SizeOfHeapReserve, header.SizeOfHeapCommit)
                = (ReadNativeWord(reader, is64Bit), ReadNativeWord(reader, is64Bit), ReadNativeWord(reader, is64Bit), ReadNativeWord(reader, is64Bit));

        private static ulong ReadNativeWord(BinaryReader reader, bool is64Bit)
            => is64Bit ? reader.ReadUInt64() : reader.ReadUInt32();
    }
}
