using System.IO;
using Markdig.Syntax;

namespace PersonalTools.MarkdownToWord.Docx;

internal static class DocxLimits
{
    internal static int VerifyDepth(int depth, MarkdownObject? source) => depth <= DocxBlockRenderer.MaxNestingDepth
        ? depth : throw Exceeded(source, "嵌套深度", depth, DocxBlockRenderer.MaxNestingDepth);

    internal static int VerifyTable(int count, int maximum, MarkdownObject? source) => count <= maximum
        ? count : throw Exceeded(source, "表格行或列数量", count, maximum);

    private static InvalidDataException Exceeded(MarkdownObject? source, string kind, int count, int max) =>
        new($"{Location(source)}{kind} {count} 超过上限 {max}，未生成不完整的 DOCX。");

    private static string Location(MarkdownObject? source) => source is null ? string.Empty : $"Markdown 第 {source.Line + 1} 行：";
}
