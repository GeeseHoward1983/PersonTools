using PersonalTools.Enums;
using PersonalTools.ConstString;

namespace PersonalTools.ELFAnalyzer.Core
{
    internal static class ELFDynamicInfo
    {
        private static readonly DynamicFlags[] s_flags = Enum.GetValues<DynamicFlags>();
        private static readonly DynamicFlags1[] s_flags1 = Enum.GetValues<DynamicFlags1>();

        internal static string GetDynamicTagDescription(ulong tag, ushort machine) =>
            ELFLabels.ProcessorSpecific(tag) && !ELFLabels.Mips((EMachine)machine)
                ? ELFLabels.Dynamic(tag, (EMachine)machine) : GetDynamicTagDescription(tag);

        public static string GetDynamicTagDescription(ulong tag) => ELFLabels.RelativeTag(tag) ?? ELFParserUtils.GetTypeName(typeof(DynamicTag), tag, "");
        private static readonly ulong KnownFlags = s_flags.Aggregate(0UL, IncludeFlag);
        private static readonly ulong KnownFlags1 = s_flags1.Aggregate(0UL, IncludeFlag1);
        private static ulong IncludeFlag(ulong mask, DynamicFlags flag) => mask | (uint)flag;
        private static ulong IncludeFlag1(ulong mask, DynamicFlags1 flag) => mask | (uint)flag;

        public static string GetDynamicFlagDescription(uint flags) => GetDynamicFlagDescription((ulong)flags);
        public static string GetDynamicFlag1Description(uint flags) => GetDynamicFlag1Description((ulong)flags);
        public static string GetDynamicFlagDescription(ulong flags) => Format(Descriptions((uint)flags), flags & ~KnownFlags);
        public static string GetDynamicFlag1Description(ulong flags) => Format(Descriptions1((uint)flags), flags & ~KnownFlags1);
        private static string Format(IEnumerable<string> names, ulong unknown) => string.Join(", ", WithUnknown(names, unknown));
        private static IEnumerable<string> WithUnknown(IEnumerable<string> names, ulong unknown) =>
            unknown == 0 ? names : names.Append($"0x{unknown:X}");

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
