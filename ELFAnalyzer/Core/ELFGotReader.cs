using PersonalTools.ELFAnalyzer.Models;

namespace PersonalTools.ELFAnalyzer.Core
{
    internal static class ELFGotReader
    {
        private const int MaxGotEntries = 2_000_000;
        private sealed record GotContext(ELFParser Parser, ELFSectionHeader Section, string Name,
            TargetFilter Relocations)
        {
            internal ELFGotEntryData Read(int index) => ReadEntry(this, index);
        }
        private readonly record struct GotSlot(ulong Address, long FileOffset);

        internal static List<ELFGotEntryData> ReadSection(ELFParser parser, string name)
        {
            return ReadSection(parser, name, ELFSectionLocator.FindByName(parser, name));
        }

        private static List<ELFGotEntryData> ReadSection(ELFParser parser, string name, int index) => index < 0 ? [] :
            ReadEntries(new GotContext(parser, parser.SectionHeaders[index], name, new TargetFilter(parser, index)));

        // 两个 GOT 共用每文件一份地址索引。REL 优先于 RELA，重复槽保留最后一个符合目标节的记录。
        internal static ILookup<ulong, ELFRelocationReference> BuildIndex(ELFParser parser) =>
            OrderedSections(parser).SelectMany(References).ToLookup(Offset);

        private static IEnumerable<ELFRelocationSectionData> OrderedSections(ELFParser parser) =>
            ELFRelocationReader.ReadAll(parser).OrderBy(RelOrder(parser));

        private static Func<ELFRelocationSectionData, bool> RelOrder(ELFParser parser) => section => IsRel(parser, section);

        private static bool IsRel(ELFParser parser, ELFRelocationSectionData section) =>
            parser.SectionHeaders[section.Index].sh_type == (uint)Enums.SectionType.SHT_REL;

        private sealed record TargetFilter(ELFParser Parser, int Index)
        {
            internal ELFRelocationReference? Find(ulong address) => LastMatch(Parser.RelocationIndex[address]);
            private ELFRelocationReference? LastMatch(IEnumerable<ELFRelocationReference> entries) =>
                AsNullable(entries.LastOrDefault(Matches));
            private static ELFRelocationReference? AsNullable(ELFRelocationReference entry) => entry.Section == null ? null : entry;
            private bool Matches(ELFRelocationReference entry) => MatchesSection(entry.Section);
            private bool MatchesSection(ELFRelocationSectionData section) =>
                section.Index < Parser.SectionHeaders.Count && MatchesTarget(section.Target);
            private bool MatchesTarget(uint target) => target == Index || (target == 0 && !IsRelocatable(Parser));
        }

        private static bool IsRelocatable(ELFParser parser) => parser.Header.E_type == (ushort)Enums.ELFType.ET_REL;
        private static ulong Offset(ELFRelocationReference relocation) => relocation.Entry.Offset;

        private static IEnumerable<ELFRelocationReference> References(ELFRelocationSectionData section) =>
            section.Entries.Select(new ReferencesForSection(section).Create);

        private sealed record ReferencesForSection(ELFRelocationSectionData Section)
        {
            internal ELFRelocationReference Create(ELFRelocationEntryData entry) => new(entry, Section);
        }

        private static List<ELFGotEntryData> ReadEntries(GotContext context)
        {
            return ELFSequence.Read(GetEntryCount(context), context.Read);
        }

        private static int GetPointerSize(ELFParser parser) => parser.Is64Bit ? 8 : 4;

        private static int GetEntryCount(GotContext context)
        {
            // 槽宽按指针大小，声明数量、实际可读数量及硬上限共同约束；忽略 sh_entsize。
            return (int)Math.Min(Math.Min(context.Section.sh_size / (ulong)GetPointerSize(context.Parser),
                GetReadableBytes(context) / (ulong)GetPointerSize(context.Parser)), MaxGotEntries);
        }

        private static ulong GetReadableBytes(GotContext context)
        {
            return context.Section.sh_offset >= (ulong)context.Parser.FileData.Length
                ? 0 : (ulong)context.Parser.FileData.Length - context.Section.sh_offset;
        }

        private static GotSlot GetSlot(GotContext context, int index)
        {
            return new GotSlot(context.Section.sh_addr + (ulong)((long)index * GetPointerSize(context.Parser)),
                (long)context.Section.sh_offset + (long)index * GetPointerSize(context.Parser));
        }

        private static ELFGotEntryData ReadEntry(GotContext context, int index)
        {
            return ReadEntry(context, index, GetSlot(context, index));
        }

        private static ELFGotEntryData ReadEntry(GotContext context, int index, GotSlot slot)
        {
            return CreateEntry(context, index, slot, context.Relocations.Find(RelocationKey(context, slot)));
        }

        private static ulong RelocationKey(GotContext context, GotSlot slot) =>
            IsRelocatable(context.Parser) ? slot.Address - context.Section.sh_addr : slot.Address;

        private static ELFGotEntryData CreateEntry(GotContext context, int index, GotSlot slot, ELFRelocationReference? relocation)
        {
            return new ELFGotEntryData(index, slot.Address, ReadValue(context.Parser, slot.FileOffset),
                relocation == null && context.Name == ".got.plt" && index < 3, relocation);
        }

        private static ulong? ReadValue(ELFParser parser, long fileOffset)
        {
            return fileOffset >= 0 && fileOffset <= parser.FileData.Length - GetPointerSize(parser)
                ? ReadValueAtOffset(parser, (int)fileOffset) : null;
        }

        private static ulong ReadValueAtOffset(ELFParser parser, int offset)
        {
            return parser.Is64Bit ? ELFParserUtils.ReadUInt64(parser.FileData, offset, parser.Header.IsLittleEndian())
                : ELFParserUtils.ReadUInt32(parser.FileData, offset, parser.Header.IsLittleEndian());
        }
    }
}
