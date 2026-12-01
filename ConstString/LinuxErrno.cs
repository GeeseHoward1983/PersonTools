using PersonalTools.Utils;

namespace PersonalTools.ConstString
{
    internal static class LinuxErrno
    {
        internal static IReadOnlyDictionary<long, string> LinuxErrnoMap { get; } =
            LocalizedCodeCatalog.LoadNumeric(nameof(LinuxErrno), GlobalState.CurrentLanguageType);
    }
}
