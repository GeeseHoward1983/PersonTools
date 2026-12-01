using PersonalTools.Utils;

namespace PersonalTools.ConstString
{
    internal static class WindowsStandardErrno
    {
        internal static IReadOnlyDictionary<long, string> WindowsStandardErrnoMap { get; } =
            LocalizedCodeCatalog.LoadNumeric(nameof(WindowsStandardErrno), GlobalState.CurrentLanguageType);
    }
}
