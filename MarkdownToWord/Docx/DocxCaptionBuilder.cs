using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Wordprocessing;

namespace PersonalTools.MarkdownToWord.Docx
{
    /// <summary>
    /// 生成图/表题注段落「图 N」「表 N」：用 Word <c>SEQ</c> 域自动编号，外包书签以便在 Word 中交叉引用（需求 10）。
    /// </summary>
    internal static class DocxCaptionBuilder
    {
        public static Paragraph BuildFigureCaption(string text, DocxRenderContext ctx) =>
            new Caption("Figure", ctx).Build(WordElements.Centered(), "图 ", text);

        public static Paragraph BuildTableCaption(DocxRenderContext ctx) =>
            new Caption("Table", ctx).Build(WordElements.CenteredWithNext(), "表 ", string.Empty);

        private sealed class Caption(string sequence, DocxRenderContext ctx)
        {
            private readonly string bookmark = WordElements.Decimal(ctx.NextBookmarkId());
            internal Paragraph Build(Paragraph paragraph, string label, string text)
            {
                paragraph.Append(CaptionRuns(label, text));
                return paragraph;
            }

            private IEnumerable<OpenXmlElement> CaptionRuns(string label, string text) =>
                Bookmark().Prepend(DocxInlineRenderer.TextRun(label, ctx.BodyStyle)).Concat(Suffix(text));
            private Run[] Suffix(string text) => text.Length == 0 ? [] : [DocxInlineRenderer.TextRun(" " + text, ctx.BodyStyle)];

            private IEnumerable<OpenXmlElement> Bookmark() => SequenceField().Prepend(Start()).Append(new BookmarkEnd { Id = bookmark });
            private BookmarkStart Start() => new() { Id = bookmark, Name = $"_Ref_{sequence}_{bookmark}" };
            private OpenXmlElement[] SequenceField() => WordElements.Field($" SEQ {sequence} \\* ARABIC ", DocxInlineRenderer.TextRun(ctx.NextSequence(sequence), ctx.BodyStyle));
        }
    }
}
