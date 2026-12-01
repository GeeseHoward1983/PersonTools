using System.Globalization;
using PersonalTools.Utils;

namespace PersonalTools.ConstString
{
    internal static class OracleSqlCode
    {
        internal static IReadOnlyDictionary<long, string> OracleSqlCodeMap { get; } =
            LocalizedCodeCatalog.LoadNumeric(nameof(OracleSqlCode), GlobalState.CurrentLanguageType);

        internal static long? ParseOraNumber(string input) => HasOraPrefix(input) ? ParseOraDigits(input.AsSpan(4)) : null;

        private static bool HasOraPrefix(string input) => input.Length == 9 && input.StartsWith("ORA-", StringComparison.OrdinalIgnoreCase);

        private static long? ParseOraDigits(ReadOnlySpan<char> digits) => digits.IndexOfAnyExceptInRange('0', '9') < 0
            ? ParseDecimal(digits)
            : null;

        private static long ParseDecimal(ReadOnlySpan<char> digits) => long.Parse(digits, NumberStyles.None, CultureInfo.InvariantCulture);

        // SQLCODE = +100 is special; other built-in errors use negative ORA numbers.
        internal static long NormalizeSqlCode(long code) => IsNegativeOracleError(code) ? -code : code;

        private static bool IsNegativeOracleError(long code) => code is > long.MinValue and < 0 and not -100;
    }
}
