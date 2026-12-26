using System.Text.RegularExpressions;
using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Wordprocessing;
using Markdig.Extensions.Abbreviations;
using Markdig.Extensions.Footnotes;
using Markdig.Extensions.Mathematics;
using Markdig.Extensions.TaskLists;
using Markdig.Syntax.Inlines;

namespace PersonalTools.MarkdownToWord.Docx
{
    /// <summary>
    /// 把 Markdig 内联 AST（文本/粗斜/删除线/行内代码/链接/图片/换行）渲染为 OOXML run，
    /// 追加到给定容器（段落或超链接）。每个 run 按 <see cref="DocxRunStyle"/> 套中西文分槽字体。
    /// </summary>
    internal sealed partial class DocxInlineRenderer(OpenXmlElement parent, DocxRunStyle style, DocxRenderContext ctx, int depth)
    {
        private const string CodeFont = "Consolas";

        internal static void RenderInlines(ContainerInline? container, OpenXmlElement parent, DocxRunStyle style, DocxRenderContext ctx) =>
            new DocxInlineRenderer(parent, style, ctx, 0).Render(container);

        internal void Render(IEnumerable<Inline>? nodes)
        {
            CheckInlineDepth(nodes);
            if (nodes != null) RenderChildren(nodes);
        }

        private void CheckInlineDepth(IEnumerable<Inline>? nodes) => DocxLimits.VerifyDepth(depth, nodes as ContainerInline);
        private void RenderChildren(IEnumerable<Inline> nodes) => RenderChildren(nodes, new DocxColorScope(style));

        private void RenderChildren(IEnumerable<Inline> nodes, DocxColorScope colors)
        {
            foreach (var inline in nodes) RenderChild(inline, colors);
        }

        private void RenderChild(Inline inline, DocxColorScope colors)
        {
            if (MarkdownColorTag.For(inline) is { } tag) colors.Apply(tag);
            else WithColors(colors).RenderNode(inline);
        }

        private DocxInlineRenderer WithColors(DocxColorScope colors) => colors.IsBase ? this : new(parent, colors.Style, ctx, depth);

        private void RenderNode(Inline inline)
        {
            switch (inline)
            {
                case LinkInline link: RenderLink(link); break;
                case AutolinkInline auto: RenderAutolink(auto); break;
                case EmphasisInline em: RenderNested(em, parent, ResolveEmphasis(em, style)); break;
                case ContainerInline container: RenderNested(container, parent, style); break;
                default: RenderLeaf(inline); break;
            }
        }

        private void RenderNested(ContainerInline children, OpenXmlElement destination, DocxRunStyle childStyle) =>
            new DocxInlineRenderer(destination, childStyle, ctx, depth + 1).Render(children);

        private void RenderLeaf(Inline inline)
        {
            switch (inline)
            {
                case MathInline math: RenderCode(MathSource(math)); break;
                case CodeInline code: RenderInlineCode(code); break;
                case FootnoteLink note: RenderFootnote(note); break;
                case LineBreakInline { IsHard: true }: parent.Append(WordElements.LineBreak()); break;
                default: AppendText(parent, PlainText(inline), style); break;
            }
        }

        private static string MathSource(MathInline math) => MathSource(math.Content.ToString(), new string(math.Delimiter, math.DelimiterCount));
        private static string MathSource(string content, string delimiter) => delimiter + content + delimiter;

        private void RenderInlineCode(CodeInline code) => AppendText(parent, code.Content, style.AsInlineCode());

        private void RenderCode(string code) => AppendText(parent, code, style.AsCode());

        internal static string? PlainText(Inline inline) => inline switch
        {
            MathInline math => MathSource(math),
            LiteralInline literal => literal.Content.ToString(),
            HtmlEntityInline entity => entity.Transcoded.ToString(),
            AbbreviationInline abbreviation => abbreviation.Abbreviation.Label,
            TaskList task => task.Checked ? "☑ " : "☐ ",
            LineBreakInline => " ",
            HtmlInline => null,
            _ => UnsupportedInline(inline),
        };

        private static string UnsupportedInline(Inline inline) => $"[未支持的行内内容：{inline.GetType().Name}]";

        private void RenderFootnote(FootnoteLink note)
        {
            if (!note.IsBackLink) AppendText(parent, WordElements.Decimal(note.Footnote.Order), style.AsSuperscript());
        }

        private static DocxRunStyle ResolveEmphasis(EmphasisInline emphasis, DocxRunStyle style)
        {
            // Markdig EmphasisExtras：按定界符精确分派，避免把下标/上标/插入/高亮误当删除线/斜体/加粗
            return emphasis.DelimiterChar switch
            {
                '~' => emphasis.DelimiterCount >= 2 ? style.AsStrike() : style.AsSubscript(), // ~~删除线~~ / ~下标~
                '^' => style.AsSuperscript(),   // ^上标^
                '+' => style.AsInserted(),      // ++插入++（以下划线表示）
                '=' => style.AsHighlight(),     // ==高亮==
                _ => StandardEmphasis(emphasis.DelimiterCount, style), // **粗** / *斜*
            };
        }

        private static DocxRunStyle StandardEmphasis(int count, DocxRunStyle style) => count >= 2 ? style.AsBold() : style.AsItalic();

