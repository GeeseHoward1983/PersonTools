using AngleSharp.Css.Dom;
using AngleSharp.Css.Parser;
using AngleSharp.Css.Values;

namespace PersonalTools.MarkdownToWord.Docx;

internal sealed class DocxColorScope(DocxRunStyle initial)
{
    private readonly Stack<(string Tag, DocxRunStyle Style)> stack = new();

    public bool IsBase => stack.Count == 0;
    public DocxRunStyle Style => stack.TryPeek(out var frame) ? frame.Style : initial;

    public void Apply(MarkdownColorTag tag)
    {
        if (tag.IsClosing) Close(tag.Name);
        else Open(tag);
    }

    private void Close(string tag)
    {
        if (stack.TryPeek(out var frame) && StringComparer.OrdinalIgnoreCase.Equals(frame.Tag, tag)) stack.Pop();
    }

    private void Open(MarkdownColorTag tag) => stack.Push((tag.Name, Format(tag)));

    private DocxRunStyle Format(MarkdownColorTag tag) => DocxInlineColors.Apply(MarkStyle(tag), Declarations(tag.Css));

    private DocxRunStyle MarkStyle(MarkdownColorTag tag) => tag.IsMark ? Style.AsHighlight() : Style;

    private static ICssStyleDeclaration? Declarations(string css) => css.Length == 0 ? null : new CssParser().ParseDeclaration(css);
}

internal static class DocxInlineColors
{
    public static DocxRunStyle Apply(DocxRunStyle style, ICssStyleDeclaration? declarations) => declarations is null
        ? style : ColorText(ColorBackground(style, declarations), declarations);

    private static DocxRunStyle ColorBackground(DocxRunStyle style, ICssStyleDeclaration declarations) =>
        style.WithBackground(Resolve(Find(declarations, "background-color"), Backdrop(style)));

    private static DocxRunStyle ColorText(DocxRunStyle style, ICssStyleDeclaration declarations) =>
        style.WithForeground(Resolve(Find(declarations, "color"), Backdrop(style)));

    private static string Backdrop(DocxRunStyle style) => style.Background ?? MarkdownPalette.Canvas;

    private static CssColorValue? Find(ICssStyleDeclaration declarations, string property) =>
        declarations.GetProperty(property)?.RawValue as CssColorValue?;

    private static string? Resolve(CssColorValue? source, string background) => source is { A: > 0 } color
        ? Flatten(color, background) : null;

    private static string Flatten(CssColorValue color, string background) => color.A == 255
        ? Hex(color.R, color.G, color.B) : Blend(color, CssColorValue.FromHex(background));

    private static string Blend(CssColorValue color, CssColorValue background) => Hex(
        Channel(color.R, background.R, color.A), Channel(color.G, background.G, color.A), Channel(color.B, background.B, color.A));

    private static byte Channel(byte color, byte background, byte alpha) => (byte)((color * alpha + background * (255 - alpha) + 127) / 255);

    private static string Hex(byte red, byte green, byte blue) => $"{red:X2}{green:X2}{blue:X2}";
}
