using System.Globalization;
using System.Text.RegularExpressions;
using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Wordprocessing;
using Markdig.Extensions.DefinitionLists;
using Markdig.Extensions.Figures;
using Markdig.Extensions.Footnotes;
using Markdig.Helpers;
using Markdig.Syntax;
using Markdig.Syntax.Inlines;
using MTable = Markdig.Extensions.Tables.Table;
using MdFootnote = Markdig.Extensions.Footnotes.Footnote; // 与 DocumentFormat.OpenXml.Wordprocessing.Footnote 区分

namespace PersonalTools.MarkdownToWord.Docx
{
    /// <summary>
    /// 遍历 Markdig 块级 AST，渲染为 OOXML 段落/表格。标题套 Heading1–4 样式（>4 级降为加粗正文），
    /// 正文套 Normal（含首行缩进），列表/引用按层级左缩进，代码块加底纹，纯图片段落生成图题注。
    /// </summary>
    internal sealed partial class DocxBlockRenderer(OpenXmlElement container, DocxRenderContext ctx, int level)
    {
        private const int IndentTwips = 420;  // 每级左缩进 ~2 字
        private const int IndentChars = 200;

        // 块级递归最大深度：RenderBlock↔RenderQuote/RenderList/RenderListItem 互相递归，深度由不可信
        // Markdown 的嵌套层数决定。超千层的嵌套引用/列表会触发不可捕获的 StackOverflowException 直接崩进程，
        // 故对递归深度设上限（远超任何正常文档），超限即停止下钻而非崩溃。
        // internal：表格单元格也是递归入口（grid table 单元格可含嵌套表格），DocxTableRenderer 需引用同一上限作单一来源，勿复制字面量。
        internal const int MaxNestingDepth = 64;

        // 匹配标题文本开头的「章节编号」前缀（如 "1. " / "1.1 " / "1.1.1 " / "1.1. "），含全角空格。
        // 要求编号内至少含一个点号，从而只剥离明确的章节号，不误删以纯数字开头的合法标题
        // （如 "2024 年度报告"、"3 个要点"、"1 Introduction" 这类无点号的前缀不再被当作编号剥掉）。
        // 写法须无回溯歧义：旧写法 (?:\d+\.?)* 中 \.? 可不消费字符，纯数字长串整体失配时会灾难性回溯（ReDoS）；
        // 现每段由字面点号锚定（\d+\. 开头、(?:\d+\.)* 续段、\d* 收尾），语言不变但匹配路径唯一。
        [GeneratedRegex(@"^\s*\d+\.(?:\d+\.)*\d*[ \t　]+")]
        private static partial Regex HeadingNumberPrefix();

        internal static void RenderBlock(Block block, OpenXmlElement container, DocxRenderContext ctx, int indentLevel) =>
            new DocxBlockRenderer(container, ctx, indentLevel).Render(block);

        private DocxBlockRenderer Nested => new(container, ctx, level + 1);
        private void Render(Block block)
        {
            if (level <= MaxNestingDepth) Dispatch(block);
        }

        private void Dispatch(Block block)
        {
            switch (block)
            {
                case HeadingBlock heading: RenderHeading(heading); break;
                case MTable table: DocxTableRenderer.Render(table, container, ctx, level); break;
                case ParagraphBlock p: RenderParagraph(p); break;
                case ContainerBlock group: RenderGroup(group); break;
                default: RenderLeaf(block); break;
            }
        }

        private void RenderGroup(ContainerBlock group)
        {
            switch (group)
            {
                case FootnoteGroup notes: RenderNotes(notes); break;
                case Figure figure: RenderFigureContainer(figure); break;
                case ListBlock list: RenderList(list); break;
                default: Nested.RenderBlocks(group); break;
            }
        }

        private void RenderBlocks(IEnumerable<Block> blocks)
        {
            foreach (var block in blocks) Render(block);
        }

        private void RenderLeaf(Block block)
        {
            switch (block)
            {
                case CodeBlock code: RenderCode(code); break;
                case ThematicBreakBlock: RenderBreak(); break;
                case DefinitionTerm term: RenderText(term, BodyParagraph(), ctx.BodyStyle.AsBold()); break;
                case FigureCaption caption: RenderCaption(caption); break;
                // Raw HTML and unsupported leaf extensions produce no Word content.
            }
        }

        private void RenderHeading(HeadingBlock heading) => RenderHeading(heading, ctx.HasCover ? Math.Max(1, heading.Level - 1) : heading.Level);

