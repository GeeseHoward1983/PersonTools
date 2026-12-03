namespace PersonalTools.ELFAnalyzer.Core
{
    // Stride comes from the file; only the ABI-defined prefix of each entry is decoded.
    internal readonly record struct ELFTableLayout(ulong Offset, ulong Stride, int Count, int RecordSize)
    {
        internal static ELFTableLayout Create(byte[] file, ulong offset, ulong stride, ulong requested, int size) =>
            new(offset, stride, Available(file, offset, stride, requested, size), size);

        private static int Available(byte[] file, ulong offset, ulong stride, ulong requested, int size) =>
            HasFirstEntry(file, offset, stride, size) ? CountEntries((ulong)file.Length - offset, stride, requested) : 0;

        private static bool HasFirstEntry(byte[] file, ulong offset, ulong stride, int size) =>
            offset != 0 && stride >= (ulong)size && ELFParserUtils.IsRangeWithin(offset, stride, (ulong)file.Length);

        private static int CountEntries(ulong remaining, ulong stride, ulong requested) => (int)Math.Min(requested, remaining / stride);

        internal List<T> Read<T>(Func<int, T> entry) => ELFSequence.Read(Count, entry);
        internal IEnumerable<T> Select<T>(Func<int, T> entry) => ELFSequence.Select(Count, entry);

        internal ReadOnlySpan<byte> Entry(byte[] file, int index) => ELFParserUtils.FileRange(file, EntryOffset(index), (ulong)RecordSize);
        private ulong EntryOffset(int index) => Offset + (ulong)index * Stride;
    }
}
