using Markdig;
using Markdig.Renderers;
using Markdig.Renderers.Html;
using Markdig.Syntax;

namespace PersonalTools.MarkdownToWord.SyntaxHighlighting;

internal sealed class HtmlSyntaxExtension : IMarkdownExtension
{
    public void Setup(MarkdownPipelineBuilder pipeline) { }

    public void Setup(MarkdownPipeline pipeline, IMarkdownRenderer renderer)
    {
        if (renderer is HtmlRenderer html) html.ObjectRenderers.InsertBefore<CodeBlockRenderer>(new HighlightedCodeRenderer());
    }

    private sealed class HighlightedCodeRenderer : CodeBlockRenderer
    {
        protected override void Write(HtmlRenderer renderer, CodeBlock code)
        {
            if (renderer.EnableHtmlForBlock && code is FencedCodeBlock) WriteFence(renderer, code);
            else base.Write(renderer, code);
        }

        private static void WriteFence(HtmlRenderer renderer, CodeBlock code) => WriteBody(Open(renderer, code), code);

        private static void WriteBody(HtmlRenderer renderer, CodeBlock code)
        {
            WriteLines(renderer, code);
            Close(renderer);
        }

        private static HtmlRenderer Open(HtmlRenderer renderer, CodeBlock code) =>
            renderer.EnsureLine().Write("<pre><code").WriteAttributes(code).Write('>');

        private static void Close(HtmlRenderer renderer) => renderer.WriteLine("</code></pre>");

        private static void WriteLines(HtmlRenderer renderer, CodeBlock code) => WriteLines(renderer, code, MarkdownCodeHighlighter.For(code));

        private static void WriteLines(HtmlRenderer renderer, CodeBlock code, MarkdownCodeHighlighter highlighter)
        {
            for (int i = 0; i < code.Lines.Count; i++) WriteLine(renderer, Scan(code, highlighter, i));
        }

        private static IReadOnlyList<CodeSpan> Scan(CodeBlock code, MarkdownCodeHighlighter highlighter, int index) =>
            highlighter.Scan(code.Lines.Lines[index].Slice);

        private static void WriteLine(HtmlRenderer renderer, IReadOnlyList<CodeSpan> spans)
        {
            WriteSpans(renderer, spans);
            renderer.WriteLine();
        }

        private static void WriteSpans(HtmlRenderer renderer, IReadOnlyList<CodeSpan> spans)
        {
            foreach (CodeSpan span in spans) WriteSpan(renderer, span);
        }

        private static void WriteSpan(HtmlRenderer renderer, CodeSpan span)
        {
            if (span.Color is { } color) WriteColored(renderer, span.Text, color);
            else renderer.WriteEscape(span.Text);
        }

        private static void WriteColored(HtmlRenderer renderer, string text, string color) =>
            renderer.Write($"<span style=\"color:#{color}\">").WriteEscape(text).Write("</span>");
    }
}
