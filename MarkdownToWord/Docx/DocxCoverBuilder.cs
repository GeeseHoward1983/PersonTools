using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Wordprocessing;
using Markdig.Syntax;
using PersonalTools.MarkdownToWord.Models;

namespace PersonalTools.MarkdownToWord.Docx
{
    /// <summary>
    /// 由 Markdown 一级标题生成 Word 封面：标题前空 8 行、初号、居中、固定样式（不可在界面配置）。
    /// 封面与正文之间的「插页」由 <see cref="DocxSectionBuilder"/> 的分节符完成（需求 1/5）。
    /// </summary>
    internal static class DocxCoverBuilder
    {
        private const int BlankLinesBeforeTitle = 8;

        // 固定封面样式：初号(42pt)、黑体、加粗、居中
        private static readonly ContentStyleRow CoverStyle = ContentStyleRow.CreateFixedTitle("初号");

        private static IEnumerable<Paragraph> BlankLines()
        {
            for (int i = 0; i < BlankLinesBeforeTitle; ++i) yield return new Paragraph();
        }

        private static IEnumerable<Paragraph> CoverPage(HeadingBlock cover, DocxRenderContext ctx) => BlankLines().Append(Title(cover, ctx));
        private static Paragraph Title(HeadingBlock cover, DocxRenderContext ctx) => WriteTitle(cover, WordElements.Centered(), ctx);

        private static Paragraph WriteTitle(HeadingBlock h1, Paragraph p, DocxRenderContext ctx)
        {
            RenderCoverText(h1, p, ctx);
            return p;
        }

        private static void RenderCoverText(HeadingBlock heading, Paragraph title, DocxRenderContext context) =>
            DocxInlineRenderer.RenderInlines(heading.Inline, title, TitleStyle, context);

        private static DocxRunStyle TitleStyle => DocxRunStyle.For(CoverStyle);

        public static void RenderCover(HeadingBlock h1, OpenXmlElement container, DocxRenderContext ctx) => container.Append(CoverPage(h1, ctx));
    }
}
