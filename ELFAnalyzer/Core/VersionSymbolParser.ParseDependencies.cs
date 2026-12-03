using PersonalTools.ELFAnalyzer.Models;
using PersonalTools.Enums;

namespace PersonalTools.ELFAnalyzer.Core
{
    internal static partial class VersionSymbolParser
    {
        private const int NeedSize = 16;
        private const int NeedAuxSize = 16;
        private sealed record VersionContext(byte[] Bytes, byte[] Strings, ELFHeader Header, ulong Limit)
        {
            internal uint NeedNextAt(int offset) => NeedNext(this, offset);
            internal uint DefinitionNextAt(int offset) => DefinitionNext(this, offset);
            internal NeedAux AuxiliaryAt(int offset) => ReadAuxiliary(this, offset);
        }
        private readonly record struct NeedHeader(ushort Revision, ushort Count, uint File, uint Aux, uint Next);
        internal sealed record Need(int Offset, ushort Revision, ushort Count, string File, IReadOnlyList<NeedAux> Versions);
        internal readonly record struct NeedAux(int Offset, ushort Flags, ushort Index, string Name);

        private static VersionContext Context(ELFParser parser, ELFSectionHeader section, DynamicTag address, DynamicTag count) =>
            new(parser.CopySectionData(section), Strings(parser, section), parser.Header, Limit(parser, section, address, count) ?? ulong.MaxValue);

        private static IEnumerable<int> Offsets(VersionContext context, int size, Func<int, uint> relative) =>
            Offsets(new Chain(context.Bytes.Length, size, relative), 0, context.Limit);

        private sealed record Chain(int End, int Size, Func<int, uint> Relative)
        {
            internal int? NextAt(int offset) => NextRecord(offset, Size, End, Relative);
            internal int? First(int start) => FirstOffset(start, Size, End);
        }

        private static IEnumerable<int> Offsets(Chain chain, int start, ulong limit) => Walk(new ChainCursor(chain, chain.First(start), limit));

        private static IEnumerable<int> Walk(ChainCursor cursor)
        {
            while (cursor.HasNext) yield return cursor.Take();
        }

        private sealed class ChainCursor(Chain chain, int? offset, ulong remaining)
        {
            internal bool HasNext => offset.HasValue && remaining > 0;

            internal int Take() => Advance(offset.GetValueOrDefault());

            private int Advance(int current)
            {
                MoveNext(current);
                return current;
            }

            private void MoveNext(int current)
            {
                remaining--;
                offset = Next(current);
            }

            private int? Next(int current) => chain.NextAt(current);
        }

        private static int? FirstOffset(int start, int size, int end) => CanRead(start, size, end) ? start : null;
        private static int? NextRecord(int offset, int size, int end, Func<int, uint> relative) => Next(offset, relative(offset), end, size);
        private static int End(VersionContext context, int offset, uint relative) => RecordEnd(offset, relative, context.Bytes.Length);
        private static uint ReadU32(VersionContext context, int offset) => ELFParserUtils.ReadUInt32(context.Bytes, offset, context.Header.IsLittleEndian());
        private static string ReadName(VersionContext context, int offset) => Name(context.Strings, ReadU32(context, offset));

        private static void ParseVersionDependencies(ELFParser parser)
        {
            foreach (ELFSectionHeader section in Sections(parser, SectionType.SHT_GNU_verneed)) RegisterNeeds(parser, section);
        }

        private static void RegisterNeeds(ELFParser parser, ELFSectionHeader section)
        {
            foreach (Need entry in ReadNeeds(parser, section)) RegisterAuxiliaries(parser, entry);
        }

        private static void RegisterAuxiliaries(ELFParser parser, Need entry)
        {
            foreach (NeedAux aux in entry.Versions) parser.VersionDependencies.TryAdd(aux.Index, aux.Name);
        }

        internal static IEnumerable<Need> ReadNeeds(ELFParser parser, ELFSectionHeader section) =>
            ReadNeeds(Context(parser, section, DynamicTag.DT_VERNEED, DynamicTag.DT_VERNEEDNUM));

        private static IEnumerable<Need> ReadNeeds(VersionContext context)
        {
            foreach (int offset in Offsets(context, NeedSize, context.NeedNextAt)) yield return ReadNeed(context, offset);
        }

        private static uint NeedNext(VersionContext context, int offset) => ReadU32(context, offset + 12);
        private static Need ReadNeed(VersionContext context, int offset) => ReadNeed(context, offset, ReadNeedFields(ReaderAt(context, offset)));
        private static ELFRecordReader ReaderAt(VersionContext context, int offset) => new(context.Bytes.AsSpan(offset), context.Header);
        private static NeedHeader ReadNeedFields(ELFRecordReader reader) => ReadNeedTail(ref reader, reader.Half(), reader.Half());
        private static NeedHeader ReadNeedTail(ref ELFRecordReader reader, ushort revision, ushort count) => new(revision, count, reader.UInt32(), reader.UInt32(), reader.UInt32());

        private static Need ReadNeed(VersionContext context, int offset, NeedHeader header) =>
            new(offset, header.Revision, header.Count, Name(context.Strings, header.File), ReadAuxiliaries(context, offset, header));

        private static NeedAux[] ReadAuxiliaries(VersionContext context, int offset, NeedHeader header) =>
            header.Aux >= NeedSize ? ReadAuxiliaries(context, header, End(context, offset, header.Next), (long)offset + header.Aux) : [];

        private static NeedAux[] ReadAuxiliaries(VersionContext context, NeedHeader header, int end, long start) =>
            CanRead(start, NeedAuxSize, end) ? Auxiliaries(context, header.Count, end, (int)start).ToArray() : [];

        private static IEnumerable<NeedAux> Auxiliaries(VersionContext context, ushort count, int end, int start) =>
            AuxiliaryOffsets(context, count, end, start).Select(context.AuxiliaryAt);

        private static IEnumerable<int> AuxiliaryOffsets(VersionContext context, ushort count, int end, int start) =>
            Offsets(new Chain(end, NeedAuxSize, context.NeedNextAt), start, count);

        private static NeedAux ReadAuxiliary(VersionContext context, int offset) => ReadAuxiliary(context, offset, ReaderAt(context, offset + 4));
        private static NeedAux ReadAuxiliary(VersionContext context, int offset, ELFRecordReader reader) =>
            new(offset, reader.Half(), ELFSymbolNameResolver.VersionIndex(reader.Half()), Name(context.Strings, reader.UInt32()));
    }
}
