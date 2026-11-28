using System.IO;
using System.Text;
using System.Windows.Media.Imaging;
using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Wordprocessing;
using Markdig.Syntax.Inlines;
using A = DocumentFormat.OpenXml.Drawing;
using DW = DocumentFormat.OpenXml.Drawing.Wordprocessing;
using PIC = DocumentFormat.OpenXml.Drawing.Pictures;

namespace PersonalTools.MarkdownToWord.Docx
{
    /// <summary>
    /// 嵌入本地图片：验证 Markdown 基目录下的相对路径 → 读字节挂 ImagePart → 按像素与 DPI 换算 EMU 插入 Drawing。
    /// http(s)/data/无法读取的图片改为占位文字「[图片未嵌入: …]」（需求 4）。
    /// </summary>
    internal static class DocxImageEmbedder
    {
        private const long EmuPerInch = 914400;
        private const long MaxWidthEmu = 5_486_400; // 约 6 英寸，限制图片不超页面正文宽度
        private const long MaxHeightEmu = 8_229_600; // 约 9 英寸，限制图片不超页面正文高度，防畸形极小 dpiY 产生天文高度
        private const long MaxImageBytes = 50L * 1024 * 1024;   // 单张图片字节上限，防超大文件/解压炸弹耗尽内存
        private const long MaxTotalImageBytes = 200L * 1024 * 1024; // 单次导出所有图片累计字节上限，防多图叠加撑爆内存/产出超大文档
        private const long MaxImagePixels = 100_000_000L;       // 解码后像素总数上限（约 1 亿，10000×10000）

        /// <summary>把图片作为内联 run 嵌入容器；成功返回 true，远程/失败时插占位文字返回 false。</summary>
        public static bool AppendInlineImage(OpenXmlElement parent, LinkInline image, DocxRunStyle style, DocxRenderContext ctx)
        {
            return new ImageTarget(parent, ctx, image.Url, style).Append();
        }

        private sealed class ImageTarget(OpenXmlElement parent, DocxRenderContext ctx, string? url, DocxRunStyle style)
        {
            private bool embedded;
            internal bool Append()
            {
                TryAppend();
                return embedded || AppendMissing();
            }

            private void TryAppend()
            {
                try { AppendLocal(); }
                catch (Exception ex) when (IsImageError(ex)) { } // caller renders a placeholder
            }

            private void AppendLocal()
            {
                if (LocalImage.Read(url, ctx) is { } image) AppendImage(image);
            }

            private void AppendImage(LocalImage image) => embedded = AddFigure(image);
            private bool AddFigure(LocalImage image) => AppendRun(image.CreateRun(ctx), ctx.CountImage(image.Bytes.Length));
            private bool AppendMissing() => AppendRun(PlaceholderRun(url, style), false);
            private bool AppendRun(Run run, bool isImage)
            {
                parent.Append(run);
                return isImage;
            }
        }

        private static bool IsImageError(Exception ex) => ex is IOException or UnauthorizedAccessException or NotSupportedException or
            ArgumentException or InvalidOperationException or OverflowException or System.Runtime.InteropServices.COMException or
            System.Security.SecurityException or OpenXmlPackageException or FileFormatException;

        private static Run PlaceholderRun(string? url, DocxRunStyle style) => DocxInlineRenderer.TextRun($"[图片未嵌入: {url}]", style.AsItalic());

        internal static string ExtractAltText(LinkInline image) => ExtractInlineText(image);
        internal static string ExtractInlineText(ContainerInline container) => ContainerText(container, 0).Trim();
        private static string ContainerText(ContainerInline nodes, int depth) => string.Concat(nodes.Select(TextAtDepth(depth)));
        private static Func<Inline, string?> TextAtDepth(int depth) => node => InlineText(node, depth);
        private static string? InlineText(Inline node, int depth) => node switch
        {
            ContainerInline nested when depth < DocxBlockRenderer.MaxNestingDepth => ContainerText(nested, depth + 1),
            CodeInline code => code.Content,
            _ => DocxInlineRenderer.PlainText(node),
        };

        private sealed record LocalImage(string Name, byte[] Bytes, PartTypeInfo Type, ImageSize Size)
        {
            internal static LocalImage? Read(string? url, DocxRenderContext ctx) =>
                LocalImagePath.Resolve(url, ctx.BaseDir) is string path ? ReadFile(path, MaxTotalImageBytes - ctx.EmbeddedImageBytes) : null;

            // Verify length and read through the same handle; do not allocate based on a previous stat.
            private static LocalImage? ReadFile(string path, long remaining)
            {
                using (var file = File.OpenRead(path)) return ReadStream(file, remaining);
            }

            private static LocalImage? ReadStream(FileStream file, long remaining) =>
                file.Length > Math.Min(remaining, MaxImageBytes) ? null : DecodeStream(file, (int)file.Length);

