using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Wordprocessing;
using PersonalTools.MarkdownToWord.Models;

namespace PersonalTools.MarkdownToWord.Docx
{
    /// <summary>
    /// 生成 Word 原生「插入目录」结构：用 SDT(内容控件) 包裹 TOC 域（与 Word「引用→目录」一致），
    /// 使更新目录时不破坏其后的分节符/页码；目录条目沿用 Word 内置 TOC 样式（需求 2/4）。
    /// </summary>
    internal static class DocxTocBuilder
    {
        // 固定「目录」标题样式：三号、黑体、加粗、居中（不可配置）
        private static readonly ContentStyleRow TocTitleStyle = new(ContentCategory.Heading1)
        {
            ChineseFont = "黑体",
            WesternFont = "Times New Roman",
            FontSizeName = "三号",
            Bold = true,
        };

        /// <summary>构造目录 SDT；<paramref name="pageBreakBeforeTitle"/> 为真时目录另起一页（封面之后）。</summary>
        public static SdtBlock BuildToc(DocxStyleSettings settings, bool pageBreakBeforeTitle)
        {
            return new SdtBlock(TocProperties(), new SdtContentBlock(Title(pageBreakBeforeTitle), Field(settings)));
        }

        private static SdtProperties TocProperties() => new(new SdtContentDocPartObject(
            new DocPartGallery { Val = "Table of Contents" }, new DocPartUnique()));

        private static Paragraph Title(bool newPage)
        {
            return new Paragraph(TitleProperties(newPage), DocxInlineRenderer.TextRun("目录", DocxRunStyle.For(TocTitleStyle)));
        }

        private static ParagraphProperties TitleProperties(bool newPage) => new() { PageBreakBefore = newPage ? new() : null,
            Indentation = WordElements.NoFirstLine(), Justification = WordElements.Center() };

        private static Paragraph Field(DocxStyleSettings settings) => new(WordElements.Field(" TOC \\o \"1-4\" \\h \\z \\u ", Placeholder(settings)));

        private static Run Placeholder(DocxStyleSettings settings) => DocxInlineRenderer.TextRun(
            "右键此处选择“更新域”可生成目录。", DocxRunStyle.For(settings.For(ContentCategory.Body)));
    }
}
