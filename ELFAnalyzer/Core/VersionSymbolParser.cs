using PersonalTools.ELFAnalyzer.Models;
using PersonalTools.Enums;

namespace PersonalTools.ELFAnalyzer.Core
{
    internal static partial class VersionSymbolParser
    {
        internal static void ReadVersionInformation(ELFParser parser)
        {
            ParseVersionSymbolTable(parser);
            ReadVersionNames(parser);
        }

        private static void ReadVersionNames(ELFParser parser)
        {
            ParseVersionDefinitions(parser);
            ParseVersionDependencies(parser);
        }

        internal static IEnumerable<ELFSectionHeader> Sections(ELFParser parser, SectionType type) =>
            ELFSectionLocator.FindByType(parser, type);

        private static ulong? Limit(ELFParser parser, ELFSectionHeader section, DynamicTag addressTag, DynamicTag countTag) =>
            section.sh_info != 0 ? section.sh_info : DynamicLimit(parser, section, addressTag, countTag);

        private static ulong? DynamicLimit(ELFParser parser, ELFSectionHeader section, DynamicTag addressTag, DynamicTag countTag) =>
            ELFDynamicTableReader.FindValue(parser, addressTag) == section.sh_addr ? ELFDynamicTableReader.FindValue(parser, countTag) : null;

        // GNU version chains contain relative offsets. Each step must cover at least the
        // record just read and leave room for the next header in the same section.
        private static int? Next(int start, uint relative, int end, int minimum) =>
            relative >= minimum && CanRead((long)start + relative, minimum, end) ? start + (int)relative : null;

        private static bool CanRead(long offset, int size, int end) => offset >= 0 && offset <= end - size;
        private static int RecordEnd(int offset, uint relative, int end) => relative == 0 ? end : (int)Math.Min(end, (long)offset + relative);

        private static byte[] Strings(ELFParser parser, ELFSectionHeader section) => ELFParserUtils.GetLinkedStringTable(parser, section.sh_link);
        private static string Name(byte[] strings, uint offset) => ELFParserUtils.ExtractStringFromBytes(strings, unchecked((int)offset));
    }
}
