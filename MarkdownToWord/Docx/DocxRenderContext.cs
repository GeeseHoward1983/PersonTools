using DocumentFormat.OpenXml.Packaging;
using PersonalTools.MarkdownToWord.Models;

namespace PersonalTools.MarkdownToWord.Docx
{
    /// <summary>
    /// 一次导出过程中的共享状态：主文档部件（用于挂图片/超链接关系）、样式配置、
    /// Markdown 文件所在目录（解析本地图片相对路径），以及图片/书签的自增唯一 ID。
    /// </summary>
    internal sealed class DocxRenderContext(MainDocumentPart mainPart, DocxStyleSettings settings, string? baseDir)
    {
        public MainDocumentPart MainPart { get; } = mainPart;
        public DocxStyleSettings Settings { get; } = settings;
        public string? BaseDir { get; } = baseDir;
        internal DocxRunStyle BodyStyle => DocxRunStyle.For(Settings.For(ContentCategory.Body));

        private int chapters;
        internal bool StartChapter() => chapters++ > 0;
        internal string? TakeCaption() => Interlocked.Exchange(ref pendingCaption, null);
        private string? pendingCaption;

        internal IDisposable FigureCaption(string? text) => new CaptionScope(this, SwapCaption(text));
        private string? SwapCaption(string? text) => Interlocked.Exchange(ref pendingCaption, text);
        private sealed class CaptionScope(DocxRenderContext ctx, string? previous) : IDisposable
        {
            public void Dispose() => ctx.pendingCaption = previous;
        }

        /// <summary>
        /// Figure(^^^) 容器提取的真实题注文字：容器内首个成功嵌入的图片用它（而非 alt）生成 SEQ 编号题注，
        /// 消费后置空；容器渲染结束仍未消费时回退为无编号题注渲染。见 DocxBlockRenderer.RenderFigureContainer。
        /// </summary>
        public string? PendingFigureCaption => pendingCaption;

        /// <summary>
        /// 本次导出是否生成了封面（文档首块为一级标题时由 DocxWriter 抽出）。决定标题级别映射：
        /// 有封面时正文标题整体上移一级（H2=章 → Heading1），无封面时按原级映射。
        /// </summary>
        public bool HasCover { get; init; }

        /// <summary>
        /// 本次导出已成功嵌入图片的累计字节数。单图有 50MB 上限，但多图叠加无总预算时仍可能
        /// 撑爆内存/产出超大文档；嵌入器据此对单次导出施加总字节预算，超限后续图片降级为占位文字。
        /// </summary>
        public long EmbeddedImageBytes { get; private set; }

        /// <summary>累加一次成功嵌入图片的字节数到本次导出的总预算计量。</summary>
        internal bool CountImage(int bytes)
        {
            EmbeddedImageBytes += bytes;
            return true;
        }

        // 目标 URI → 超链接关系 Id 的缓存，用于同一 URL 多处出现时复用同一 relationship
        private readonly Dictionary<string, string> hyperlinkRelationshipIds = new(StringComparer.Ordinal);

        /// <summary>
        /// 按目标 URI 复用外部超链接关系 Id：同一 URL 多处出现时不重复登记 relationship，
        /// 避免链接密集文档产生大量重复关系、.docx 体积膨胀。
        /// </summary>
        public string GetOrAddHyperlinkRelationship(Uri uri)
        {
            return hyperlinkRelationshipIds.TryGetValue(uri.AbsoluteUri, out string? id) ? id : RegisterHyperlink(uri);
        }

        private string RegisterHyperlink(Uri uri) => hyperlinkRelationshipIds[uri.AbsoluteUri] = MainPart.AddHyperlinkRelationship(uri, true).Id;

        private int figureNumber, tableNumber;
        internal string NextSequence(string name) => WordElements.Decimal(name == "Table" ? ++tableNumber : ++figureNumber);

        private uint drawingId;
        private int bookmarkId;

        /// <summary>图片绘图对象的唯一 wp:docPr Id（从 1 开始）。</summary>
        public uint NextDrawingId() => ++drawingId;

        /// <summary>书签的唯一数值 Id（从 0 开始）。</summary>
        public int NextBookmarkId() => bookmarkId++;
    }
}
