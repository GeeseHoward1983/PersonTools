using System.Collections.Frozen;
using System.Globalization;
using System.IO;
using System.Text;
using PersonalTools.Enums;

namespace PersonalTools.ConstString
{
    internal static class LocalizedCodeCatalog
    {
        private static readonly CatalogReader<long> NumericReader = new(ParseNumber, EqualityComparer<long>.Default);
        private static readonly CatalogReader<string> SqlStateReader = new(ParseSqlState, StringComparer.OrdinalIgnoreCase);

        internal static IReadOnlyDictionary<long, string> LoadNumeric(string catalog, LanguageType language) => NumericReader.Load(catalog, GetLanguageColumn(language));

        internal static IReadOnlyDictionary<string, string> LoadSqlStates(string catalog, LanguageType language) => SqlStateReader.Load(catalog, GetLanguageColumn(language));

        private static StreamReader OpenCatalog(string catalog) => new(OpenResource(catalog), new UTF8Encoding(false, true));

        private static Stream OpenResource(string catalog) => typeof(LocalizedCodeCatalog).Assembly
            .GetManifestResourceStream($"PersonalTools.ConstString.Data.{catalog}.tsv")
            ?? throw new InvalidDataException($"Embedded error code catalog '{catalog}' is missing.");

        private static int GetLanguageColumn(LanguageType language) => language switch
        {
            LanguageType.SimplifiedChinese => 2,
            LanguageType.TraditionalChinese => 3,
            _ => 1
        };

        private static IEnumerable<string[]> ReadDataRows(StreamReader reader) => ReadDataLines(reader).Select(SplitRow);

        private static IEnumerable<string> ReadDataLines(StreamReader reader)
        {
            ValidateHeader(reader.ReadLine());
            return ReadLines(reader);
        }

        private static IEnumerable<string> ReadLines(StreamReader reader)
        {
            while (reader.ReadLine() is string line)
            {
                yield return line;
            }
        }

        private static void ValidateHeader(string? header)
        {
            if (header != "code\ten\tzh-Hans\tzh-Hant\tsymbol (optional)")
            {
                throw new InvalidDataException("Invalid error code catalog header.");
            }
        }

        private static string[] SplitRow(string line) => ValidateCells(line.Split('\t'));

        private static string[] ValidateCells(string[] cells) => IsValidRow(cells)
            ? cells
            : throw new InvalidDataException("An error code row requires a code and three nonempty descriptions, plus an optional symbol.");

        private static bool IsValidRow(string[] cells) => cells.Length is 4 or 5 && !cells.Any(string.IsNullOrWhiteSpace);

        private static long ParseNumber(string code) => long.Parse(code, NumberStyles.None, CultureInfo.InvariantCulture);

        private static string ParseSqlState(string code) => IsSqlState(code)
            ? code
            : throw new InvalidDataException($"Invalid SQLSTATE '{code}'.");

        private static bool IsSqlState(string code) => code.Length == 5 && code.All(IsSqlStateCharacter);

        private static bool IsSqlStateCharacter(char character) => char.IsAsciiDigit(character) || char.IsAsciiLetterUpper(character);

        private sealed class CatalogReader<TKey>(Func<string, TKey> parseKey, IEqualityComparer<TKey> comparer) where TKey : notnull
        {
            internal FrozenDictionary<TKey, string> Load(string catalog, int column) => LoadAndClose(OpenCatalog(catalog), column);

            private FrozenDictionary<TKey, string> LoadAndClose(StreamReader reader, int column)
            {
                using (reader)
                {
                    return LoadRows(reader, column);
                }
            }

            private FrozenDictionary<TKey, string> LoadRows(StreamReader reader, int column) =>
                Freeze(ProjectRows(ReadDataRows(reader), column));

            private FrozenDictionary<TKey, string> Freeze(IEnumerable<KeyValuePair<TKey, string>> rows) =>
                rows.ToDictionary(comparer).ToFrozenDictionary(comparer);

            private IEnumerable<KeyValuePair<TKey, string>> ProjectRows(IEnumerable<string[]> rows, int column) =>
                rows.Select(cells => ParseRow(cells, column));

            private KeyValuePair<TKey, string> ParseRow(string[] cells, int column) => new(parseKey(cells[0]), cells[column]);
        }
    }
}