        private void RenderHeading(HeadingBlock heading, int wordLevel)
        {
            if (wordLevel > 4) RenderText(heading, NewBodyParagraph(), ctx.BodyStyle.AsBold());
            else RenderNumberedHeading(heading, wordLevel);
        }

        private void RenderNumberedHeading(HeadingBlock heading, int wordLevel) =>
            RenderTitle(heading, container.AppendChild(HeadingParagraph(wordLevel)), DocxRunStyle.For(ctx.Settings.ForHeading(wordLevel)), ctx);

        private Paragraph HeadingParagraph(int wordLevel) => new(new ParagraphProperties
        {
            ParagraphStyleId = new() { Val = OoxmlIds.HeadingStyleId(wordLevel) },
            PageBreakBefore = wordLevel == 1 ? ChapterBreak() : null,
        });

        private PageBreakBefore? ChapterBreak()
        {
            return ctx.StartChapter() ? new() : null;
        }

        // Strip a numbering prefix from the rendered text only; callers may reuse the AST.
        internal static void RenderTitle(HeadingBlock heading, Paragraph p, DocxRunStyle style, DocxRenderContext ctx)
        {
            if (heading.Inline?.FirstChild is LiteralInline literal) RenderTitleText(literal, p, style, ctx);
            else DocxInlineRenderer.RenderInlines(heading.Inline, p, style, ctx);
        }

        private static void RenderTitleText(LiteralInline first, Paragraph p, DocxRunStyle style, DocxRenderContext ctx)
        {
            new DocxInlineRenderer(p, style, ctx, 0).Render(TitleInlines(first));
        }

        private static IEnumerable<Inline> TitleInlines(LiteralInline first) => first.Parent!.Skip(1).Prepend(new LiteralInline(WithoutNumber(first)));

        private static string WithoutNumber(LiteralInline text) => HeadingNumberPrefix().Replace(text.Content.ToString(), string.Empty);

        private void RenderParagraph(ParagraphBlock paragraph)
        {
            if (AsPureImage(paragraph) is LinkInline image) RenderFigure(image);
            else RenderText(paragraph, BodyParagraph(), ctx.BodyStyle);
        }

        private void RenderText(LeafBlock block, Paragraph paragraph, DocxRunStyle style) =>
            DocxInlineRenderer.RenderInlines(block.Inline, container.AppendChild(paragraph), style, ctx);

        private void RenderFigure(LinkInline image) => RenderFigure(image, container.AppendChild(WordElements.CenteredWithNext()));

        private void RenderFigure(LinkInline image, Paragraph paragraph)
        {
            if (EmbedFigure(image, paragraph)) AppendCaption(image);
            else RemoveCaptionKeepNext(paragraph);
        }

        private bool EmbedFigure(LinkInline image, Paragraph paragraph) => DocxImageEmbedder.AppendInlineImage(paragraph, image, ctx.BodyStyle, ctx);

        private static void RemoveCaptionKeepNext(Paragraph paragraph) => paragraph.ParagraphProperties!.KeepNext = null;

        private void AppendCaption(LinkInline image)
        {
            container.Append(DocxCaptionBuilder.BuildFigureCaption(ctx.TakeCaption() ?? DocxImageEmbedder.ExtractAltText(image), ctx));
        }

        private void RenderFigureContainer(Figure figure)
        {
            RenderFigureContainer(figure, FirstCaption(figure));
        }

        private void RenderFigureContainer(Figure figure, FigureCaption? caption) => RenderCaptionedBlocks(OtherBlocks(figure, caption), caption);

        private static FigureCaption? FirstCaption(Figure figure) => figure.OfType<FigureCaption>().FirstOrDefault();

        private void RenderCaptionedBlocks(IEnumerable<Block> blocks, FigureCaption? caption)
        {
            using (ctx.FigureCaption(CaptionText(caption))) RenderFigureChildren(blocks, caption);
        }

        private static IEnumerable<Block> OtherBlocks(Figure figure, FigureCaption? caption) => figure.Where(b => b != caption);

        private void RenderFigureChildren(IEnumerable<Block> blocks, FigureCaption? caption)
        {
            Nested.RenderBlocks(blocks);
            RenderUnusedCaption(caption);
        }

        private void RenderUnusedCaption(FigureCaption? caption)
        {
            if (caption != null && ctx.PendingFigureCaption != null) RenderCaption(caption);
        }

        private static string? CaptionText(FigureCaption? caption) => caption?.Inline == null ? null : DocxImageEmbedder.ExtractInlineText(caption.Inline);
        private void RenderCaption(FigureCaption caption) => RenderText(caption, WordElements.Centered(), ctx.BodyStyle.AsItalic());

