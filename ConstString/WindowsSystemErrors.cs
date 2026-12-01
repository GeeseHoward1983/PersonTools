using PersonalTools.Utils;

namespace PersonalTools.ConstString
{
    internal static class WindowsSystemErrors
    {
        internal static IReadOnlyDictionary<long, string> WindowsSystemErrorsMap { get; } =
            LocalizedCodeCatalog.LoadNumeric(nameof(WindowsSystemErrors), GlobalState.CurrentLanguageType);

        // HRESULT/NTSTATUS values are stored as unsigned 32-bit codes in this catalog.
        internal static long NormalizeSystemCode(long code) => code is >= int.MinValue and < 0 ? unchecked((uint)code) : code;
    }
}
