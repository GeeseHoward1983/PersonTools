using PersonalTools.ELFAnalyzer.Models;
using PersonalTools.Enums;
using System.Globalization;
using System.Text;

namespace PersonalTools.ELFAnalyzer.Core
{
    internal static class ELFNoteInfo
    {
        private const int HeaderSize = 12;
        private const int DisplayLimit = 64 * 1024;
        private readonly record struct NoteRange(ulong Offset, ulong Size, ulong Alignment);
        private readonly record struct NoteHeader(uint NameSize, uint DescriptionSize, uint Type);
        private readonly record struct NoteLayout(ulong Description, ulong Next);

        internal static string GetFormattedNotesInfo(ELFParser parser) => FormatRanges(parser, SelectRanges(parser));

        private static List<NoteRange> SelectRanges(ELFParser parser) => PreferSections(SectionRanges(parser), parser);
        private static List<NoteRange> PreferSections(List<NoteRange> sections, ELFParser parser) => sections.Count > 0 ? sections : SegmentRanges(parser);
        private static List<NoteRange> SectionRanges(ELFParser parser) => parser.SectionHeaders.Where(IsNote).Select(SectionRange).ToList();
        private static bool IsNote(ELFSectionHeader section) => section.sh_type == (uint)SectionType.SHT_NOTE;
        private static NoteRange SectionRange(ELFSectionHeader section) => new(section.sh_offset, section.sh_size, Alignment(section.sh_addralign));
        private static List<NoteRange> SegmentRanges(ELFParser parser) => parser.ProgramHeaders?.Where(IsNoteSegment).Select(SegmentRange).ToList() ?? [];
        private static bool IsNoteSegment(ELFProgramHeader header) => header.p_type == (uint)ProgramHeaderType.PT_NOTE;
        private static NoteRange SegmentRange(ELFProgramHeader header) => new(header.p_offset, header.p_filesz, Alignment(header.p_align));
        private static ulong Alignment(ulong alignment) => alignment == 8 ? 8UL : 4;

        private static string FormatRanges(ELFParser parser, List<NoteRange> ranges) =>
            ranges.Count == 0 ? "No note segments or sections found." + Environment.NewLine : JoinRanges(parser, ranges);

        private static string JoinRanges(ELFParser parser, List<NoteRange> ranges) => ELFSequence.Join(ranges, new NoteFormatter(parser).Format);

        private sealed record NoteFormatter(ELFParser Parser)
        {
            internal string Format(NoteRange range) => FormatRange(Parser, range);
        }

        private static string FormatRange(ELFParser parser, NoteRange range) =>
            Title(range) + FormatNotes(ELFParserUtils.FileRange(parser.FileData, range.Offset, range.Size), parser.Header, range.Alignment) + Environment.NewLine;

        private static string Title(NoteRange range) => FormattableString.Invariant($"Displaying notes found at file offset 0x{range.Offset:x8} with length 0x{range.Size:x8}:{Environment.NewLine}  Owner             Data size            Description{Environment.NewLine}");

        private static string FormatNotes(ReadOnlySpan<byte> bytes, ELFHeader header, ulong alignment) =>
            FormatNotes(new NoteState(new StringBuilder(), header, alignment), bytes);

        private static string FormatNotes(NoteState state, ReadOnlySpan<byte> bytes)
        {
            ELFVariableData.Walk(state, bytes, AppendFirst);
            return state.Text();
        }

        private sealed record NoteState(StringBuilder Output, ELFHeader Header, ulong Alignment)
        {
            internal string Text() => Output.ToString();
        }
        private static ReadOnlySpan<byte> AppendFirst(NoteState state, ReadOnlySpan<byte> bytes) =>
            bytes.Length >= HeaderSize ? AppendFirst(state.Output, bytes, state.Header, state.Alignment) : [];

        private static ReadOnlySpan<byte> AppendFirst(StringBuilder output, ReadOnlySpan<byte> bytes, ELFHeader header, ulong alignment) =>
            AppendRecord(output, bytes, header, ReadHeader(new ELFRecordReader(bytes, header)), alignment);

        private static NoteHeader ReadHeader(ELFRecordReader reader) => new(reader.UInt32(), reader.UInt32(), reader.UInt32());

        private static ReadOnlySpan<byte> AppendRecord(StringBuilder output, ReadOnlySpan<byte> bytes, ELFHeader header, NoteHeader note, ulong alignment) =>
            AppendBounded(output, bytes, header, note, Layout(note, alignment));

        private static NoteLayout Layout(NoteHeader note, ulong alignment) => Layout(Align(HeaderSize + (ulong)note.NameSize, alignment), note.DescriptionSize, alignment);
        private static NoteLayout Layout(ulong description, uint size, ulong alignment) => new(description, Align(description + size, alignment));
        private static ulong Align(ulong value, ulong alignment) => (value + alignment - 1) & ~(alignment - 1);

