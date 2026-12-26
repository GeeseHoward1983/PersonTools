using System.IO;
using System.Text.Json;

namespace PersonalTools.MarkdownToWord.Models
{
    /// <summary>
    /// 导出样式配置的轻量持久化：读写 <c>%AppData%/PersonalTools/md2word-style.v2.json</c>。
    /// 本项目无 Properties/Settings 基础设施，故用 System.Text.Json 自带序列化。
    /// 仅持久化「可编辑字段」，加载时在默认配置上做覆盖，对新增类别向前兼容。
    /// </summary>
    internal sealed class DocxStyleSettingsStore(string directory)
    {
        private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };

        private static string SettingsDir => Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "PersonalTools");

        private string SettingsPath => Path.Combine(directory, "md2word-style.v2.json");

        // 旧版本文件名（v2 之前）：仅用于一次性迁移，不再写入
        private string LegacySettingsPath => Path.Combine(directory, "md2word-style.json");

        /// <summary>加载样式配置；文件缺失/损坏时回退默认配置。</summary>
        public static DocxStyleSettings Load() => new DocxStyleSettingsStore(SettingsDir).Read();
        public static void Save(DocxStyleSettings settings) => new DocxStyleSettingsStore(SettingsDir).Write(settings);

        internal DocxStyleSettings Read() => new SettingsLoad(this).Run();
        private sealed class SettingsLoad(DocxStyleSettingsStore store)
        {
            private DocxStyleSettings? settings;
            internal DocxStyleSettings Run()
            {
                Recover(Read, "加载");
                return Result;
            }
            private DocxStyleSettings Result => settings ?? DocxStyleSettings.CreateDefault();
            private void Read() => settings = store.LoadAvailable();
        }

        private static void Recover(Action operation, string action)
        {
            try { operation(); }
            catch (Exception ex) when (ReportSettingsError(ex, action)) { }
        }

        private static bool ReportSettingsError(Exception ex, string action) => IsSettingsError(ex) && LogError(action, ex);

        private DocxStyleSettings LoadAvailable() => File.Exists(SettingsPath) ? ReadSettings(SettingsPath, false) : ReadLegacy();
        private DocxStyleSettings ReadLegacy() => File.Exists(LegacySettingsPath) ? ReadSettings(LegacySettingsPath, true) : DocxStyleSettings.CreateDefault();

        private DocxStyleSettings ReadSettings(string path, bool migrate)
        {
            return Deserialize(File.ReadAllText(path)) is { } saved ? Restore(saved.ToSettings(), migrate) : DocxStyleSettings.CreateDefault();
        }

        private static PersistedSettings? Deserialize(string json) => JsonSerializer.Deserialize<PersistedSettings>(json);

        private DocxStyleSettings Restore(DocxStyleSettings settings, bool migrate)
        {
            if (migrate) Write(settings);
            return settings;
        }

        private static bool IsSettingsError(Exception ex) => ex is IOException or UnauthorizedAccessException or JsonException or ArgumentException;
        private static bool LogError(string action, Exception ex)
        {
            PersonalTools.Utils.AppLogger.Log($"{action} Markdown 导出样式失败: {ex.Message}");
            return true;
        }

        internal void Write(DocxStyleSettings settings)
        {
            Recover(() => SaveFile(settings), "保存");
        }

        private void SaveFile(DocxStyleSettings settings)
        {
            Directory.CreateDirectory(directory);
            WriteJson(Serialize(settings));
        }

        private void WriteJson(string json) => AtomicOutput.Write(SettingsPath, temp => File.WriteAllText(temp, json));

        private static string Serialize(DocxStyleSettings settings) => JsonSerializer.Serialize(PersistedSettings.From(settings), JsonOptions);

        private static string OrDefault(string? value, string fallback) => string.IsNullOrWhiteSpace(value) ? fallback : value;

        private static string CategoryName(ContentStyleRow row) => row.Category.ToString();

        private static PersistedRow FromRow(ContentStyleRow row) => new()
        {
            ChineseFont = row.ChineseFont,
            WesternFont = row.WesternFont,
            FontSizeName = row.FontSizeName,
            Bold = row.Bold,
            Underline = row.Underline,
            FirstLineIndentChars = row.FirstLineIndentChars,
        };

        // 仅含可编辑字段的持久化 DTO
        private sealed class PersistedSettings
        {
            public bool StripHeadingNumbers { get; set; }
            public bool GenerateToc { get; set; } = true;
            public Dictionary<string, PersistedRow>? Rows { get; set; }

            internal static PersistedSettings From(DocxStyleSettings settings) => new()
            {
                GenerateToc = settings.GenerateToc,
                StripHeadingNumbers = settings.StripHeadingNumbers,
                Rows = MapRows(settings),
            };

            private static Dictionary<string, PersistedRow> MapRows(DocxStyleSettings settings) => settings.Rows.ToDictionary(CategoryName, FromRow);

            internal DocxStyleSettings ToSettings()
            {
                return DocxStyleSettings.FromRows(DocxStyleSettings.CreateDefault().Rows.Select(RestoreRow), GenerateToc).WithNumbering(StripHeadingNumbers);
            }

            private ContentStyleRow RestoreRow(ContentStyleRow row) => Rows?.GetValueOrDefault(CategoryName(row))?.Merge(row) ?? row;
        }

        private sealed class PersistedRow
        {
            // 可空区分“旧 JSON 缺失字段”和“用户显式关闭加粗/缩进”。
            public string? ChineseFont { get; set; }
            public string? WesternFont { get; set; }
            public string? FontSizeName { get; set; }
            public bool? Bold { get; set; }
            public bool? Underline { get; set; }
            public double? FirstLineIndentChars { get; set; }

            internal ContentStyleRow Merge(ContentStyleRow defaults) => Apply(defaults.Category, Fonts(defaults), Layout(defaults));

            private (string Chinese, string Western, string Size) Fonts(ContentStyleRow row) =>
                (OrDefault(ChineseFont, row.ChineseFont), OrDefault(WesternFont, row.WesternFont), OrDefault(FontSizeName, row.FontSizeName));

            private (bool Bold, bool Underline, double Indent) Layout(ContentStyleRow row) =>
                (Bold ?? row.Bold, Underline ?? row.Underline, Indentation(row));

            private double Indentation(ContentStyleRow row) => row.Category == ContentCategory.Body ? BodyIndent(row) : 0;

            // 旧设置曾允许越界值，按原先实际导出的缩进恢复，保留同一配置中的其他选项。
            private double BodyIndent(ContentStyleRow row) => FirstLineIndentChars is double value && double.IsFinite(value)
                ? Math.Clamp(value, 0, ContentStyleRow.MaxIndent) : row.FirstLineIndentChars;

            private static ContentStyleRow Apply(ContentCategory category, (string Chinese, string Western, string Size) fonts,
                (bool Bold, bool Underline, double Indent) layout) => new(category)
            {
                ChineseFont = fonts.Chinese, WesternFont = fonts.Western, FontSizeName = fonts.Size,
                Bold = layout.Bold, Underline = layout.Underline, FirstLineIndentChars = layout.Indent,
            };
        }
    }
}
