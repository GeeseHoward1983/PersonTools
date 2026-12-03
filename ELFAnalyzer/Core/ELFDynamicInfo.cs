using PersonalTools.Enums;

namespace PersonalTools.ELFAnalyzer.Core
{
    internal static class ELFDynamicInfo
    {
        private static readonly DynamicFlags[] s_flags = Enum.GetValues<DynamicFlags>();
        private static readonly DynamicFlags1[] s_flags1 = Enum.GetValues<DynamicFlags1>();

        public static string GetDynamicTagDescription(ulong tag) => ELFParserUtils.GetTypeName(typeof(DynamicTag), tag, "");
        public static string GetDynamicFlagDescription(uint flags) => string.Join(", ", Descriptions(flags));
        public static string GetDynamicFlag1Description(uint flags) => string.Join(", ", Descriptions1(flags));
        private static IEnumerable<string> Descriptions(uint flags) => Match(flags).Select(Name);
        private static IEnumerable<string> Descriptions1(uint flags) => Match1(flags).Select(Name1);
        private static IEnumerable<DynamicFlags> Match(uint flags) => s_flags.Where(new FlagFilter(flags).Matches);
        private static IEnumerable<DynamicFlags1> Match1(uint flags) => s_flags1.Where(new FlagFilter(flags).Matches);
        private readonly record struct FlagFilter(uint Flags)
        {
            internal bool Matches(DynamicFlags mask) => Includes((uint)mask);
            internal bool Matches(DynamicFlags1 mask) => Includes((uint)mask);
            private bool Includes(uint mask) => (Flags & mask) != 0;
        }
        private static string Name(DynamicFlags flag) => flag.ToString()[3..];
        private static string Name1(DynamicFlags1 flag) => flag.ToString()[5..];
    }
}
