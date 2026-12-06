using System.IO;
using Markdig;
using Markdig.Syntax;
using PersonalTools.MarkdownToWord.SyntaxHighlighting;

namespace PersonalTools.MarkdownToWord
{
    /// <summary>
    /// Markdown 解析与预览的统一入口：使用启用 GFM 扩展（含管道表格）的 Markdig 管道，
    /// 供导出 DOCX（取 AST）及 WebView2 预览和 PDF（取 HTML）。
    /// </summary>
    internal static class MarkdownService
    {
        // 共享管道：UseAdvancedExtensions 启用管道/网格表格、自动链接、任务列表等常见扩展
        // 仅供导出取 AST（DocxBlockRenderer 已跳过 HtmlBlock，导出侧不输出原始 HTML）
        private static readonly MarkdownPipeline Pipeline =
            AddColorParser(new MarkdownPipelineBuilder().UseAdvancedExtensions()).Build();

        // 预览与 PDF 共用：禁用任意原始 HTML，仅允许行内颜色标签。
        private static readonly MarkdownPipeline PreviewPipeline = CreatePreviewPipeline();

        private static MarkdownPipeline CreatePreviewPipeline() => AddHighlighting(PreviewBuilder()).Build();

        private static MarkdownPipelineBuilder PreviewBuilder() => AddColorParser(new MarkdownPipelineBuilder().UseAdvancedExtensions().DisableHtml());

        private static MarkdownPipelineBuilder AddHighlighting(MarkdownPipelineBuilder builder)
        {
            builder.Extensions.Add(new HtmlSyntaxExtension());
            return builder;
        }

        private static MarkdownPipelineBuilder AddColorParser(MarkdownPipelineBuilder builder)
        {
            builder.InlineParsers.Insert(0, new MarkdownColorTagParser());
            return builder;
        }

        /// <summary>把 Markdown 文本解析为 Markdig AST，供 OOXML 生成层遍历。</summary>
        public static MarkdownDocument Parse(string markdown)
        {
            return Markdown.Parse(markdown ?? string.Empty, Pipeline);
        }

        /// <summary>
        /// 生成可在 WebView2 中显示的完整预览 HTML（标准 Markdown 渲染）。
        /// 当 <paramref name="baseDir"/> 非空时注入 <c>&lt;base href&gt;</c>，使相对图片路径
        /// 相对 Markdown 文件所在目录解析（预览以 file:// 临时文件方式加载，故本地图片可正常显示）。
        /// </summary>
        public static string BuildPreviewHtml(string markdown, string? baseDir)
        {
            return PreviewTemplate(BuildBaseTag(baseDir), Markdown.ToHtml(markdown ?? string.Empty, PreviewPipeline));
        }

        // CSP：script-src 'none' 禁止任何脚本执行（含 javascript: 链接），default-src 'none' 默认全禁，
        // 仅放行预览所需的内联样式与本地/远程图片；与 DisableHtml() 互补防御 XSS / 本地文件外泄。
        private static string PreviewTemplate(string baseTag, string body) => $$"""
            <!DOCTYPE html>
            <html lang="zh-CN">
            <head>
            <meta charset="utf-8">
            <meta http-equiv="Content-Security-Policy" content="default-src 'none'; script-src 'none'; style-src 'unsafe-inline'; img-src 'self' file: data: http: https:; font-src 'self' file:; object-src 'none'; form-action 'none';">
            {{baseTag}}
            <style>
              :root { color-scheme: light; forced-color-adjust: none; -webkit-print-color-adjust: exact; print-color-adjust: exact; }
              body { font-family: "宋体", SimSun, serif; font-size: 16px; line-height: 1.7; margin: 24px; color: #{{MarkdownPalette.Text}}; }
              h1,h2,h3,h4,h5,h6 { font-family: "黑体", SimHei, sans-serif; line-height: 1.4; margin: 1.2em 0 .6em; }
              h1 { font-size: 2em; } h2 { font-size: 1.6em; } h3 { font-size: 1.3em; } h4 { font-size: 1.1em; }
              code { font-family: Consolas, "Courier New", monospace; background: #{{MarkdownPalette.InlineCode}}; padding: .1em .3em; border-radius: 3px; }
              pre { color: #{{MarkdownPalette.Text}}; background: #{{MarkdownPalette.CodeBlock}}; padding: 12px; border-radius: 6px; overflow: auto; }
              pre code { background: none; padding: 0; }
              table { border-collapse: collapse; margin: 1em 0; }
              th, td { border: 1px solid #bbb; padding: 6px 10px; }
              th { background: #{{MarkdownPalette.TableHeader}}; }
              blockquote { border-left: 4px solid #ddd; margin: 1em 0; padding: .2em 1em; color: #{{MarkdownPalette.Quote}}; }
              mark { color: #{{MarkdownPalette.Black}}; background-color: #{{MarkdownPalette.MarkBackground}}; }
              a { color: #{{MarkdownPalette.Link}}; }
              img { max-width: 100%; }
              @media print {
                body { margin: 0; overflow-wrap: anywhere; }
                pre { white-space: pre-wrap; overflow: visible; }
                h1,h2,h3,h4,h5,h6 { break-after: avoid; }
                tr, img { break-inside: avoid; }
              }
            </style>
            </head>
            <body>
            {{body}}
            </body>
            </html>
            """;

        private static string BuildBaseTag(string? baseDir)
        {
            return Uri.TryCreate(DirectoryUrl(baseDir), UriKind.Absolute, out Uri? uri) && uri.IsFile
                ? $"<base href=\"{System.Net.WebUtility.HtmlEncode(uri.AbsoluteUri)}\">" : string.Empty;
        }

        private static string? DirectoryUrl(string? path) =>
            string.IsNullOrEmpty(path) ? null : WithSeparator(path);
        private static string WithSeparator(string path) => Path.EndsInDirectorySeparator(path) ? path : path + Path.DirectorySeparatorChar;
    }
}
