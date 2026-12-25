using System.Collections.ObjectModel;

namespace PersonalTools.MarkdownToWord.Models
{
    /// <summary>
    /// 导出 Word 的全部样式配置：每个内容类别一行 <see cref="ContentStyleRow"/>，外加全局选项。
    /// 由 UI 双向绑定编辑，由 OOXML 生成层读取，经 <see cref="DocxStyleSettingsStore"/> 持久化。
    /// </summary>
    internal sealed class DocxStyleSettings
    {
        /// <summary>各内容类别的样式行（顺序即 UI 展示顺序）。</summary>
        public ObservableCollection<ContentStyleRow> Rows { get; private init; } = [];

        /// <summary>是否在文档开头生成目录（需求 5，默认开启）。</summary>
        public bool GenerateToc { get; set; } = true;

        public bool StripHeadingNumbers { get; set; }

        /// <summary>缺失类别时使用该类别的默认设置，不借用其他行。</summary>
        public ContentStyleRow For(ContentCategory category) => Lookup(category) ?? DefaultRow(category);

        private ContentStyleRow? Lookup(ContentCategory category) => Rows.FirstOrDefault(Matches(category));

        private static Func<ContentStyleRow, bool> Matches(ContentCategory category) => row => row.Category == category;

        public ContentStyleRow ForHeading(int level) => For(HeadingCategory(level));
        private static ContentCategory HeadingCategory(int level) => (ContentCategory)(Math.Clamp(level, 1, 4) - 1);

        public DocxStyleSettings Snapshot() => FromRows(ClonedRows(), GenerateToc).WithNumbering(StripHeadingNumbers);
        private IEnumerable<ContentStyleRow> ClonedRows() => Rows.Select(row => row.Clone());

        public static DocxStyleSettings CreateDefault() => FromRows(Enum.GetValues<ContentCategory>().Select(DefaultRow), true);

        internal static DocxStyleSettings FromRows(IEnumerable<ContentStyleRow> rows, bool toc) =>
            new() { Rows = new ObservableCollection<ContentStyleRow>(rows), GenerateToc = toc };

        internal DocxStyleSettings WithNumbering(bool stripNumbers)
        {
            StripHeadingNumbers = stripNumbers;
            return this;
        }

        private static ContentStyleRow DefaultRow(ContentCategory category) => category switch
        {
            ContentCategory.Heading1 => Heading(category, "二号"),
            ContentCategory.Heading2 => Heading(category, "三号"),
            ContentCategory.Heading3 => Heading(category, "四号"),
            ContentCategory.Heading4 => Heading(category, "五号"),
            ContentCategory.Table => new(category) { FontSizeName = "小五" },
            _ => new(category),
        };

        private static ContentStyleRow Heading(ContentCategory category, string size) => new(category) { ChineseFont = "黑体", FontSizeName = size, Bold = true };
    }
}