        private void RenderNotes(FootnoteGroup notes)
        {
            RenderBreak();
            foreach (var note in notes.OfType<MdFootnote>()) RenderNote(note);
        }

        private void RenderNote(MdFootnote note) => RenderMarked(note, Number(note.Order), ctx.BodyStyle.AsBold(), Nested);

        private void RenderList(ListBlock list)
        {
            if (level < MaxNestingDepth) Nested.RenderItems(list, ListStart(list));
        }

        private static long ListStart(ListBlock list) => long.TryParse(list.OrderedStart, out long start) ? start : 1;
        private static string Number(long n) => n.ToString(CultureInfo.InvariantCulture) + ". ";
        private void RenderItems(ListBlock list, long next)
        {
            foreach (var item in list.OfType<ListItemBlock>()) RenderMarked(item, list.IsOrdered ? Number(next++) : "• ", ctx.BodyStyle, this);
        }

        // A marker belongs before the first block even when that block is not a paragraph (or the item is empty).
        private void RenderMarked(ContainerBlock item, string marker, DocxRunStyle markerStyle, DocxBlockRenderer children)
        {
            RenderMarked(item, Marker(marker, markerStyle), item.FirstOrDefault() as ParagraphBlock, children);
        }

        private void RenderMarked(ContainerBlock item, Paragraph marker, ParagraphBlock? first, DocxBlockRenderer children)
        {
            AppendMarkerParagraph(first, marker);
            RenderRemaining(item, first, children);
        }

        private void RenderRemaining(ContainerBlock item, ParagraphBlock? first, DocxBlockRenderer children)
        {
            foreach (var child in item.Skip(first == null ? 0 : 1)) RenderItemChild(child, children);
        }

        private Paragraph Marker(string marker, DocxRunStyle style) => BodyParagraph().WithChildren(DocxInlineRenderer.TextRun(marker, style));

        private void AppendMarkerParagraph(ParagraphBlock? first, Paragraph p)
        {
            DocxInlineRenderer.RenderInlines(first?.Inline, container.AppendChild(p), ctx.BodyStyle, ctx);
        }

        private void RenderItemChild(Block child, DocxBlockRenderer children)
        {
            if (child is ParagraphBlock paragraph) RenderText(paragraph, BodyParagraph(), ctx.BodyStyle);
            else children.Render(child);
        }

        private void RenderCode(CodeBlock code)
        {
            AppendCodeLines(code.Lines, container.AppendChild(new Paragraph(CodeProperties())), ctx.BodyStyle.AsCode());
        }

        private static ParagraphProperties CodeProperties() => new(new Shading { Val = ShadingPatternValues.Clear, Color = "auto", Fill = "F6F8FA" },
            new SpacingBetweenLines { Before = "60", After = "60" }, WordElements.NoFirstLine());

        private static void AppendCodeLines(StringLineGroup lines, Paragraph p, DocxRunStyle style)
        {
            for (int i = 0; i < lines.Count; i++) AppendCodeLine(p, lines.Lines[i].Slice.ToString(), i != 0, style);
        }

        private static void AppendCodeLine(Paragraph p, string line, bool afterFirst, DocxRunStyle style)
        {
            p.Append(CodeRuns(line, afterFirst, style));
        }

        private static Run[] CodeRuns(string line, bool afterFirst, DocxRunStyle style) => afterFirst
            ? [WordElements.LineBreak(), DocxInlineRenderer.TextRun(line, style)] : [DocxInlineRenderer.TextRun(line, style)];

        private void RenderBreak() => container.Append(new Paragraph(new ParagraphProperties(new ParagraphBorders(
            new BottomBorder { Val = BorderValues.Single, Size = 6, Space = 1, Color = "AAAAAA" }))));

        private Paragraph BodyParagraph() => level == 0 ? NewBodyParagraph() : new(new ParagraphProperties(Indent()));
        private static Paragraph NewBodyParagraph() => new(new ParagraphProperties(new ParagraphStyleId { Val = OoxmlIds.NormalStyleId }));
        private Indentation Indent() => new() { Left = WordElements.Decimal(level * IndentTwips), LeftChars = level * IndentChars, FirstLine = "0", FirstLineChars = 0 };

        private static LinkInline? AsPureImage(ParagraphBlock paragraph) => paragraph.Inline?.Where(IsContent).Take(2).ToArray() switch
        {
            [LinkInline { IsImage: true } image] => image,
            _ => null,
        };

        private static bool IsContent(Inline inline) => inline is not LineBreakInline &&
            !(inline is LiteralInline literal && string.IsNullOrWhiteSpace(literal.Content.ToString()));
    }
}
