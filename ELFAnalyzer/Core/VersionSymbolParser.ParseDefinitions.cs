using PersonalTools.ELFAnalyzer.Models;
using PersonalTools.Enums;

namespace PersonalTools.ELFAnalyzer.Core
{
    internal static partial class VersionSymbolParser
    {
        private const int DefinitionSize = 20;
        private const int DefinitionAuxSize = 8;
        private readonly record struct DefinitionHeader(ushort Revision, ushort Flags, ushort Index, ushort Count, uint Aux, uint Next);
        internal readonly record struct Definition(int Offset, ushort Revision, ushort Flags, ushort Index, ushort Count, string Name)
        {
            internal string[] Parents { get; init; } = [];
        }

        private static void ParseVersionDefinitions(ELFParser parser)
        {
            foreach (ELFSectionHeader section in Sections(parser, SectionType.SHT_GNU_verdef)) RegisterDefinitions(parser, section);
        }

        private static void RegisterDefinitions(ELFParser parser, ELFSectionHeader section)
        {
            foreach (Definition item in ReadDefinitions(parser, section)) parser.VersionDefinitions.TryAdd(item.Index, item.Name);
        }

        internal static IEnumerable<Definition> ReadDefinitions(ELFParser parser, ELFSectionHeader section) =>
            ReadDefinitions(Context(parser, section, DynamicTag.DT_VERDEF, DynamicTag.DT_VERDEFNUM));

        private static IEnumerable<Definition> ReadDefinitions(VersionContext context)
        {
            foreach (int offset in Offsets(context, DefinitionSize, context.DefinitionNextAt)) yield return ReadDefinition(context, offset);
        }

        private static uint DefinitionNext(VersionContext context, int offset) => ReadU32(context, offset + 16);
        private static Definition ReadDefinition(VersionContext context, int offset) =>
            ReadDefinition(context, offset, DefinitionFields(new ELFRecordReader(context.Bytes.AsSpan(offset), context.Header)));

        private static DefinitionHeader DefinitionFields(ELFRecordReader reader) =>
            DefinitionTail(ref reader, ReadDefinitionIdentity(ref reader));

        private readonly record struct DefinitionIdentity(ushort Revision, ushort Flags, ushort Index, ushort Count);
        private static DefinitionIdentity ReadDefinitionIdentity(ref ELFRecordReader reader) => new(reader.Half(), reader.Half(), reader.Half(), reader.Half());

        private static DefinitionHeader DefinitionTail(ref ELFRecordReader reader, DefinitionIdentity identity)
        {
            reader.Skip(4); // vd_hash
            return DefinitionOffsets(ref reader, identity);
        }

        private static DefinitionHeader DefinitionOffsets(ref ELFRecordReader reader, DefinitionIdentity identity) =>
            new(identity.Revision, identity.Flags, identity.Index, identity.Count, reader.UInt32(), reader.UInt32());

        private static Definition ReadDefinition(VersionContext context, int offset, DefinitionHeader header) =>
            CreateDefinition(offset, header, DefinitionNames(context, offset, header).ToArray());

        private static Definition CreateDefinition(int offset, DefinitionHeader header, string[] names) =>
            new(offset, header.Revision, header.Flags, header.Index, header.Count, names.FirstOrDefault() ?? "")
            { Parents = names.Length > 1 ? names[1..] : [] };

        private static IEnumerable<string> DefinitionNames(VersionContext context, int offset, DefinitionHeader header) =>
            ValidDefinitionAux(context, offset, header) ? ReadNames(context, offset, header) : [];

        private static IEnumerable<string> ReadNames(VersionContext context, int offset, DefinitionHeader header) =>
            new DefinitionAuxReader(context, End(context, offset, header.Next)).Names(offset + (int)header.Aux, header.Count);

        private sealed record DefinitionAuxReader(VersionContext Context, int End)
        {
            internal IEnumerable<string> Names(int start, ushort count) =>
                Offsets(new Chain(End, DefinitionAuxSize, NextAt), start, count).Select(NameAt);
            private uint NextAt(int offset) => ReadU32(Context, offset + 4);
            private string NameAt(int offset) => ReadName(Context, offset);
        }

        private static bool ValidDefinitionAux(VersionContext context, int offset, DefinitionHeader header) =>
            header.Count > 0 && header.Aux >= DefinitionSize && CanRead((long)offset + header.Aux, DefinitionAuxSize, End(context, offset, header.Next));
    }
}
