using Markdig.Syntax.Inlines;

namespace PersonalTools.MarkdownToWord;

// The same allowlisted tag supplies the browser markup and the metadata used by Word.
internal sealed record MarkdownColorTag(string Name, bool IsClosing, string Css)
{
    private static readonly object Key = new();

    public bool IsMark => Name.Equals("mark", StringComparison.OrdinalIgnoreCase);

    public string ToHtml() => IsClosing ? $"</{Name}>" : OpenTag();

    private string OpenTag() => Css.Length == 0 ? $"<{Name}>" : $"<{Name} style=\"{Css}\">";

    public void Attach(Inline inline) => inline.SetData(Key, this);

    public static MarkdownColorTag? For(Inline inline) => inline.GetData(Key) as MarkdownColorTag;
}