        private void RenderLink(LinkInline link)
        {
            if (link.IsImage) DocxImageEmbedder.AppendInlineImage(parent, link, style, ctx);
            else RenderLinkText(link);
        }

        private void RenderLinkText(LinkInline link) => WithLink(link.Url, (target, format) => RenderNested(link, target, format));

        private void RenderAutolink(AutolinkInline link) => WithLink(AutolinkUrl(link), LinkText(link.Url));
        private static Action<OpenXmlElement, DocxRunStyle> LinkText(string text) => (target, format) => AppendText(target, text, format);

        private static string AutolinkUrl(AutolinkInline link) => link.IsEmail ? "mailto:" + link.Url : link.Url;

        // 相对或不支持的链接退为正文；空链接不输出空 w:hyperlink。
        private void WithLink(string? url, Action<OpenXmlElement, DocxRunStyle> render)
        {
            if (SafeUri(url) is Uri uri) RenderHyperlink(uri, render);
            else render(parent, style);
        }

        private void RenderHyperlink(Uri uri, Action<OpenXmlElement, DocxRunStyle> render)
        {
            RenderIntoLink(new Hyperlink(), uri, render, style.AsHyperlink());
        }

        private void RenderIntoLink(Hyperlink link, Uri uri, Action<OpenXmlElement, DocxRunStyle> render, DocxRunStyle format)
        {
            render(link, format);
            AppendNonEmptyLink(link, uri);
        }

        private void AppendNonEmptyLink(Hyperlink link, Uri uri)
        {
            if (link.HasChildren) AppendHyperlink(link, uri);
        }

        private void AppendHyperlink(Hyperlink link, Uri uri)
        {
            parent.AppendChild(link).Id = ctx.GetOrAddHyperlinkRelationship(uri);
        }

        private static Uri? SafeUri(string? url) => Uri.TryCreate(url, UriKind.Absolute, out Uri? uri) &&
            uri.Scheme is "http" or "https" or "mailto" ? uri : null;

        internal static void AppendText(OpenXmlElement parent, string? text, DocxRunStyle style)
        {
            if (!string.IsNullOrEmpty(text)) parent.Append(TextRun(text, style));
        }

        internal static Run TextRun(string text, DocxRunStyle style) => new(TextElements(text).Prepend(BuildRunProperties(style)));

        // A literal tab inside w:t is not a Word tab. Keep tabs as w:tab, including at either end of a line.
        private static IEnumerable<OpenXmlElement> TextElements(string text) =>
            WithTabs(InvalidXmlChars().Replace(text, string.Empty));

        private static IEnumerable<OpenXmlElement> WithTabs(string text) =>
            text.Contains('\t', StringComparison.Ordinal) ? text.Split('\t').SelectMany(TabSeparatedText) : TextFragment(text);

        private static IEnumerable<OpenXmlElement> TabSeparatedText(string text, int index) =>
            index == 0 ? TextFragment(text) : TextFragment(text).Prepend(new TabChar());

        private static OpenXmlElement[] TextFragment(string text) => text.Length == 0 ? [] : [WordElements.Text(text)];

        // XML 1.0: strip forbidden controls and unpaired surrogates, but preserve valid non-BMP characters.
        [GeneratedRegex(@"[\x00-\x08\x0B\x0C\x0E-\x1F\uFFFE\uFFFF]|[\uD800-\uDBFF](?![\uDC00-\uDFFF])|(?<![\uD800-\uDBFF])[\uDC00-\uDFFF]")]
        private static partial Regex InvalidXmlChars();

        private static RunProperties BuildRunProperties(DocxRunStyle style) => new(
            EmphasisProperties(style).Concat(TextProperties(style)).OfType<OpenXmlElement>());

        private static OpenXmlElement?[] EmphasisProperties(DocxRunStyle style) =>
            [Fonts(style), On<Bold>(style.IsBold), On<BoldComplexScript>(style.IsBold), On<Italic>(style.Italic),
             On<ItalicComplexScript>(style.Italic), On<Strike>(style.Strike)];

        private static OpenXmlElement?[] TextProperties(DocxRunStyle style) =>
            [RunColor(style), OoxmlStyleHelper.Size(style.Base), OoxmlStyleHelper.ComplexSize(style.Base),
             OoxmlStyleHelper.RunUnderline(style), RunShading(style), VerticalAlignment(style)];

        private static Shading? RunShading(DocxRunStyle style) => style.Background is { } fill ? new() { Val = ShadingPatternValues.Clear, Fill = fill } : null;

        private static Color RunColor(DocxRunStyle style) => new() { Val = EffectiveColor(style) };

        private static string EffectiveColor(DocxRunStyle style) => style.Foreground ?? MarkdownPalette.Text;

        private static T? On<T>(bool enabled) where T : OpenXmlElement, new() => enabled ? new T() : null;

        private static VerticalTextAlignment? VerticalAlignment(DocxRunStyle style) => style.Superscript || style.Subscript
            ? new() { Val = style.Superscript ? VerticalPositionValues.Superscript : VerticalPositionValues.Subscript } : null;

        private static RunFonts Fonts(DocxRunStyle style) => style.Code
            ? new() { Ascii = CodeFont, HighAnsi = CodeFont, ComplexScript = CodeFont, EastAsia = style.Base.ChineseFont }
            : OoxmlStyleHelper.BuildFonts(style.Base);
    }
}
