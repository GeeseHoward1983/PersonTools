using PersonalTools.ELFAnalyzer.Core;
using PersonalTools.ELFAnalyzer.Models;
using PersonalTools.Enums;

namespace PersonalTools.ELFAnalyzer.Presentation
{
    internal static class ELFDynamicPresentation
    {
        internal static List<ELFDynamicSectionInfo> GetDynamicSectionInfoList(ELFParser parser)
        {
            return Rows(parser).ToList();
        }

        private static IEnumerable<ELFDynamicSectionInfo> Rows(ELFParser parser) => ELFDynamicTableReader.GetEntries(parser).Select(new RowFormatter(parser).Format);

        private sealed record RowFormatter(ELFParser Parser)
        {
            internal ELFDynamicSectionInfo Format(ELFDynamic entry) => CreateDynamicInfo(Parser, entry);
        }

        private static ELFDynamicSectionInfo CreateDynamicInfo(ELFParser parser, ELFDynamic entry)
        {
            return new ELFDynamicSectionInfo
            {
                Tag = ELFValueFormatting.DynamicTagValue(entry.d_tag, parser.Is64Bit),
                Type = ELFDynamicInfo.GetDynamicTagDescription((ulong)entry.d_tag),
                Value = GetValue(parser, entry)
            };
        }

        private static string GetValue(ELFParser parser, ELFDynamic entry)
        {
            return IsTextTag(entry.d_tag) ? GetStringValue(parser, entry) : FormatNumericValue(entry.d_tag, entry.d_val);
        }

        private static bool IsTextTag(long tag) => tag is (long)DynamicTag.DT_NEEDED or (long)DynamicTag.DT_SONAME or (long)DynamicTag.DT_RPATH or (long)DynamicTag.DT_RUNPATH;

        private static string FormatNumericValue(long tag, ulong value) => tag switch
            {
                (long)DynamicTag.DT_FLAGS => Flags(value),
                (long)DynamicTag.DT_FLAGS_1 => Flags1(value),
                (long)DynamicTag.DT_PLTREL => ELFDynamicInfo.GetDynamicTagDescription(value),
                _ => $"0x{value:x}"
            };

        private static string Flags(ulong value) => ELFDynamicInfo.GetDynamicFlagDescription((uint)value);
        private static string Flags1(ulong value) => ELFDynamicInfo.GetDynamicFlag1Description((uint)value);

        private static string GetStringValue(ELFParser parser, ELFDynamic entry)
        {
            return FormatStringValue(ELFDynamicTableReader.ReadString(parser, entry.d_val), entry.d_val);
        }

        private static string FormatStringValue(ELFDynamicStringData value, ulong offset)
        {
            return value.HasTable ? StringOrOffset(value.Value, offset) : string.Empty;
        }

        private static string StringOrOffset(string value, ulong offset) => string.IsNullOrEmpty(value) ? $"0x{offset:x}" : value;
    }
}
