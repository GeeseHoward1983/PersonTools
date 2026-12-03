using PersonalTools.ELFAnalyzer.Models;
using PersonalTools.Enums;
using System.IO;

namespace PersonalTools.ELFAnalyzer.Core
{
    internal static class ELFHeaderInfo
    {
        private static ReadOnlySpan<byte> Magic => "\u007fELF"u8;
        private const int IdentificationSize = 16;

        public static ELFHeader ReadELFHeader(byte[] data) => ReadLayout(data, ReadIdentification(data));

        private static ELFIdentification ReadIdentification(byte[] data)
        {
            ValidateMagic(data);
            return ReadIdentificationFields(data.AsSpan(4));
        }

        private static void ValidateMagic(byte[] data)
        {
            if (!HasMagic(data)) throw new InvalidDataException("File is not a valid ELF file");
        }

        private static bool HasMagic(byte[] data) => data.Length >= IdentificationSize && data.AsSpan().StartsWith(Magic);

        private static ELFIdentification ReadIdentificationFields(ReadOnlySpan<byte> bytes) =>
            ReadIdentificationFields(new ELFRecordReader(bytes, false, false));

        private static ELFIdentification ReadIdentificationFields(ELFRecordReader reader) =>
            new(reader.Byte(), reader.Byte(), reader.Byte(), reader.Byte(), reader.Byte(), reader.Take(7).ToArray());

        private static ELFHeader ReadLayout(byte[] data, ELFIdentification id)
            => ReadFields(id, CheckedReader(data, id));

        private static ELFRecordReader CheckedReader(byte[] data, ELFIdentification id)
        {
            ValidateLayout(data, id);
            return Reader(data, id);
        }

        private static ELFRecordReader Reader(byte[] data, ELFIdentification id) =>
            new(data.AsSpan(IdentificationSize), IsLittleEndian(id), Is64Bit(id));

        private static void ValidateLayout(byte[] data, ELFIdentification id)
        {
            ValidateEncoding(id);
            ValidateLength(data.Length, HeaderSize(id));
        }

        private static int HeaderSize(ELFIdentification id) => Is64Bit(id) ? 64 : 52;

        private static void ValidateEncoding(ELFIdentification id)
        {
            if (!IsSupportedEncoding(id)) throw new InvalidDataException("Unsupported ELF class, byte order, or identification version");
        }

        private static bool IsSupportedEncoding(ELFIdentification id) => HasClass(id) && HasByteOrder(id) && id.EI_VERSION == 1;
        private static bool HasClass(ELFIdentification id) => id.EI_CLASS is (byte)ELFClass.BIT32 or (byte)ELFClass.BIT64;
        private static bool HasByteOrder(ELFIdentification id) => id.EI_DATA is (byte)ELFData.LSB or (byte)ELFData.MSB;

        private static void ValidateLength(int length, int minimum)
        {
            if (length < minimum) throw new InvalidDataException("Incomplete ELF header");
        }

        private static ELFHeader ReadFields(ELFIdentification id, ELFRecordReader reader) =>
            new(id, ReadIdentity(ref reader), ReadAddresses(ref reader), ReadSizes(ref reader), ReadSectionTable(ref reader));

        private static ELFObjectIdentity ReadIdentity(ref ELFRecordReader reader) => new(reader.Half(), reader.Half(), reader.UInt32());
        private static ELFObjectAddresses ReadAddresses(ref ELFRecordReader reader) => new(reader.Word(), reader.Word(), reader.Word());
        private static ELFHeaderSizes ReadSizes(ref ELFRecordReader reader) => new(reader.UInt32(), reader.Half(), reader.Half(), reader.Half());
        private static ELFSectionTableHeader ReadSectionTable(ref ELFRecordReader reader) => new(reader.Half(), reader.Half(), reader.Half());

        private static bool IsLittleEndian(ELFIdentification id) => id.EI_DATA == (byte)ELFData.LSB;
        private static bool Is64Bit(ELFIdentification id) => id.EI_CLASS == (byte)ELFClass.BIT64;
        public static bool IsLittleEndian(this ELFHeader header) => IsLittleEndian(header.Identification);
        internal static bool Is64Bit(this ELFHeader header) => Is64Bit(header.Identification);
    }
}
