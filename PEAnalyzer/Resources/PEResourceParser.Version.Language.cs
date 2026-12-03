using PersonalTools.Enums;
using PersonalTools.Utils;
using System.Globalization;
using System.IO;

namespace PersonalTools.PEAnalyzer.Resources;

internal static class PEResourceParserVersionLanguage
{
    private static readonly TranslationLabels Languages = TranslationLabels.Load("languages", NumberStyles.HexNumber);
    private static readonly TranslationLabels CodePages = TranslationLabels.Load("code-pages", NumberStyles.None);

    internal static string GetReadableTranslationInfo(uint languageId, uint codePage)
        => FormatTranslation(languageId, codePage, GlobalState.CurrentLanguageType);

    private static string FormatTranslation(uint languageId, uint codePage, LanguageType language)
        => $"{Languages.Describe(languageId, language, "{0} (0x{1:X4})")}, {CodePages.Describe(codePage, language, "{0} ({1})")}";
}

/// <summary>Lookup for one embedded TSV catalog: ID, English, simplified Chinese, traditional Chinese.</summary>
internal sealed class TranslationLabels(Dictionary<uint, TranslationLabel> labels, TranslationLabel unknown)
{
    internal static TranslationLabels Load(string catalog, NumberStyles idStyle)
        => ReadCatalog(ReadLines(catalog), idStyle);

    private static string[] ReadLines(string catalog)
        => ReadText(new StreamReader(OpenCatalog(catalog))).Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

    private static string ReadText(StreamReader reader)
    {
        using (reader) return reader.ReadToEnd();
    }

    private static Stream OpenCatalog(string catalog)
        => typeof(TranslationLabels).Assembly.GetManifestResourceStream($"PersonalTools.PEAnalyzer.Data.{catalog}.tsv")
            ?? throw new InvalidOperationException($"Missing PE translation catalog: {catalog}");

    // First line: column headings. Second line: fallback label for an unknown ID.
    private static TranslationLabels ReadCatalog(string[] lines, NumberStyles idStyle)
        => new(ReadLabels(lines.Skip(2), idStyle), ParseLabel(SplitRow(lines[1])));

    private static Dictionary<uint, TranslationLabel> ReadLabels(IEnumerable<string> lines, NumberStyles idStyle)
        => lines.Select(SplitRow).ToDictionary(RowId(idStyle), ParseLabel);

    private static string[] SplitRow(string line) => line.Split('\t');

    private static Func<string[], uint> RowId(NumberStyles style) => row => ParseId(row[0], style);

    private static uint ParseId(string id, NumberStyles style) => uint.Parse(id, style, CultureInfo.InvariantCulture);

    private static TranslationLabel ParseLabel(string[] row) => new(row[1], row[2], row[3]);

    internal string Describe(uint id, LanguageType language, string format)
        => labels.TryGetValue(id, out var label)
            ? string.Format(CultureInfo.InvariantCulture, format, label.Get(language), id)
            : string.Format(CultureInfo.InvariantCulture, unknown.Get(language), id);
}

internal readonly record struct TranslationLabel(string English, string SimplifiedChinese, string TraditionalChinese)
{
    internal string Get(LanguageType language) => language switch
    {
        LanguageType.SimplifiedChinese => SimplifiedChinese,
        LanguageType.TraditionalChinese => TraditionalChinese,
        _ => English,
    };
}
