namespace PersonalTools.MarkdownToWord.SyntaxHighlighting;

internal static class SyntaxLanguageAliases
{
    // Each line starts with the canonical TextMate language ID, followed by fence aliases.
    private const string Definitions = """
        python py py3 python3
        csharp c# cs
        cpp c++ h++
        javascript js
        typescript ts
        javascriptreact jsx
        typescriptreact tsx
        shellscript sh shell bash zsh
        powershell ps1 ps
        yaml yml
        rust rs
        x86asm asm assembly nasm masm
        """;

    private static readonly Dictionary<string, string> Aliases = BuildAliases();

    public static string Resolve(string language) => Aliases.GetValueOrDefault(language, language);

    private static Dictionary<string, string> BuildAliases() =>
        AliasPairs().ToDictionary(Key, Value, StringComparer.OrdinalIgnoreCase);

    private static string Key(KeyValuePair<string, string> entry) => entry.Key;
    private static string Value(KeyValuePair<string, string> entry) => entry.Value;

    private static IEnumerable<KeyValuePair<string, string>> AliasPairs() => Definitions.Split('\n').SelectMany(ReadLine);

    private static IEnumerable<KeyValuePair<string, string>> ReadLine(string line) => MapAliases(line.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));

    private static IEnumerable<KeyValuePair<string, string>> MapAliases(string[] words) => words.Length < 2 ? [] : MapAliases(words[0], words.Skip(1));

    private static IEnumerable<KeyValuePair<string, string>> MapAliases(string id, IEnumerable<string> aliases) =>
        aliases.Select(alias => new KeyValuePair<string, string>(alias, id));
}
