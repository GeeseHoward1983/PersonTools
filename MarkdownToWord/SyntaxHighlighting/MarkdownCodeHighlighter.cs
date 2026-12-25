using Markdig.Helpers;
using Markdig.Syntax;
using TextMateSharp.Grammars;

namespace PersonalTools.MarkdownToWord.SyntaxHighlighting;

internal sealed class MarkdownCodeHighlighter(IGrammar? grammar)
{
    private const int MaximumLineLength = 8192;
    private static readonly TimeSpan LineBudget = TimeSpan.FromSeconds(1);
    private ITokenizeLineResult? previous;
    private IStateStack? State => previous?.RuleStack;

    public static MarkdownCodeHighlighter For(CodeBlock block) => new(SyntaxGrammars.Resolve((block as FencedCodeBlock)?.Info));

    public IReadOnlyList<CodeSpan> Scan(StringSlice line) => Scan(line.ToString());

    private IReadOnlyList<CodeSpan> Scan(string line) => grammar is not null && line.Length <= MaximumLineLength
        ? Colorize(line, grammar) : PlainLine(line);

    private IReadOnlyList<CodeSpan> PlainLine(string line)
    {
        previous = null;
        return [new(line, null)];
    }

    private IReadOnlyList<CodeSpan> Colorize(string line, IGrammar language) => new CodeSpans(line).From(ReadTokens(language, line));

    private IToken[] ReadTokens(IGrammar language, string line) => (previous = language.TokenizeLine(line, State, LineBudget)).Tokens;
}
