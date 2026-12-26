using System.ComponentModel;

namespace PersonalTools.MarkdownToWord.Models
{
    /// <summary>
    /// 单个内容类别的可编辑导出样式行：供 <c>DataGrid</c> 双向绑定，并被 OOXML 生成层读取。
    /// 中西文分槽（<see cref="ChineseFont"/>/<see cref="WesternFont"/>）对应同一 run 的 eastAsia/ascii 字体。
    /// </summary>
    internal sealed class ContentStyleRow : INotifyPropertyChanged
    {
        public ContentStyleRow(ContentCategory category)
        {
            Category = category;
        }

        /// <summary>所属内容类别（不参与编辑）。</summary>
        public ContentCategory Category { get; }

        /// <summary>类别中文显示名（供表格首列展示）。</summary>
        public string DisplayName => GetDisplayName(Category);

        private string chineseFont = "宋体";
        public string ChineseFont
        {
            get => chineseFont;
            set => SetField(ref chineseFont, value, nameof(ChineseFont));
        }

        private string westernFont = "Times New Roman";
        public string WesternFont
        {
            get => westernFont;
            set => SetField(ref westernFont, value, nameof(WesternFont));
        }

        private string fontSizeName = "五号";
        public string FontSizeName
        {
            get => fontSizeName;
            set => SetField(ref fontSizeName, value, nameof(FontSizeName));
        }

        private bool bold;
        public bool Bold
        {
            get => bold;
            set => SetField(ref bold, value, nameof(Bold));
        }

        private bool underline;
        public bool Underline
        {
            get => underline;
            set => SetField(ref underline, value, nameof(Underline));
        }

        // 首行缩进字数（汉字数）。0 表示不缩进；正文默认 0（用户可在样式设置中调整）。
        private double firstLineIndentChars;
        public double FirstLineIndentChars
        {
            get => firstLineIndentChars;
            set
            {
                if (IsValidIndent(value)) SetIndent(value);
            }
        }

        internal const int MaxIndent = 99;
        internal static bool IsValidIndent(double value) => value is >= 0 and <= MaxIndent;

        // Word 的 firstLineChars 单位是百分之一字；持久化与导出使用同一精度。
        private void SetIndent(double value) => SetField(ref firstLineIndentChars, Math.Round(value * 100) / 100, nameof(FirstLineIndentChars));

        internal static ContentStyleRow CreateFixedTitle(string size) => new(ContentCategory.Heading1)
        {
            ChineseFont = "黑体",
            FontSizeName = size,
            Bold = true,
        };

        /// <summary>当前字号名对应的 OOXML 半磅值。</summary>
        public int HalfPoint => DocxStyleOptions.HalfPoint(FontSizeName);

        /// <summary>
        /// 复制出一份独立的样式行（同类别、同字段值）。用于导出前在 UI 线程冻结快照，
        /// 让后台 OOXML 生成读到的是不可变副本，避免与 DataGrid 的并发编辑发生数据竞争。
        /// </summary>
        public ContentStyleRow Clone() => ClearListeners((ContentStyleRow)MemberwiseClone());

        private static ContentStyleRow ClearListeners(ContentStyleRow clone)
        {
            clone.PropertyChanged = null;
            return clone;
        }

        private static string GetDisplayName(ContentCategory category) => category switch
        {
            ContentCategory.Heading1 => "一级标题",
            ContentCategory.Heading2 => "二级标题",
            ContentCategory.Heading3 => "三级标题",
            ContentCategory.Heading4 => "四级标题",
            ContentCategory.Body => "正文",
            ContentCategory.Table => "表格",
            _ => category.ToString(),
        };

        public event PropertyChangedEventHandler? PropertyChanged;

        private void SetField<T>(ref T field, T value, string propertyName)
        {
            if (!Equals(field, value)) Update(ref field, value, propertyName);
        }

        private void Update<T>(ref T field, T value, string? name)
        {
            field = value;
            Notify(name);
        }

        private void Notify(string? name) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
    }
}
