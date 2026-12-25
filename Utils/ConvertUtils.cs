using System.Buffers.Binary;
using System.Text;
using System.Text.RegularExpressions;

namespace PersonalTools.Utils
{
    internal static class ConvertUtils
    {
        /// <summary>
        /// 将Hex字符串转换为字节数组
        /// </summary>
        /// <param name="hex">十六进制字符串</param>
        /// <returns>字节数组</returns>
        public static byte[] HexStringToByteArray(string hex)
        {
            ArgumentNullException.ThrowIfNull(hex);
            return ParseHex(NormalizeHex(hex));
        }

        private static ReadOnlySpan<char> NormalizeHex(string hex) => StripPrefix(StripWhitespace(hex));

        private static string StripWhitespace(string hex) => Whitespace.Replace(hex, string.Empty);

        private static readonly Regex Whitespace = new(@"\s+");

        private static ReadOnlySpan<char> StripPrefix(string hex) =>
            hex.StartsWith("0x", StringComparison.OrdinalIgnoreCase) ? hex.AsSpan(2) : hex.AsSpan();

        private static byte[] ParseHex(ReadOnlySpan<char> hex)
        {
            return HexLengthError(hex.Length) is { } error
                ? throw new ArgumentException(error, nameof(hex))
                : Convert.FromHexString(hex);
        }

        private static string? HexLengthError(int length) => length switch
        {
            0 => "Hex字符串不能为空",
            _ when (length & 1) != 0 => "Hex字符串长度必须是偶数",
            _ => null,
        };

        /// <summary>反转低 width 位，位宽限制在 [0,32]。</summary>
        public static uint ReverseBits(uint value, int width) =>
            width <= 0 ? 0 : ReverseWord(value) >> (32 - Math.Min(width, 32));

        private static uint ReverseWord(uint value) =>
            BinaryPrimitives.ReverseEndianness(SwapNibbles(SwapPairs(SwapBits(value))));

        // 逐级交换相邻的位、2 位组、半字节，最后交换字节顺序。
        private static uint SwapBits(uint value) => SwapGroups(value, 1, 0x55555555u);
        private static uint SwapPairs(uint value) => SwapGroups(value, 2, 0x33333333u);
        private static uint SwapNibbles(uint value) => SwapGroups(value, 4, 0x0F0F0F0Fu);
        private static uint SwapGroups(uint value, int shift, uint mask) =>
            ((value & mask) << shift) | ((value >> shift) & mask);

        public static string ToHexString(byte[] bytes, int startIndex, int length)
        {
            return Convert.ToHexString(bytes, startIndex, length);
        }

        public static string ToHexString(byte[] bytes)
        {
            return Convert.ToHexString(bytes);
        }

        public static string EnumerableToString(string? separator, IEnumerable<string> values)
        {
            // string.Join 对空序列本就返回 string.Empty，无需额外 Any() 判空（避免二次枚举惰性序列）
            return string.Join(separator, values);
        }

        /// <summary>按输入模式取字节：isHex=true 按十六进制解析，否则按 UTF-8。</summary>
        public static byte[] InputBytes(string text, bool isHex)
        {
            return isHex ? ReadHexInput(text) : Encoding.UTF8.GetBytes(text);
        }

        private static byte[] ReadHexInput(string input) => input.Length == 0 ? [] : HexStringToByteArray(input);

        private static readonly UTF8Encoding StrictUtf8 = new(false, true);

        public static bool RequiresHex(byte[] bytes) => bytes.Any(IsInvisibleControl) || !System.Text.Unicode.Utf8.IsValid(bytes);
        private static bool IsInvisibleControl(byte value) => value is (< 32 and not (9 or 10 or 13)) or 127;

        /// <summary>按输出模式取字符串：isHex=true 转十六进制，否则按 UTF-8 解码。</summary>
        public static string OutputString(byte[] bytes, bool isHex)
        {
            return isHex ? ToHexString(bytes) : StrictUtf8.GetString(bytes);
        }
    }
}