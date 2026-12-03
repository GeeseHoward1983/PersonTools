
using PersonalTools.ELFAnalyzer.Models;
using PersonalTools.Enums;

namespace PersonalTools.ELFAnalyzer.Core
{
    internal static class ELFSectionLocator
    {
        internal static int FindIndex(ELFParser parser, Func<int, bool> matches)
        {
            return Enumerable.Range(0, parser.SectionHeaders?.Count ?? 0).FirstOrDefault(matches, -1);
        }

        internal static IEnumerable<ELFSectionHeader> FindByType(ELFParser parser, SectionType type) => parser.SectionHeaders.Where(new SectionFilter(type).Matches);

        private readonly record struct SectionFilter(SectionType Type)
        {
            internal bool Matches(ELFSectionHeader section) => section.sh_type == (uint)Type;
        }

        internal static int FindByName(ELFParser parser, string name)
        {
            return FindIndex(parser, new NamedSection(parser, name).Matches);
        }
        private sealed record NamedSection(ELFParser Parser, string Name)
        {
            internal bool Matches(int index) => NameMatches(Parser, index, Name);
        }

        internal static bool NameMatches(ELFParser parser, int index, string name) => ELFSymbolNameResolver.GetSectionName(parser, index) == name;
    }
}
