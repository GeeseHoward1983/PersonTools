using PersonalTools.Utils;

namespace PersonalTools.ConstString
{
    internal static class MySqlErrors
    {
        internal static IReadOnlyDictionary<long, string> MySqlErrorsMap { get; } =
            LocalizedCodeCatalog.LoadNumeric(nameof(MySqlErrors), GlobalState.CurrentLanguageType);
    }
}
