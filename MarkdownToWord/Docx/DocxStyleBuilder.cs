using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Wordprocessing;
using PersonalTools.MarkdownToWord.Models;

namespace PersonalTools.MarkdownToWord.Docx
{
    /// <summary>
    /// 依据 <see cref="DocxStyleSettings"/> 生成 styles.xml：默认正文(Normal)、标题 1–4。
    /// 标题样式挂多级编号(numId)与大纲级别(outlineLvl)且强制无缩进；目录条目沿用 Word
    /// 「插入目录」时自动生成的内置 TOC 样式，不在此自定义（需求 4/7）。
    /// </summary>
    internal static class DocxStyleBuilder
    {
        public static void Build(StyleDefinitionsPart part, DocxStyleSettings settings)
        {
            part.Styles = BuildStyles(settings, settings.For(ContentCategory.Body));
        }

        private static Styles BuildStyles(DocxStyleSettings settings, ContentStyleRow body) => new(
            Headings(settings).Prepend<OpenXmlElement>(BuildNormalStyle(body)).Prepend(BuildDocDefaults(body)));
        private static IEnumerable<Style> Headings(DocxStyleSettings settings) => [Heading(settings, 1), Heading(settings, 2), Heading(settings, 3), Heading(settings, 4)];

        private static Style Heading(DocxStyleSettings settings, int level) => BuildHeadingStyle(level, settings.ForHeading(level));

        private static DocDefaults BuildDocDefaults(ContentStyleRow body) => new(
            new RunPropertiesDefault(new RunPropertiesBaseStyle(OoxmlStyleHelper.Formatting(body))), new ParagraphPropertiesDefault());

        private static Style BuildNormalStyle(ContentStyleRow body) => new(new StyleName { Val = "Normal" }, new PrimaryStyle(),
            NormalParagraph(body), new StyleRunProperties(OoxmlStyleHelper.Formatting(body)))
            { Type = StyleValues.Paragraph, StyleId = OoxmlIds.NormalStyleId, Default = true };

        private static StyleParagraphProperties NormalParagraph(ContentStyleRow body) => new() { Indentation = OoxmlStyleHelper.BuildFirstLineIndent(body) };

        private static Style BuildHeadingStyle(int level, ContentStyleRow row) => new(HeadingName(level),
            new BasedOn { Val = OoxmlIds.NormalStyleId }, new NextParagraphStyle { Val = OoxmlIds.NormalStyleId }, new PrimaryStyle(),
            HeadingParagraph(level - 1), RunStyle(row))
            { Type = StyleValues.Paragraph, StyleId = OoxmlIds.HeadingStyleId(level) };

        private static StyleRunProperties RunStyle(ContentStyleRow row) => new(OoxmlStyleHelper.Formatting(row));
        private static StyleName HeadingName(int level) => new() { Val = "heading " + level };

        private static StyleParagraphProperties HeadingParagraph(int index) => new(new KeepNext(), HeadingNumbering(index),
            new SpacingBetweenLines { Before = "240", After = "120" }, WordElements.NoIndent(), new OutlineLevel { Val = index });

        private static NumberingProperties HeadingNumbering(int index) => new(new NumberingLevelReference { Val = index }, new NumberingId { Val = OoxmlIds.HeadingNumId });
    }
}
