using System.Net;
using System.Text.RegularExpressions;

namespace PersonalTools.MarkdownToWord;

internal static partial class MarkdownColorStyle
{
    public static string Filter(string style) => string.Concat(WebUtility.HtmlDecode(style).Split(';').Select(Declaration));

    public static string Foreground(string color) => Format("color", WebUtility.HtmlDecode(color).Trim());

    private static string Declaration(string declaration) => Parse(declaration.Split(':', 2, StringSplitOptions.TrimEntries));

    private static string Parse(string[] parts) => parts.Length == 2 ? Format(Property(parts[0]), parts[1]) : string.Empty;

    private static string? Property(string name) => name.ToUpperInvariant() switch
    {
        "COLOR" => "color",
        "BACKGROUND" or "BACKGROUND-COLOR" => "background-color",
        _ => null,
    };

    private static string Format(string? property, string value) => property is not null && ColorPattern().IsMatch(value)
        ? $"{property}:{value};" : string.Empty;

    // Leave color interpretation to WebView2; do not allow CSS URLs, escapes or nested functions.
    [GeneratedRegex(@"\A(?:\#[0-9a-f]{3,8}|[a-z]+|(?:rgba?|hsla?|hwb|lab|lch|oklab|oklch|color)\([a-z0-9.,%+/ \t-]+\))\z",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex ColorPattern();
}
