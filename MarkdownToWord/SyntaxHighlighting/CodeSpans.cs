using TextMateSharp.Grammars;

namespace PersonalTools.MarkdownToWord.SyntaxHighlighting;

internal readonly record struct CodeSpan(string Text, string? Color);

internal sealed class CodeSpans(string source)
{
    private readonly List<CodeSpan> spans = [];
    private int next;

    public IReadOnlyList<CodeSpan> From(IEnumerable<IToken> tokens)
    {
        AddTokens(tokens);
        return Finish();
    }

    private void AddTokens(IEnumerable<IToken> tokens)
    {
        foreach (IToken token in tokens) AddToken(token);
    }

    private List<CodeSpan> Finish()
    {
        AddUntil(source.Length, null);
        return spans;
    }

    private void AddToken(IToken token)
    {
        AddUntil(token.StartIndex, null);
        AddTokenRange(token);
    }

    private void AddTokenRange(IToken token) => AddUntil(token.EndIndex, SyntaxPalette.For(token.Scopes));

    private void AddUntil(int end, string? color) => AddRange(Math.Min(end, source.Length), color);

    private void AddRange(int end, string? color)
    {
        if (end > next) next = Append(end, color);
    }

    private int Append(int end, string? color)
    {
        spans.Add(Slice(end, color));
        return end;
    }

    private CodeSpan Slice(int end, string? color) => new(source[next..end], color);
}
