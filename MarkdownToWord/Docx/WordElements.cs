using System.Globalization;
using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Wordprocessing;

namespace PersonalTools.MarkdownToWord.Docx;

// Shared Word primitives; each call creates fresh nodes (an OOXML node has only one parent).
internal static class WordElements
{
    internal static string Decimal(int n) => n.ToString(CultureInfo.InvariantCulture);
    internal static Indentation NoFirstLine() => new() { FirstLine = "0", FirstLineChars = 0 };
    internal static Indentation NoIndent() => new() { FirstLine = "0", FirstLineChars = 0, Left = "0", LeftChars = 0 };
    internal static Justification Center() => new() { Val = JustificationValues.Center };
    internal static T WithChildren<T>(this T parent, params OpenXmlElement[] children) where T : OpenXmlCompositeElement
    {
        parent.Append(children);
        return parent;
    }
    internal static Paragraph Centered() => new(new ParagraphProperties(NoFirstLine(), Center()));
    internal static Paragraph CenteredWithNext() => new(new ParagraphProperties(new KeepNext(), NoFirstLine(), Center()));
    internal static Text Text(string value) => new(value) { Space = SpaceProcessingModeValues.Preserve };
    internal static Run LineBreak() => new(new Break());
    internal static Run FieldMark(FieldCharValues kind) => new(new FieldChar { FieldCharType = kind });
    internal static Run Instruction(string code) => new(new FieldCode(code) { Space = SpaceProcessingModeValues.Preserve });
    internal static OpenXmlElement[] Field(string code, Run cached) =>
        [FieldMark(FieldCharValues.Begin), Instruction(code), FieldMark(FieldCharValues.Separate), cached, FieldMark(FieldCharValues.End)];
}
