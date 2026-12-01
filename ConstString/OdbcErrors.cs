using PersonalTools.Utils;

namespace PersonalTools.ConstString
{
    internal static class OdbcErrors
    {
        internal static IReadOnlyDictionary<string, string> OdbcErrorsMap { get; } =
            LocalizedCodeCatalog.LoadSqlStates(nameof(OdbcErrors), GlobalState.CurrentLanguageType);
    }
}
