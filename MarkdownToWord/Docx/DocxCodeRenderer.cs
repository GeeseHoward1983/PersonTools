using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Wordprocessing;
using Markdig.Syntax;
using PersonalTools.MarkdownToWord.SyntaxHighlighting;

namespace PersonalTools.MarkdownToWord.Docx;

internal sealed class DocxCodeRenderer(Paragraph paragraph, DocxRunStyle style, MarkdownCodeHighlighter highlighter)
{
    public static void Render(CodeBlock code, OpenXmlElement container, DocxRunStyle bodyStyle) =>
        Create(code, container, bodyStyle.AsCode()).Write(code);

    private static DocxCodeRenderer Create(CodeBlock code, OpenXmlElement container, DocxRunStyle style) =>
        new(container.AppendChild(new Paragraph(Properties())), style, MarkdownCodeHighlighter.For(code));

    private static ParagraphProperties Properties() => new(new Shading { Val = ShadingPatternValues.Clear, Color = "auto", Fill = MarkdownPalette.CodeBlock },
        new SpacingBetweenLines { Before = "60", After = "60" }, WordElements.NoFirstLine());

    private void Write(CodeBlock code)
    {
        for (int i = 0; i < code.Lines.Count; i++) WriteLine(code, i);
    }

    private void WriteLine(CodeBlock code, int index)
    {
        AddBreak(index);
        WriteSpans(Scan(code, index));
    }

    private IReadOnlyList<CodeSpan> Scan(CodeBlock code, int index) => highlighter.Scan(code.Lines.Lines[index].Slice);

    private void AddBreak(int index)
    {
        if (index != 0) paragraph.Append(WordElements.LineBreak());
    }

    private void WriteSpans(IEnumerable<CodeSpan> spans)
    {
        foreach (CodeSpan span in spans) WriteSpan(span);
    }

    private void WriteSpan(CodeSpan span) => DocxInlineRenderer.AppendText(paragraph, span.Text, style.WithForeground(span.Color ?? MarkdownPalette.Text));
}
