using PersonalTools.ELFAnalyzer.Models;
using PersonalTools.Enums;
using System.Buffers.Binary;
using System.Collections.Concurrent;
using System.Text;

namespace PersonalTools.ELFAnalyzer.Core
{
    internal static class ELFParserUtils
    {
        public static string FormatAddress(ulong address) => $"0x{address:X}";

        // Subtract before comparing to avoid unsigned overflow.
        public static bool IsRangeWithin(ulong offset, ulong size, ulong length) => offset <= length && size <= length - offset;

        public static string ExtractStringFromBytes(byte[]? data, int startOffset) =>
            ReadCString(GetWindow(data, startOffset, int.MaxValue));

        public static string ExtractStringFromBytes(byte[]? data, int startOffset, int maxLength) =>
            Encoding.UTF8.GetString(GetWindow(data, startOffset, maxLength).TrimEnd((byte)0));

        internal static string ReadCString(ReadOnlySpan<byte> bytes) => DecodeCString(bytes[..CStringLength(bytes)]);

        private static void ChargeString(int length) => Utils.AnalysisBudget.Charge(2L * length);

        private static string Utf8(ReadOnlySpan<byte> bytes) => Encoding.UTF8.GetString(bytes);
        private static string DecodeCString(ReadOnlySpan<byte> bytes)
        {
            ChargeString(bytes.Length);
            return Utf8(bytes);
        }

        public static int MeasureCStringByteLength(byte[]? data, int startOffset, int endOffset) =>
            CStringLength(GetWindow(data, startOffset, BytesBefore(startOffset, endOffset)));

        private static int BytesBefore(int start, int end) => start >= 0 && end > start ? end - start : 0;

        private static int CStringLength(ReadOnlySpan<byte> bytes) => FirstOrLength(bytes.IndexOf((byte)0), bytes.Length);

        private static int FirstOrLength(int index, int length) => index < 0 ? length : index;

        internal static ReadOnlySpan<byte> GetWindow(byte[]? data, int start, int length) =>
            IsReadable(data, start, length) ? Window(data!, start, length) : [];

        private static bool IsReadable(byte[]? data, int start, int length) =>
            data != null && start >= 0 && start < data.Length && length > 0;

        private static ReadOnlySpan<byte> Window(byte[] data, int start, int length) =>
            data.AsSpan(start, Math.Min(length, data.Length - start));

        internal static ReadOnlySpan<byte> FileRange(byte[] data, ulong offset, ulong size) =>
            IsRangeWithin(offset, size, (ulong)data.Length) ? data.AsSpan((int)offset, (int)size) : [];

        private static ReadOnlySpan<byte> Tail(byte[] data, int offset) => GetWindow(data, offset, int.MaxValue);

        public static ushort ReadUInt16(byte[] data, int offset, bool little) => ReadUInt16(Tail(data, offset), little);
        public static uint ReadUInt32(byte[] data, int offset, bool little) => ReadUInt32(Tail(data, offset), little);
        public static ulong ReadUInt64(byte[] data, int offset, bool little) => ReadUInt64(Tail(data, offset), little);
        public static int ReadInt32(byte[] data, int offset, bool little) => unchecked((int)ReadUInt32(data, offset, little));
        public static long ReadInt64(byte[] data, int offset, bool little) => unchecked((long)ReadUInt64(data, offset, little));

        internal static ushort ReadUInt16(ReadOnlySpan<byte> data, bool little) => little ? Little16(data) : Big16(data);
        internal static uint ReadUInt32(ReadOnlySpan<byte> data, bool little) => little ? Little32(data) : Big32(data);
        internal static ulong ReadUInt64(ReadOnlySpan<byte> data, bool little) => little ? Little64(data) : Big64(data);

        private static ushort Little16(ReadOnlySpan<byte> data) => BinaryPrimitives.TryReadUInt16LittleEndian(data, out ushort value) ? value : (ushort)0;
        private static ushort Big16(ReadOnlySpan<byte> data) => BinaryPrimitives.TryReadUInt16BigEndian(data, out ushort value) ? value : (ushort)0;
        private static uint Little32(ReadOnlySpan<byte> data) => BinaryPrimitives.TryReadUInt32LittleEndian(data, out uint value) ? value : 0;
        private static uint Big32(ReadOnlySpan<byte> data) => BinaryPrimitives.TryReadUInt32BigEndian(data, out uint value) ? value : 0;
        private static ulong Little64(ReadOnlySpan<byte> data) => BinaryPrimitives.TryReadUInt64LittleEndian(data, out ulong value) ? value : 0;
        private static ulong Big64(ReadOnlySpan<byte> data) => BinaryPrimitives.TryReadUInt64BigEndian(data, out ulong value) ? value : 0;

        internal static byte[] GetLinkedStringTable(ELFParser parser, uint index) => IsStringTable(parser, index) ? parser.GetSectionData((int)index) : [];

        private static bool IsStringTable(ELFParser parser, uint index) =>
            index < parser.SectionHeaders.Count && parser.SectionHeaders[(int)index].sh_type == (uint)SectionType.SHT_STRTAB;

        private static readonly ConcurrentDictionary<Type, Dictionary<ulong, string>> s_enumNames = new();

        public static string GetTypeName(Type enumType, ulong type, string prefix) =>
            GetEnumName(enumType, type) ?? $"{prefix}UNKNOWN({type})";

        private static string? GetEnumName(Type enumType, ulong value) => EnumNames(enumType).GetValueOrDefault(value);
        private static Dictionary<ulong, string> EnumNames(Type type) => s_enumNames.GetOrAdd(type, ReadEnumNames);
        private static Dictionary<ulong, string> ReadEnumNames(Type type) => EnumValues(type).Distinct().ToDictionary(EnumNumber, EnumName);
        private static IEnumerable<Enum> EnumValues(Type type) => Enum.GetValues(type).Cast<Enum>();
        private static ulong EnumNumber(Enum value) => Convert.ToUInt64(value, System.Globalization.CultureInfo.InvariantCulture);
        private static string EnumName(Enum value) => value.ToString();
    }
}
