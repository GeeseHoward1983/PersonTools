using System.Text;

namespace PersonalTools.ELFAnalyzer.Core
{
    internal static class ELFVariableData
    {
        internal static string? ReadCString(ref ReadOnlySpan<byte> bytes) => ReadCString(ref bytes, bytes.IndexOf((byte)0));
        private static string? ReadCString(ref ReadOnlySpan<byte> bytes, int end) =>
            end >= 0 ? DecodeCString(ref bytes, end) : Invalidate<string>(ref bytes);

        private static string DecodeCString(ref ReadOnlySpan<byte> bytes, int end) =>
            AdvanceString(ref bytes, end + 1, Encoding.UTF8.GetString(bytes[..end]));

        private static string AdvanceString(ref ReadOnlySpan<byte> bytes, int width, string value)
        {
            bytes = bytes[width..];
            return value;
        }

        internal delegate ReadOnlySpan<byte> Step<T>(T state, ReadOnlySpan<byte> bytes);

        internal static void Walk<T>(T state, ReadOnlySpan<byte> bytes, Step<T> step)
        {
            while (!bytes.IsEmpty) bytes = step(state, bytes);
        }

        internal delegate void Record<T>(T state, ReadOnlySpan<byte> bytes, int size);

        internal static ReadOnlySpan<byte> Visit<T>(T state, ReadOnlySpan<byte> bytes, int size, Record<T> record) =>
            Visit(state, bytes, size, record, Skip(bytes, size));

        private static ReadOnlySpan<byte> Visit<T>(T state, ReadOnlySpan<byte> bytes, int size, Record<T> record, ReadOnlySpan<byte> next)
        {
            record(state, bytes, size);
            return next;
        }

        private static ReadOnlySpan<byte> Skip(ReadOnlySpan<byte> bytes, int size) => bytes[size..];

        internal static ulong? ReadUleb(ref ReadOnlySpan<byte> bytes) => ReadUleb(ref bytes, PrefixLength(bytes));
        private static ulong? ReadUleb(ref ReadOnlySpan<byte> bytes, int width) =>
            IsValid(bytes, width) ? Advance(ref bytes, width, Accumulate(bytes[..width])) : InvalidateValue(ref bytes);

        private static bool IsValid(ReadOnlySpan<byte> bytes, int width) => width != 0 && (width < 10 || bytes[9] <= 1);

        private static ulong Advance(ref ReadOnlySpan<byte> bytes, int width, ulong value)
        {
            bytes = bytes[width..];
            return value;
        }

        private static T? Invalidate<T>(ref ReadOnlySpan<byte> bytes) where T : class
        {
            bytes = [];
            return null;
        }

        private static ulong? InvalidateValue(ref ReadOnlySpan<byte> bytes)
        {
            bytes = [];
            return null;
        }

        private static int PrefixLength(ReadOnlySpan<byte> bytes) => FindTerminator(bytes[..Math.Min(bytes.Length, 10)]);
        private static int FindTerminator(ReadOnlySpan<byte> bytes) => bytes.IndexOfAnyInRange((byte)0, (byte)0x7f) + 1;

        private static ulong Accumulate(ReadOnlySpan<byte> bytes)
        {
            // A valid UInt64 ULEB has at most ten groups, so the recursion is bounded.
            return bytes.IsEmpty ? 0 : AddGroup(Accumulate(bytes[1..]), bytes[0]);
        }

        private static ulong AddGroup(ulong value, byte group) => (value << 7) | (group & 0x7fUL);
    }
}
