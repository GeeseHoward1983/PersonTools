using PersonalTools.ELFAnalyzer.Models;
using PersonalTools.Enums;
using System.Text;
using System.Buffers.Binary;
using System.Runtime.InteropServices;

namespace PersonalTools.ELFAnalyzer.Core
{
    internal static class ELFExidxInfo
    {
        private const string NoEntries = "There are no exception index entries in this file.";
        private const int EntrySize = 8;
        private readonly record struct SymbolEntry(ELFSymbol Symbol, SectionType Type, int Index, ulong Address);
        private const string Pending = "[待重定位]";
        private sealed record ObjectData(ELFPrel31 Relocations, Dictionary<uint, SymbolEntry[]> Symbols)
        {
            internal SymbolEntry[] InSection(uint section) => Symbols.GetValueOrDefault(section) ?? [];
        }

        private sealed record Context(ELFParser Parser, SymbolEntry[] Symbols)
        {
            internal ObjectData? Object { get; init; }
            internal uint Section { get; init; }
            internal string Format(int index) => FormatSection(At((uint)index), Parser.SectionHeaders[index]);
            internal Context At(uint section) => Object == null ? this : this with { Section = section, Symbols = Object.InSection(section) };
            internal ulong Start(ELFSectionHeader section) => Object == null ? section.sh_addr : 0;
            internal bool HasPatch(ulong offset) => Object?.Relocations.HasPatch(Section, offset) == true;
            internal ELFPrel31.Target? Resolve(ulong offset, uint word) => Object?.Relocations.Resolve(Section, offset, word);
        }

        private static Context CreateContext(ELFParser parser) => CreateContext(parser, SortedSymbols(parser));
        private static Context CreateContext(ELFParser parser, SymbolEntry[] symbols) => parser.Header.E_type == (ushort)ELFType.ET_REL
            ? new(parser, []) { Object = new(new ELFPrel31(parser), BySection(symbols)) } : new(parser, symbols);
        private static Dictionary<uint, SymbolEntry[]> BySection(SymbolEntry[] symbols) =>
            symbols.GroupBy(SectionIndex).ToDictionary(GroupIndex, GroupSymbols);
        private static uint GroupIndex(IGrouping<uint, SymbolEntry> group) => group.Key;
        private static SymbolEntry[] GroupSymbols(IGrouping<uint, SymbolEntry> group) => group.ToArray();
        private static uint SectionIndex(SymbolEntry entry) => entry.Symbol.SectionIndex;

        private sealed record ExidxState(StringBuilder Output, Context Context, ulong Start);

        internal static string GetFormattedExidxInfo(ELFParser parser) => Fallback(FormatEntries(parser));
        internal static string FormatEntries(ELFParser parser) => Format(parser, Sections(parser));
        private static int[] Sections(ELFParser parser) => parser.Header.E_machine == (ushort)EMachine.EM_ARM
            ? ExidxIndices(parser).ToArray() : [];
        private static IEnumerable<int> ExidxIndices(ELFParser parser) =>
            Enumerable.Range(0, parser.SectionHeaders.Count).Where(new IndexFilter(parser).Matches);
        private sealed record IndexFilter(ELFParser Parser)
        {
            internal bool Matches(int index) => IsExidx(Parser.SectionHeaders[index]);
        }
        private static bool IsExidx(ELFSectionHeader section) => section.sh_type == (uint)SectionType.SHT_ARM_EXIDX;
        private static string Format(ELFParser parser, int[] sections) => sections.Length == 0 ? string.Empty : Format(CreateContext(parser), sections);
        private static string NoNotes() => NoEntries + Environment.NewLine;
        private static string Format(Context context, int[] sections) => ELFSequence.Join(sections, context.Format);
        private static string Fallback(string text) => text.Length == 0 ? NoNotes() : text;
        private static string FormatSection(Context context, ELFSectionHeader section) => FormatSection(context, context.Start(section), context.Parser.SectionBytes(section));
        private static string FormatSection(Context context, ulong address, ReadOnlySpan<byte> bytes) => FormatEntries(new ExidxState(new StringBuilder(), context, address), bytes);

        private static string FormatEntries(ExidxState state, ReadOnlySpan<byte> bytes)
        {
            ReadEntries(state, bytes);
            return state.Output.ToString();
        }

