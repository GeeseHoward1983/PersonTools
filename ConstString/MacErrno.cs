using PersonalTools.Utils;

namespace PersonalTools.ConstString
{
    internal static class MacErrno
    {
        internal static IReadOnlyDictionary<long, string> MacErrnoMap { get; } =
            LocalizedCodeCatalog.LoadNumeric(nameof(MacErrno), GlobalState.CurrentLanguageType);
    }
}
