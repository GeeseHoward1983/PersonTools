using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Wordprocessing;
using PersonalTools.MarkdownToWord.Models;

namespace PersonalTools.MarkdownToWord.Docx
{
    /// <summary>
    /// 把 <see cref="ContentStyleRow"/> 翻译成 OOXML 运行属性/段落缩进的共享原语。
    /// 中西文分槽（ascii/hAnsi=西文、eastAsia=中文）让同一 run 内中英文各用各的字体；
    /// 字号写半磅值（sz/szCs）；首行缩进用字符单位（firstLineChars）并附 twips 回退。
    /// </summary>
    internal static class OoxmlStyleHelper
    {
        /// <summary>构造中西文分槽的字体定义。</summary>
        public static RunFonts BuildFonts(ContentStyleRow row) => new()
        {
            Ascii = row.WesternFont,
            HighAnsi = row.WesternFont,
            EastAsia = row.ChineseFont,
            ComplexScript = row.WesternFont,
        };

        // Child order is shared by docDefaults and style rPr (different SDK parent types).
        internal static IEnumerable<OpenXmlElement> Formatting(ContentStyleRow row) =>
            FontElements(row).Concat(SizeElements(row)).Concat(UnderlineElements(row));
        private static OpenXmlElement[] FontElements(ContentStyleRow row) => row.Bold
            ? [BuildFonts(row), new Bold(), new BoldComplexScript()] : [BuildFonts(row)];
        private static OpenXmlElement[] SizeElements(ContentStyleRow row) => [Size(row), ComplexSize(row)];
        private static OpenXmlElement[] UnderlineElements(ContentStyleRow row) => row.Underline ? [Underline()] : [NoUnderline()];

        // 标题基于 Normal，表格单元格默认使用 Normal；非正文必须明确取消继承的下划线。
        internal static Underline? RunUnderline(DocxRunStyle style) => style.IsUnderlined ? Underline() : CancelInherited(style.Base);
        private static Underline? CancelInherited(ContentStyleRow row) => row.Category == ContentCategory.Body ? null : NoUnderline();
        private static Underline NoUnderline() => new() { Val = UnderlineValues.None };

        internal static FontSize Size(ContentStyleRow row) => new() { Val = WordElements.Decimal(row.HalfPoint) };
        internal static FontSizeComplexScript ComplexSize(ContentStyleRow row) => new() { Val = WordElements.Decimal(row.HalfPoint) };
        internal static Underline Underline() => new() { Val = UnderlineValues.Single };
        public static Indentation? BuildFirstLineIndent(ContentStyleRow row) =>
            row.FirstLineIndentChars > 0 ? Indent(row.FirstLineIndentChars, row.HalfPoint) : null;

        private static Indentation Indent(double chars, int size) => new()
        {
            FirstLineChars = (int)Math.Round(chars * 100),
            FirstLine = WordElements.Decimal((int)Math.Round(chars * size * 10)),
        };
    }
}