        private delegate void RecordVisitor<T>(T state, ReadOnlySpan<byte> bytes, int offset);
        private static void VisitRecords<T>(T state, ReadOnlySpan<byte> bytes, int width, RecordVisitor<T> visit)
        {
            for (int offset = 0; offset <= bytes.Length - width; offset += width) visit(state, bytes, offset);
        }

        private static void ReadEntries(ExidxState state, ReadOnlySpan<byte> bytes) => VisitRecords(state, bytes, EntrySize, ReadEntry);
        private static void ReadEntry(ExidxState state, ReadOnlySpan<byte> bytes, int offset) => AppendAt(state.Output, state.Context, state.Start, bytes, offset);

        private static void AppendAt(StringBuilder output, Context context, ulong address, ReadOnlySpan<byte> bytes, int offset) =>
            AppendEntry(output, context, address + (uint)offset, new ELFRecordReader(bytes[offset..], context.Parser.Header));

        private static void AppendEntry(StringBuilder output, Context context, ulong address, ELFRecordReader reader) =>
            AppendEntry(output, context, address, reader.UInt32(), reader.UInt32());

        private static void AppendEntry(StringBuilder output, Context context, ulong address, uint function, uint data) =>
            AppendEntry(output, context, EntryData(context, address, function, data));

        private static void AppendEntry(StringBuilder output, Context context, UnwindEntry entry)
        {
            AppendUnwind(output, context, entry);
            output.AppendLine();
        }

        private readonly record struct UnwindEntry(ulong Address, string Label, uint Data);
        private static UnwindEntry EntryData(Context context, ulong address, uint function, uint data) =>
            new(address + 4, FunctionLabel(context, address, function), data);
        private static string FunctionLabel(Context context, ulong address, uint function) => context.Object == null
            ? DescribeAddress(context, ResolvePrel31(address, function)) : DescribeTarget(context, context.Resolve(address, function));
        private static string DescribeTarget(Context context, ELFPrel31.Target? target) =>
            target is { } location ? DescribeTarget(context.At(location.Section), location) : Pending;
        private static string DescribeTarget(Context context, ELFPrel31.Target target) =>
            $"[{target.Section}] {DescribeAddress(context, target.Offset)}";
        private static void AppendUnwind(StringBuilder output, Context context, UnwindEntry entry) => AppendUnwind(output, context, entry.Address, entry.Label, entry.Data);

        // PREL31 adds a signed 31-bit displacement to the position of the word (AArch32).
        private static uint ResolvePrel31(ulong address, uint encoded) => unchecked((uint)address + (uint)ELFPrel31.Displacement(encoded));
        private static bool IsCompact(uint data) => (data & 0x80000000) != 0;
        private static byte Model(uint data) => (byte)((data >> 24) & 0x7f);

        private static void AppendUnwind(StringBuilder output, Context context, ulong address, string label, uint data)
        {
            if (context.HasPatch(address)) AppendTarget(output, context, label, context.Resolve(address, data));
            else AppendUnpatched(output, context, address, label, data);
        }

        private static void AppendTarget(StringBuilder output, Context context, string label, ELFPrel31.Target? target)
        {
            if (target is { } location) AppendTarget(output, context, label, location);
            else output.AppendLine(label + ": " + Pending);
        }

        private static void AppendTarget(StringBuilder output, Context context, string label, ELFPrel31.Target target) =>
            AppendExtab(output, context.At(target.Section), $"{label} -> [{target.Section}]", target.Offset);

        private static void AppendUnpatched(StringBuilder output, Context context, ulong address, string label, uint data)
        {
            if (data == 1) output.AppendLine(label + ": @0x1 (cantunwind)");
            else AppendModel(output, context, address, label, data);
        }

        private static void AppendModel(StringBuilder output, Context context, ulong address, string label, uint data)
        {
            if (IsCompact(data)) AppendInline(output, label, data);
            else AppendPointer(output, context, address, label, data);
        }

        private static void AppendPointer(StringBuilder output, Context context, ulong address, string label, uint data)
        {
            if (context.Object != null) output.AppendLine(label + ": " + Pending);
            else AppendExtab(output, context, label, ResolvePrel31(address, data));
        }

        private static void AppendInline(StringBuilder output, string label, uint data)
        {
            AppendAddress(output, label, data);
            AppendInlineModel(output, data);
        }

