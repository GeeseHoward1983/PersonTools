using PersonalTools.ELFAnalyzer.Core;
using PersonalTools.ELFAnalyzer.Models;
using System.Globalization;

namespace PersonalTools.ELFAnalyzer.Presentation
{
    internal static class ELFProgramPresentation
    {
        private static readonly string[] MappingHeaders = [" Section to Segment mapping:", "  段节..."];

        internal static List<ProgramHeaderInfo> GetProgramHeaderInfoList(ELFParser parser) =>
            FormatPrograms(parser.ProgramHeaders ?? [], parser);

        private static List<ProgramHeaderInfo> FormatPrograms(List<ELFProgramHeader> headers, ELFParser parser) =>
            headers.ConvertAll(new ProgramFormatter(parser).Format);

        private sealed record ProgramFormatter(ELFParser Parser)
        {
            private string Type(ELFProgramHeader header) => ELFProgramHeaderInfo.GetProgramHeaderType(header.p_type, Parser.Header.E_machine);
            internal ProgramHeaderInfo Format(ELFProgramHeader header) =>
                CreateProgramInfo(header, Parser.Is64Bit, Type(header)) with
                { NumericFileSize = header.p_filesz, NumericMemSize = header.p_memsz, NumericAlign = header.p_align };
        }

        private static ProgramHeaderInfo CreateProgramInfo(ELFProgramHeader header, bool wide, string type) =>
            new(type, Address(header.p_offset, wide), Address(header.p_vaddr, wide),
                Address(header.p_paddr, wide), Size(header.p_filesz), Size(header.p_memsz), Flags(header), Alignment(header));

        private static string Address(ulong value, bool wide) => ELFValueFormatting.Address(value, wide);
        private static string Size(ulong value) => ELFValueFormatting.Number(value);
        private static string Flags(ELFProgramHeader header) => ELFProgramHeaderInfo.GetProgramHeaderFlags(header.p_flags);
        private static string Alignment(ELFProgramHeader header) => $"0x{header.p_align:x}";

        internal static string GetSectionToSegmentMappingInfo(ELFParser parser)
        {
            return FormatMappings(ELFSegmentMapper.Map(parser));
        }

        private static string FormatMappings(ELFSegmentMappingResult result)
        {
            return string.Join(Environment.NewLine, MappingHeaders.Concat(result.Mappings.Select(FormatMapping))
                .Concat(GetMappingNotice(result)).Append(string.Empty));
        }

        private static string FormatMapping(ELFSegmentMappingData mapping)
        {
            return string.Format(CultureInfo.InvariantCulture, "   {0:D2}     {1}", mapping.SegmentIndex,
                string.Join(" ", mapping.SectionNames));
        }

        private static IEnumerable<string> GetMappingNotice(ELFSegmentMappingResult result)
        {
            if (result.IsTruncated) yield return "  ...(映射计算量超出上限，其余段已省略)";
        }
    }
}
