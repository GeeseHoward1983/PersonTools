using TextMateSharp.Grammars;
using TextMateSharp.Registry;

namespace PersonalTools.MarkdownToWord.SyntaxHighlighting;

internal sealed class SyntaxGrammars
{
    [ThreadStatic] private static SyntaxGrammars? current;

    private readonly RegistryOptions options = new(ThemeName.LightPlus);
    private readonly Dictionary<string, IGrammar> grammars = new(StringComparer.OrdinalIgnoreCase);
    private Registry? registry;

    // Each renderer reuses its thread's grammars; tokenizer state belongs to a single code block.
    public static IGrammar? Resolve(string? language) => string.IsNullOrWhiteSpace(language) ? null : Current.Find(language);

    private static SyntaxGrammars Current => current ??= new();

    private IGrammar? Find(string language) => GetGrammar(SyntaxLanguageAliases.Resolve(language.Trim()));

    private IGrammar? GetGrammar(string language) => grammars.TryGetValue(language, out IGrammar? grammar)
        ? grammar : Cache(language, Load(language));

    private IGrammar? Cache(string language, IGrammar? grammar) => grammar is null ? null : grammars[language] = grammar;

    private IGrammar? Load(string language) => LoadScope(options.GetScopeByLanguageId(FindId(language)));

    private string FindId(string language) => FindLanguage(language)?.Id ?? language;

    private Language? FindLanguage(string language) => Languages.FirstOrDefault(new LanguageName(language).Matches);

    private List<Language> Languages => options.GetAvailableLanguages();

    private sealed record LanguageName(string Text)
    {
        public bool Matches(Language entry) => StringComparer.OrdinalIgnoreCase.Equals(entry.Id, Text)
            || entry.Aliases?.Contains(Text, StringComparer.OrdinalIgnoreCase) == true;
    }

    private IGrammar? LoadScope(string? scope) => scope is null ? null : GetRegistry().LoadGrammar(scope);

    private Registry GetRegistry() => registry ??= new(options);
}