        private static void AppendInlineModel(StringBuilder output, uint data) => AppendCompact(output, Model(data), InlineInstructions(data));
        private static byte[] InlineInstructions(uint data) => Model(data) == 0 ? ShortInstructions(data) : [];

        private static void AppendAddress(StringBuilder output, string label, uint address) => output.AppendLine(FormattableString.Invariant($"{label}: @0x{address:x}"));
        private static byte[] ShortInstructions(uint data) => [ByteAt(data, 16), ByteAt(data, 8), ByteAt(data, 0)];
        private static byte ByteAt(uint data, int shift) => unchecked((byte)(data >> shift));

        private static void AppendExtab(StringBuilder output, Context context, string label, uint address)
        {
            AppendAddress(output, label, address);
            ReadExtabHeader(output, context, address);
        }

        private static void ReadExtabHeader(StringBuilder output, Context context, uint address) => AppendExtabHeader(output, context, address, ExtabBytes(context, address, 4));

        private static ReadOnlySpan<byte> ExtabBytes(Context context, uint address, ulong size) =>
            context.Object == null ? ELFVirtualAddressReader.ReadFileBytes(context.Parser, address, size, SectionType.SHT_PROGBITS)
                : context.Object.Relocations.Read(context.Section, address, size);

        private static void AppendExtabHeader(StringBuilder output, Context context, uint address, ReadOnlySpan<byte> bytes)
        {
            if (!bytes.IsEmpty) AppendExtabHeader(output, context, address, ReadWord(context, bytes));
        }

        private static uint ReadWord(Context context, ReadOnlySpan<byte> bytes) => ELFParserUtils.ReadUInt32(bytes, context.Parser.Header.IsLittleEndian());
        private static void AppendExtabHeader(StringBuilder output, Context context, uint address, uint data)
        {
            if (IsCompact(data)) AppendCompact(output, Model(data), Instructions(context, address, data));
            else output.AppendLine("  Personality routine: " + FunctionLabel(context, address, data));
        }

        private static byte[] Instructions(Context context, uint address, uint data) => Model(data) switch
        {
            0 => ShortInstructions(data),
            1 or 2 => LongInstructions(context, address, data),
            _ => []
        };

        private static byte[] LongInstructions(Context context, uint address, uint data) =>
            LongInstructions(context, data, ExtabBytes(context, address, TotalSize(data)));
        private static ulong TotalSize(uint data) => 4UL * (1UL + ByteAt(data, 16));
        private static byte[] LongInstructions(Context context, uint data, ReadOnlySpan<byte> bytes) =>
            bytes.IsEmpty ? [] : FillInstructions(context, bytes[4..], LongPrefix(data, bytes.Length));
        private static byte[] LongPrefix(uint data, int size)
        {
            return WritePrefix(new byte[size - 2], data);
        }

        private static byte[] WritePrefix(byte[] result, uint data)
        {
            SetPrefix(result, data);
            return result;
        }

        private static void SetPrefix(byte[] result, uint data) =>
            System.Buffers.Binary.BinaryPrimitives.WriteUInt16BigEndian(result, unchecked((ushort)data));

        private static byte[] FillInstructions(Context context, ReadOnlySpan<byte> bytes, byte[] result) =>
            FillInstructions(new InstructionState(context, result), bytes);

        private static byte[] FillInstructions(InstructionState state, ReadOnlySpan<byte> bytes)
        {
            WriteBody(state, bytes);
            return state.Result;
        }

        private sealed record InstructionState(Context Context, byte[] Result)
        {
            internal bool ReverseWords => Context.Parser.Header.IsLittleEndian();
            internal Span<byte> Payload => Result.AsSpan(2);
        }

        private static void WriteBody(InstructionState state, ReadOnlySpan<byte> bytes)
        {
            if (state.ReverseWords) ReverseWords(bytes, state.Payload);
            else bytes.CopyTo(state.Payload);
        }

        private static void ReverseWords(ReadOnlySpan<byte> bytes, Span<byte> target) =>
            BinaryPrimitives.ReverseEndianness(MemoryMarshal.Cast<byte, uint>(bytes), MemoryMarshal.Cast<byte, uint>(target));

