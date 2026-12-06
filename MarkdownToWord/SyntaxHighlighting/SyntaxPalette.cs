namespace PersonalTools.MarkdownToWord.SyntaxHighlighting;

internal static class SyntaxPalette
{
    private const string Keyword = "CF222E";
    private const string Literal = "0550AE";
    private const string String = "0A3069";
    private const string Comment = "57606A";
    private const string Type = "6639BA";

    private static readonly (string Scope, string Color)[] Comments = [("comment.", Comment)];
    private static readonly (string Scope, string Color)[] Strings = [("string.", String), ("storage.type.string.", String)];
    private static readonly (string Scope, string Color)[] Values = [("constant.", Literal), ("variable.language.", Literal)];

    private static readonly (string Scope, string Color)[] Symbols =
        [("entity.name.function.", Keyword), ("support.function.", Keyword), ("meta.function-call.generic.python", Keyword)];

    private static readonly (string Scope, string Color)[] Types =
        [("storage.type.built-in.", Type), ("entity.name.type.", Type), ("support.type.", Type)];
    private static readonly (string Scope, string Color)[] Keywords =
        [("keyword.", Keyword), ("storage.", Keyword), ("entity.name.tag.", Keyword)];

    private static readonly (string Scope, string Color)[] Rules = CreateRules();

    private static (string Scope, string Color)[] CreateRules() => [.. TextRules(), .. SymbolRules()];

    private static (string Scope, string Color)[] TextRules() => [.. Comments, .. Strings, .. Values];
    private static (string Scope, string Color)[] SymbolRules() => [.. Symbols, .. Types, .. Keywords];

    public static string? For(IReadOnlyList<string> scopes) => scopes.Reverse().Select(ForScope).FirstOrDefault(HasColor);

    private static bool HasColor(string? color) => color is not null;

    private static string? ForScope(string scope) => FindRule(scope).Color;

    private static (string Scope, string? Color) FindRule(string scope) => Rules.FirstOrDefault(new ScopeMatch(scope).Matches);

    private sealed record ScopeMatch(string Scope)
    {
        public bool Matches((string Scope, string Color) rule) => Scope.StartsWith(rule.Scope, StringComparison.Ordinal);
    }
}
