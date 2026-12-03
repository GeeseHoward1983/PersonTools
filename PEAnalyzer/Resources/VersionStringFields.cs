using PersonalTools.PEAnalyzer.Models;
using System.Diagnostics.CodeAnalysis;

namespace PersonalTools.PEAnalyzer.Resources;

/// <summary>Maps VERSIONINFO string keys to the corresponding display model properties.</summary>
internal static class VersionStringFields
{
    private static readonly Dictionary<string, Action<PEAdditionalInfo, string>> Setters = BuildSetters();

    private static Dictionary<string, Action<PEAdditionalInfo, string>> BuildSetters()
        => EnumerateFields().ToDictionary(FieldName, FieldSetter, StringComparer.OrdinalIgnoreCase);

    private static IEnumerable<(string Key, Action<PEAdditionalInfo, string> Set)> EnumerateFields()
        => ProductFields().Concat(FileFields()).Concat(LegalFields());

    private static string FieldName((string Key, Action<PEAdditionalInfo, string> Set) field) => field.Key;
    private static Action<PEAdditionalInfo, string> FieldSetter((string Key, Action<PEAdditionalInfo, string> Set) field) => field.Set;

    private static (string Key, Action<PEAdditionalInfo, string> Set)[] ProductFields() =>
    [
        ("CompanyName", SetCompanyName),
        ("ProductName", SetProductName),
        ("ProductVersion", SetProductVersion),
    ];

    private static void SetCompanyName(PEAdditionalInfo info, string value) => info.CompanyName = value;
    private static void SetProductName(PEAdditionalInfo info, string value) => info.ProductName = value;
    private static void SetProductVersion(PEAdditionalInfo info, string value) => info.ProductVersion = value;

    private static (string Key, Action<PEAdditionalInfo, string> Set)[] FileFields() =>
    [
        ("FileDescription", SetFileDescription),
        ("FileVersion", SetFileVersion),
        ("OriginalFilename", SetOriginalFileName),
        ("InternalName", SetInternalName),
    ];

    private static void SetFileDescription(PEAdditionalInfo info, string value) => info.FileDescription = value;
    private static void SetFileVersion(PEAdditionalInfo info, string value) => info.FileVersion = value;
    private static void SetOriginalFileName(PEAdditionalInfo info, string value) => info.OriginalFileName = value;
    private static void SetInternalName(PEAdditionalInfo info, string value) => info.InternalName = value;

    private static (string Key, Action<PEAdditionalInfo, string> Set)[] LegalFields() =>
    [
        ("LegalCopyright", SetLegalCopyright),
        ("LegalTrademarks", SetLegalTrademarks),
        ("Copyright", SetCopyright),
    ];

    private static void SetLegalCopyright(PEAdditionalInfo info, string value) => info.LegalCopyright = value;
    private static void SetLegalTrademarks(PEAdditionalInfo info, string value) => info.LegalTrademarks = value;
    private static void SetCopyright(PEAdditionalInfo info, string value) => info.Copyright = value;

    internal static bool TryGetSetter(ReadOnlySpan<char> key, [NotNullWhen(true)] out Action<PEAdditionalInfo, string>? setter)
        => Setters.GetAlternateLookup<ReadOnlySpan<char>>().TryGetValue(key, out setter);
}
