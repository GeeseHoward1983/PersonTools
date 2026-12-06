using System.Text.RegularExpressions;
using Markdig.Helpers;
using Markdig.Parsers;
using Markdig.Syntax;
using Markdig.Syntax.Inlines;

namespace PersonalTools.MarkdownToWord;

// Parse only color markup in Markdown text, never inside code spans or fences.
internal sealed partial class MarkdownColorTagParser : InlineParser
{
    public MarkdownColorTagParser() => OpeningCharacters = ['<'];

    public override bool Match(InlineProcessor processor, ref StringSlice slice) =>
        TryMatch(processor, ref slice, slice);

    private static bool TryMatch(InlineProcessor processor, ref StringSlice slice, StringSlice candidate) =>
        HtmlHelper.TryParseHtmlTag(ref candidate, out string? rawTag) &&
        Accept(processor, ref slice, candidate, TagPattern().Match(rawTag));

    private static bool Accept(InlineProcessor processor, ref StringSlice slice, StringSlice next, Match tag) =>
        TrySetInline(processor, tag, slice, next) && Advance(ref slice, next);

    private static bool TrySetInline(InlineProcessor processor, Match tag, StringSlice start, StringSlice next) =>
        tag.Success && SetInline(processor, CreateInline(processor, tag, start, next));

    private static bool SetInline(InlineProcessor processor, HtmlInline inline)
    {
        processor.Inline = inline;
        return true;
    }

    private static bool Advance(ref StringSlice slice, StringSlice next)
    {
        slice = next;
        return true;
    }

    private static HtmlInline CreateInline(InlineProcessor processor, Match tag, StringSlice start, StringSlice next) =>
        CreateInline(ColorTag(tag), Span(processor, start, next));

    private static SourceSpan Span(InlineProcessor processor, StringSlice start, StringSlice next) =>
        new(processor.GetSourcePosition(start.Start), processor.GetSourcePosition(next.Start - 1));

    private static HtmlInline CreateInline(MarkdownColorTag tag, SourceSpan span) => Attach(tag, new HtmlInline(tag.ToHtml()) { Span = span });

    private static HtmlInline Attach(MarkdownColorTag tag, HtmlInline inline)
    {
        tag.Attach(inline);
        return inline;
    }

    private static MarkdownColorTag ColorTag(Match tag) => tag.Groups["end"].Success
        ? new(Name(tag, "end"), true, string.Empty) : new(Name(tag, "tag"), false, Style(tag));

    private static string Style(Match tag) => Name(tag, "attr").ToUpperInvariant() switch
    {
        "STYLE" => MarkdownColorStyle.Filter(tag.Groups["value"].Value),
        "COLOR" => MarkdownColorStyle.Foreground(tag.Groups["value"].Value),
        _ => string.Empty,
    };

    private static string Name(Match tag, string group) => tag.Groups[group].Value;

    [GeneratedRegex("""\A<(?:/(?<end>span|font|mark)|(?<tag>span|font|mark)(?:\s+(?<attr>style|color)\s*=\s*(?:"(?<value>[^"]*)"|'(?<value>[^']*)'|(?<value>[a-z0-9#]+)))?)\s*>\z""",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex TagPattern();
}
