using PersonalTools.Utils;

namespace PersonalTools.ConstString
{
    internal static class SqlServerErrors
    {
        internal static IReadOnlyDictionary<long, string> SqlServerErrorsMap { get; } =
            LocalizedCodeCatalog.LoadNumeric(nameof(SqlServerErrors), GlobalState.CurrentLanguageType);
    }
}
