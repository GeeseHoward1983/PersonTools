using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Wordprocessing;
using Markdig.Syntax;
using PersonalTools.MarkdownToWord.Models;

namespace PersonalTools.MarkdownToWord.Docx
{
    /// <summary>
    /// 导出编排器：建 .docx 包 → 写 styles/numbering/settings 部件 → （可选）插目录 → 遍历块渲染正文 → 保存。
    /// 是 Markdown→Word 的唯一对外入口。
    /// </summary>
    internal static class DocxWriter
    {
        public static void Write(MarkdownDocument ast, DocxStyleSettings settings, string outputPath, string? baseDir)
        {
            AtomicOutput.Write(outputPath, path => WritePackage(path, ast, settings, baseDir));
        }

        internal static byte[] WriteWithFingerprint(MarkdownDocument ast, DocxStyleSettings settings, string outputPath, string? baseDir) =>
            AtomicOutput.WriteResult(outputPath, new Export(ast, settings, baseDir).WriteVersion);

        private sealed record Export(MarkdownDocument Ast, DocxStyleSettings Settings, string? BaseDirectory)
        {
            internal byte[] WriteVersion(string path)
            {
                CreatePackage(path);
                return WordFieldFile.Fingerprint(path);
            }

            private void CreatePackage(string path) => WritePackage(path, Ast, Settings, BaseDirectory);
        }

        private static void WritePackage(string path, MarkdownDocument ast, DocxStyleSettings settings, string? baseDir)
        {
            using (var doc = CreateDocument(path)) RenderPackage(doc, ast, settings, baseDir);
        }

        private static WordprocessingDocument CreateDocument(string path) => WordprocessingDocument.Create(path, WordprocessingDocumentType.Document);

        private static void RenderPackage(WordprocessingDocument doc, MarkdownDocument ast, DocxStyleSettings settings, string? baseDir) =>
            new DocumentRenderer(doc.AddMainDocumentPart(), settings, baseDir, ast).Write();

        private sealed class DocumentRenderer(MainDocumentPart part, DocxStyleSettings settings, string? baseDir, MarkdownDocument ast)
        {
            private readonly DocxRenderContext ctx = CreateContext(part, settings, baseDir, ast);

            private static DocxRenderContext CreateContext(MainDocumentPart part, DocxStyleSettings settings, string? baseDir, MarkdownDocument ast) =>
                new(part, settings, baseDir) { HasCover = StartsWithCover(ast) };

            private static bool StartsWithCover(MarkdownDocument ast) => ast.FirstOrDefault() is HeadingBlock { Level: 1 };
            private readonly Body body = new();

            internal void Write()
            {
                InitializePackage();
                WriteContent();
            }

            private void InitializePackage()
            {
                part.Document = new Document(body);
                AddStyles();
            }

            private void AddStyles()
            {
                DocxStyleBuilder.Build(part.AddNewPart<StyleDefinitionsPart>(), settings);
                DocxNumberingBuilder.Build(part.AddNewPart<NumberingDefinitionsPart>());
            }

            private void WriteContent()
            {
                WriteFrontMatter();
                WriteBody(BodyBlocks, body.LastChild);
            }

            private IEnumerable<Block> BodyBlocks => ast.Skip(ctx.HasCover ? 1 : 0);

            private void WriteFrontMatter()
            {
                if (ctx.HasCover) WriteCover();
                WriteContentsPage();
            }

            private void WriteCover()
            {
                DocxCoverBuilder.RenderCover((HeadingBlock)ast[0], body, ctx);
            }

            private void WriteContentsPage()
            {
                if (settings.GenerateToc) body.Append(DocxTocBuilder.BuildToc(settings, ctx.HasCover));
            }

            private void WriteBody(IEnumerable<Block> blocks, OpenXmlElement? frontEnd)
            {
                RenderBody(blocks);
                FinishSections(frontEnd);
            }

            private void RenderBody(IEnumerable<Block> blocks)
            {
                foreach (var block in blocks) RenderBlock(block);
            }

            private void RenderBlock(Block block) => DocxBlockRenderer.RenderBlock(block, body, ctx, 0);

            private void FinishSections(OpenXmlElement? frontEnd)
            {
                if (frontEnd != null && frontEnd == body.LastChild) AppendFrontSection();
                else AppendBodySection(frontEnd);
            }

            // Do not start a numbered section for a cover/TOC with no renderable body.
            private void AppendFrontSection() => body.Append(DocxSectionBuilder.BuildFrontSection());

            private void AppendBodySection(OpenXmlElement? frontEnd)
            {
                PrepareBodySection(frontEnd);
                body.Append(DocxSectionBuilder.BuildBodySection(part));
            }

            private void PrepareBodySection(OpenXmlElement? frontEnd)
            {
                if (frontEnd == null) EnsureBodyParagraph();
                else InsertFrontSectionBreak(frontEnd);
            }

            private void InsertFrontSectionBreak(OpenXmlElement frontEnd) =>
                body.InsertAfter(DocxSectionBuilder.BuildSectionBreak(), frontEnd);

            private void EnsureBodyParagraph()
            {
                if (!body.HasChildren) body.Append(new Paragraph());
            }
        }
    }
}