            private static LocalImage? DecodeStream(FileStream file, int length) => Decode(Path.GetFileName(file.Name), ReadBytes(file, new byte[length]));
            private static byte[] ReadBytes(Stream file, byte[] bytes)
            {
                file.ReadExactly(bytes);
                return bytes;
            }

            private static LocalImage? Decode(string name, byte[] bytes) => ImageType(bytes) is { } type && ImageSize.FromBytes(bytes) is { } size
                ? new(name, bytes, type, size) : null;

            private static PartTypeInfo? ImageType(byte[] bytes) => bytes switch
            {
                [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, ..] => ImagePartType.Png,
                [0xFF, 0xD8, 0xFF, ..] => ImagePartType.Jpeg,
                [0x47, 0x49, 0x46, 0x38, ..] => ImagePartType.Gif,
                [0x42, 0x4D, ..] => ImagePartType.Bmp,
                _ => TiffType(bytes),
            };

            private static PartTypeInfo? TiffType(byte[] bytes) => bytes is [0x49, 0x49, 0x2A, 0, ..] or [0x4D, 0x4D, 0, 0x2A, ..] ? ImagePartType.Tiff : null;

            internal Run CreateRun(DocxRenderContext ctx) => new(BuildDrawing(Embed(ctx.MainPart), Size.Width, Size.Height, ctx.NextDrawingId(), Name));
            private string Embed(MainDocumentPart main) => main.GetIdOfPart(Fill(main.AddImagePart(Type)));
            private ImagePart Fill(ImagePart part)
            {
                Feed(part);
                return part;
            }

            private void Feed(ImagePart part)
            {
                using (var stream = new MemoryStream(Bytes, writable: false)) part.FeedData(stream);
            }
        }

        private sealed record ImageSize(long Width, long Height)
        {
            internal static ImageSize? FromBytes(byte[] bytes)
            {
                using (var stream = new MemoryStream(bytes, writable: false)) return ReadSize(stream);
            }

            private static ImageSize? ReadSize(Stream stream) => FromFrame(FirstFrame(stream));
            private static BitmapFrame? FirstFrame(Stream stream) => BitmapDecoder.Create(stream, BitmapCreateOptions.DelayCreation | BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.None).Frames.FirstOrDefault();

            private static ImageSize? FromFrame(BitmapFrame? frame) => frame != null && IsValid(frame) ? Fit(Emu(frame.PixelWidth, frame.DpiX), Emu(frame.PixelHeight, frame.DpiY)) : null;
            private static bool IsValid(BitmapFrame frame) => frame.PixelWidth > 0 && frame.PixelHeight > 0 && (long)frame.PixelWidth * frame.PixelHeight <= MaxImagePixels;
            private static double Emu(int pixels, double dpi) => pixels * (double)EmuPerInch / (double.IsFinite(dpi) && dpi >= 1 ? dpi : 96);
            private static ImageSize Fit(double x, double y) => Scale(x, y, Math.Min(1, Math.Min(MaxWidthEmu / x, MaxHeightEmu / y)));
            private static ImageSize Scale(double x, double y, double factor) => new(Math.Max(1, (long)(x * factor)), Math.Max(1, (long)(y * factor)));
        }

        private static Drawing BuildDrawing(string relationshipId, long cx, long cy, uint drawingId, string name)
        {
            return new Drawing(
                new DW.Inline(
                    new DW.Extent { Cx = cx, Cy = cy },
                    NoEffectExtent(),
                    DrawingProperties(drawingId),
                    new DW.NonVisualGraphicFrameDrawingProperties(new A.GraphicFrameLocks { NoChangeAspect = true }),
                    Graphic(Picture(relationshipId, cx, cy, drawingId, name))));
        }

        private static DW.DocProperties DrawingProperties(uint id) => new() { Id = id, Name = "Picture " + id };
        private static A.Graphic Graphic(PIC.Picture picture) => new(new A.GraphicData(picture) { Uri = "http://schemas.openxmlformats.org/drawingml/2006/picture" });
        private static DW.EffectExtent NoEffectExtent() => new() { LeftEdge = 0L, TopEdge = 0L, RightEdge = 0L, BottomEdge = 0L };

        private static PIC.Picture Picture(string id, long cx, long cy, uint drawingId, string name) => new(
            new PIC.NonVisualPictureProperties(new PIC.NonVisualDrawingProperties { Id = drawingId, Name = name }, new PIC.NonVisualPictureDrawingProperties()),
            new PIC.BlipFill(new A.Blip { Embed = id }, new A.Stretch(new A.FillRectangle())), Shape(cx, cy));

        private static PIC.ShapeProperties Shape(long cx, long cy) => new(
            new A.Transform2D(new A.Offset { X = 0L, Y = 0L }, new A.Extents { Cx = cx, Cy = cy }),
            new A.PresetGeometry(new A.AdjustValueList()) { Preset = A.ShapeTypeValues.Rectangle });
    }
}