        private static void AppendCompact(StringBuilder output, byte model, byte[] instructions)
        {
            AppendModelNumber(output, model);
            AppendModelInstructions(output, model, instructions);
        }

        private static void AppendModelInstructions(StringBuilder output, byte model, byte[] instructions)
        {
            if (model <= 2) ELFUnwindInstructions.Append(output, instructions);
        }

        private static void AppendModelNumber(StringBuilder output, byte model) => output.AppendLine(FormattableString.Invariant($"  Compact model index: {model}"));
        private static SymbolEntry[] SortedSymbols(ELFParser parser) => Sort(SymbolEntries(parser)).ToArray();
        private static IEnumerable<SymbolEntry> SymbolEntries(ELFParser parser) => AllSymbols(parser).Where(IsNamedCode);
        private static IEnumerable<SymbolEntry> Sort(IEnumerable<SymbolEntry> entries) => entries.OrderBy(Address);
        private static ulong Address(SymbolEntry entry) => entry.Address;
        private static IEnumerable<SymbolEntry> AllSymbols(ELFParser parser) => parser.Symbols.SelectMany(SymbolEntries);
        private static IEnumerable<SymbolEntry> SymbolEntries(KeyValuePair<SectionType, List<ELFSymbol>> pair) =>
            pair.Value.Select(new SymbolSource(pair.Key).Entry);

        private readonly record struct SymbolSource(SectionType Type)
        {
            internal SymbolEntry Entry(ELFSymbol symbol, int index) => ToEntry(symbol, Type, index);
        }
        private static SymbolEntry ToEntry(ELFSymbol symbol, SectionType type, int index) => new(symbol, type, index, symbol.StValue & ~1UL);
        private static bool IsNamedCode(SymbolEntry entry) => entry.Symbol.StName != 0 && entry.Symbol.StShndx != 0 && IsCodeType(entry.Symbol.StInfo);
        private static bool IsCodeType(byte info) => (info & 15) is (byte)SymbolType.STT_FUNC or (byte)SymbolType.STT_NOTYPE;
        private static string DescribeAddress(Context context, uint address) => DescribeAddress(address, FindLabel(context, address & ~1U));
        private static string DescribeAddress(uint address, string? name) => name == null ? $"0x{address:x}" : $"0x{address:x} <{name}>";
        private static string? FindLabel(Context context, uint address) => Scan(context, address, Floor(context.Symbols, address, 0, context.Symbols.Length));

        // Use a bounded scan after binary search: a malformed symbol table may contain
        // many overlapping ranges. A missing annotation does not affect unwind decoding.
        private static string? Scan(Context context, uint address, int end) => ELFSequence.FindName(CandidateIndices(end), new LabelQuery(context, address).Name);
        private sealed record LabelQuery(Context Context, uint Address)
        {
            internal string? Name(int index) => Label(Context, Context.Symbols[index], Address);
        }

        private static IEnumerable<int> CandidateIndices(int end) => CandidateIndices(end, Math.Min(4096, end));
        private static IEnumerable<int> CandidateIndices(int end, int count) => Enumerable.Range(end - count, count).Reverse();
        private static int Floor(SymbolEntry[] entries, uint address, int low, int high) => low == high ? low : FloorStep(entries, address, low, high, Middle(low, high));
        private static int Middle(int low, int high) => low + (high - low) / 2;
        private static int FloorStep(SymbolEntry[] entries, uint address, int low, int high, int mid) =>
            entries[mid].Address <= address ? Floor(entries, address, mid + 1, high) : Floor(entries, address, low, mid);
        private static string? Label(Context context, SymbolEntry entry, uint address) => Contains(entry, address) ? Label(context, entry, address - entry.Address) : null;
        private static bool Contains(SymbolEntry entry, uint address) => address - entry.Address < Math.Max(entry.Symbol.StSize, 1);
        private static string? Label(Context context, SymbolEntry entry, ulong delta) => Label(ELFSymbolNameResolver.GetSymbolName(context.Parser, entry.Symbol, entry.Type, entry.Index), delta);
        private static string? Label(string name, ulong delta) => name.Length == 0 || name.StartsWith('$') ? null : LabelWithOffset(name, delta);
        private static string LabelWithOffset(string name, ulong delta) => delta == 0 ? name : $"{name}+0x{delta:x}";
    }
}
