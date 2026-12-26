using PersonalTools.ELFAnalyzer.Core;
using PersonalTools.ELFAnalyzer.Models;

namespace PersonalTools.ELFAnalyzer.Presentation
{
    internal static class ELFSectionPresentation
    {
        private readonly record struct SectionIdentity(int Index, string Name, string Type);
        private readonly record struct SectionLayout(string Address, string Offset, string Size, string EntrySize, string Alignment);
        private readonly record struct SectionMetadata(string Flags, string Link, string Info);

        internal static List<ELFSectionHeaderInfo> GetSectionHeaderInfoList(ELFParser parser) =>
            ELFSequence.Read(parser.SectionHeaders.Count, new SectionFormatter(parser).Format);

        private sealed record SectionFormatter(ELFParser Parser)
        {
            internal ELFSectionHeaderInfo Format(int index) => CreateAt(Parser, index);
        }

        private static ELFSectionHeaderInfo CreateAt(ELFParser parser, int index) => CreateSectionInfo(parser, parser.SectionHeaders[index], index);

        private static ELFSectionHeaderInfo CreateSectionInfo(ELFParser parser, ELFSectionHeader section, int index)
        {
            return FormatSection(parser, section, index) with
            {
                NumericSize = section.sh_size, NumericEntSize = section.sh_entsize,
                NumericLink = section.sh_link, NumericInfo = section.sh_info, NumericAlign = section.sh_addralign
            };
        }

        private static ELFSectionHeaderInfo FormatSection(ELFParser parser, ELFSectionHeader section, int index) =>
            AssembleSectionInfo(CreateIdentity(parser, section, index),
                CreateLayout(section, parser.Is64Bit), CreateMetadata(section, parser.Header.E_machine));

        private static ELFSectionHeaderInfo AssembleSectionInfo(SectionIdentity identity, SectionLayout layout, SectionMetadata metadata) =>
            new(identity.Index, identity.Name, identity.Type, layout.Address, layout.Offset, layout.Size, layout.EntrySize,
                metadata.Flags, metadata.Link, metadata.Info, layout.Alignment);

        private static SectionIdentity CreateIdentity(ELFParser parser, ELFSectionHeader section, int index)
        {
            return new SectionIdentity(index, ELFSymbolNameResolver.GetSectionName(parser, index),
                ELFSectionHeaderReader.GetSectionType(section.sh_type, parser.Header.E_machine));
        }

        private static SectionLayout CreateLayout(ELFSectionHeader section, bool is64Bit)
        {
            // 地址和偏移保留原有位宽，大小与对齐仍采用原显示格式。
            return new SectionLayout(
                ELFValueFormatting.Address(section.sh_addr, is64Bit),
                ELFValueFormatting.Address(section.sh_offset, is64Bit),
                ELFValueFormatting.Number(section.sh_size),
                ELFValueFormatting.Number(section.sh_entsize),
                $"0x{section.sh_addralign:x}");
        }

        private static SectionMetadata CreateMetadata(ELFSectionHeader section, ushort machine)
        {
            return new SectionMetadata(ELFSectionHeaderReader.GetSectionFlags(section.sh_flags, machine),
                ELFValueFormatting.Number(section.sh_link), ELFValueFormatting.Number(section.sh_info));
        }
    }
}
