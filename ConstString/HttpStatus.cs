using PersonalTools.Utils;

namespace PersonalTools.ConstString
{
    internal static class HttpStatus
    {
        internal static IReadOnlyDictionary<long, string> HttpStatusMap { get; } =
            LocalizedCodeCatalog.LoadNumeric(nameof(HttpStatus), GlobalState.CurrentLanguageType);
    }
}