        private static ReadOnlySpan<byte> AppendBounded(StringBuilder output, ReadOnlySpan<byte> bytes, ELFHeader header, NoteHeader note, NoteLayout layout) =>
            layout.Next <= (ulong)bytes.Length ? AppendValid(new NoteEntry(output, header, note, layout), bytes) : [];

        private sealed record NoteEntry(StringBuilder Output, ELFHeader Header, NoteHeader Note, NoteLayout Layout)
        {
            internal int Size => (int)Layout.Next;
        }

        private static ReadOnlySpan<byte> AppendValid(NoteEntry entry, ReadOnlySpan<byte> bytes) =>
            ELFVariableData.Visit(entry, bytes, entry.Size, AppendEntry);

        private static void AppendEntry(NoteEntry entry, ReadOnlySpan<byte> bytes, int _) => AppendValidLine(entry.Output, bytes, entry.Note, entry.Layout, entry.Header);

        private static void AppendValidLine(StringBuilder output, ReadOnlySpan<byte> bytes, NoteHeader note, NoteLayout layout, ELFHeader header) =>
            AppendLine(output, note, Owner(bytes, note), Description(bytes, note, layout), header.IsLittleEndian());

        private static string Owner(ReadOnlySpan<byte> bytes, NoteHeader note) => ELFParserUtils.ReadCString(bytes.Slice(HeaderSize, (int)note.NameSize));
        private static ReadOnlySpan<byte> Description(ReadOnlySpan<byte> bytes, NoteHeader note, NoteLayout layout) => bytes.Slice((int)layout.Description, (int)note.DescriptionSize);

        private static void AppendLine(StringBuilder output, NoteHeader note, string owner, ReadOnlySpan<byte> data, bool little) =>
            output.AppendLine(CultureInfo.InvariantCulture, $"  {owner,-18}0x{note.DescriptionSize:x8}           {Describe(owner, note.Type, data, little)}");

        private static string Describe(string owner, uint type, ReadOnlySpan<byte> bytes, bool little) => owner switch
        {
            "GNU" => DescribeGnu(type, bytes, little),
            "Android" => DescribeAndroid(type, bytes),
            "CC" => $"Compiler Info (type: {type})",
            _ => $"type 0x{type:x} (type: {type})"
        };

        private static string DescribeGnu(uint type, ReadOnlySpan<byte> bytes, bool little) => type switch
        {
            1 => DescribeAbi(bytes, little),
            2 => "NT_GNU_HWCAP",
            3 => $"NT_GNU_BUILD_ID (unique build ID bitstring)\n    Build ID: {BuildId(bytes)}",
            4 => $"NT_GNU_GOLD_VERSION (gold version)\n    Version: gold {ELFParserUtils.ReadCString(bytes)}",
            5 => "NT_GNU_PROPERTY_TYPE_0",
            _ => $"Unknown GNU note type {type}"
        };

        private static string DescribeAbi(ReadOnlySpan<byte> bytes, bool little) => bytes.Length < 16 ? "NT_GNU_ABI_TAG" : FormatAbi(new ELFRecordReader(bytes, little, false));
        private static string FormatAbi(ELFRecordReader reader) => $"NT_GNU_ABI_TAG (OS: {OsName(reader.UInt32())}, ABI: {AbiVersion(ref reader)})";
        private static string AbiVersion(ref ELFRecordReader reader) => $"{reader.UInt32()}.{reader.UInt32()}.{reader.UInt32()}";
        private static string OsName(uint os) => os switch { 0 => "Linux", 1 => "Hurd", 2 => "Solaris", 3 => "FreeBSD", 4 => "NetBSD", 5 => "Syllable", 6 => "NaCl", _ => $"Unknown ({os})" };
        private static ReadOnlySpan<byte> DisplayBytes(ReadOnlySpan<byte> bytes) => bytes[..Math.Min(bytes.Length, DisplayLimit)];
        private static string BuildId(ReadOnlySpan<byte> bytes) => Convert.ToHexStringLower(DisplayBytes(bytes)) + (bytes.Length > DisplayLimit ? "..." : "");
        private static string DescribeAndroid(uint type, ReadOnlySpan<byte> bytes) => type == 1 ? AndroidVersion(bytes) : $"Unknown Android note type {type}";
        private static string AndroidVersion(ReadOnlySpan<byte> bytes) => $"NT_VERSION (version)\n   description data: {HexDump(bytes)}";
        private static string HexDump(ReadOnlySpan<byte> bytes) => FormatHex(DisplayBytes(bytes)) + (bytes.Length > DisplayLimit ? " ?" : "");
        private static string FormatHex(ReadOnlySpan<byte> bytes) => string.Join(' ', HexBytes(bytes));
        private static IEnumerable<string> HexBytes(ReadOnlySpan<byte> bytes) => bytes.ToArray().Select(HexByte);
        private static string HexByte(byte value) => $"{value:x2}";
    }
}
