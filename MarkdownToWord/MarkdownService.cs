using System.Net;
using Markdig;
using Markdig.Syntax;
using Markdig.Syntax.Inlines;
using PersonalTools.MarkdownToWord.Docx;
using PersonalTools.MarkdownToWord.SyntaxHighlighting;

namespace PersonalTools.MarkdownToWord
{
    /// <summary>
    /// Markdown 解析与预览的统一入口：使用启用 GFM 扩展（含管道表格）的 Markdig 管道，
    /// 供导出 DOCX（取 AST）及 WebView2 预览和 PDF（取 HTML）。
    /// </summary>
    internal static class MarkdownService
    {
        // 普通 HTML 一律作为文本，防止块级 HTML 将下一空行前的正文一起吞掉；颜色标签仍单独解析。
        private static readonly MarkdownPipeline Pipeline = PreviewBuilder().Build();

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

        // The virtual base carries no physical filename. WebView2 only receives allowlisted resources from its host.
        public static string BuildPreviewHtml(string markdown, string? assetBase) =>
            PreviewTemplate(BuildBaseTag(assetBase), PreviewBody(Markdown.Parse(markdown, PreviewPipeline)));

        private static string PreviewBody(MarkdownDocument document)
        {
            RemoveExternalImages(document);
            return document.ToHtml(PreviewPipeline);
        }

        private static void RemoveExternalImages(MarkdownDocument document)
        {
            foreach (var link in BlockedImages(document)) link.ReplaceBy(new LiteralInline("[外部图片已阻止]"), false);
        }

        private static LinkInline[] BlockedImages(MarkdownDocument document) => document.Descendants<LinkInline>().Where(Blocked).ToArray();
        private static bool Blocked(LinkInline link) => link.IsImage && IsExternal(link.Url);
        private static bool IsExternal(string? url) => string.IsNullOrEmpty(url) || IsAbsolute(LocalImagePath.DecodePath(url));
        private static bool IsAbsolute(string url) => System.IO.Path.IsPathRooted(url) || url.Contains(':', StringComparison.Ordinal);

        private static string PreviewTemplate(string baseTag, string body) => $$"""
            <!DOCTYPE html>
            <html lang="zh-CN">
            <head>
            <meta charset="utf-8">
            <meta http-equiv="Content-Security-Policy" content="default-src 'none'; script-src 'none'; style-src 'unsafe-inline'; img-src 'self'; base-uri 'self'; object-src 'none'; form-action 'none';">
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
            {{body.Replace(ImageTag, baseTag, StringComparison.Ordinal)}}
            </body>
            </html>
            """;

        // 仅给渲染器输出的图片补资源前缀。全局 <base> 会把标题和脚注的 #fragment 也指向图片目录。
        // 原始 HTML 已禁用，代码和普通文本中的 <img 均已转义。
        private const string ImageTag = "<img src=\"";
        private static string BuildBaseTag(string? assetBase) => ImageTag + WebUtility.HtmlEncode(assetBase);
    }
}
