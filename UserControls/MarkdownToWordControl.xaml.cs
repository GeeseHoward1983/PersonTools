using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using Microsoft.Win32;
using PersonalTools.MarkdownToWord;
using PersonalTools.MarkdownToWord.Models;
using PersonalTools.Utils;

namespace PersonalTools.UserControls;

#pragma warning disable CA1515 // WPF
public partial class MarkdownToWordControl : UserControl
#pragma warning restore CA1515
{
    private readonly DocxStyleSettings settings = DocxStyleSettingsStore.Load();
    private readonly LatestOperation loads = new();
    private string? currentMdPath;

    private string? BaseDirectory => Path.GetDirectoryName(currentMdPath);

    public MarkdownToWordControl()
    {
        InitializeComponent();
        ConfigureEditor();
    }

    private void ConfigureEditor()
    {
        BindStyles();
        Editor.Text = DefaultSample;
    }

    private void BindStyles()
    {
        BindSettings();
        BindStyleChoices();
    }

    private void BindSettings()
    {
        BindStyleRows();
        SetTocCheckBox();
    }

    private void BindStyleRows() => StyleGrid.ItemsSource = settings.Rows;

    private void BindStyleChoices()
    {
        BindFontColumns();
        FontSizeColumn.ItemsSource = DocxStyleOptions.FontSizeNames;
    }

    private void BindFontColumns()
    {
        BindChineseFonts();
        BindWesternFonts();
    }

    private void BindChineseFonts() => ChineseFontColumn.ItemsSource = DocxStyleOptions.ChineseFonts;
    private void BindWesternFonts() => WesternFontColumn.ItemsSource = DocxStyleOptions.WesternFonts;

    private void OpenFile_Click(object sender, RoutedEventArgs e) => UiOperation.PickFile(CreateOpenDialog(), LoadMarkdown);

    private static OpenFileDialog CreateOpenDialog() => new()
    {
        Filter = "Markdown 文件 (*.md;*.markdown)|*.md;*.markdown|所有文件 (*.*)|*.*",
    };

    private void OnPreviewDragOver(object sender, DragEventArgs e) => UiOperation.PreviewFileDrag(sender, e);
    private void OnDrop(object sender, DragEventArgs e) => UiOperation.WithDroppedFile(e, LoadMarkdown);

    private async void LoadMarkdown(string path) =>
        await loads.RunFileAsync(path, ReadMarkdown, ShowMarkdown, "打开文件失败").ConfigureAwait(true);

    private static MarkdownFile ReadMarkdown(string path) => new(Path.GetFullPath(path), ReadMarkdownText(path));

    private static string ReadMarkdownText(string path) => ReadMarkdownText(FileDropHelper.ReadDisplayBytes(path));

    private static string ReadMarkdownText(byte[] content)
    {
        using var reader = OpenText(content);
        return reader.ReadToEnd();
    }

    private static StreamReader OpenText(byte[] content) => new(new MemoryStream(content, writable: false));

    private void ShowMarkdown(MarkdownFile document)
    {
        if (IsLoaded) ApplyMarkdown(document);
    }

    private void ApplyMarkdown(MarkdownFile document)
    {
        AdoptPath(document.Path);
        ReplaceEditorText(document.Text);
    }

    private void AdoptPath(string path) => currentMdPath = path;

    private void ReplaceEditorText(string text)
    {
        Editor.Text = text;
        RefreshPreview(); // A different file can have identical text but different relative images.
    }

    private void SaveMd_Click(object sender, RoutedEventArgs e) => SaveMarkdown(currentMdPath);

    private void SaveMarkdown(string? path)
    {
        if (path is null) UiOperation.PickFile(CreateSaveMarkdownDialog(), SaveTo);
        else SaveTo(path);
    }

    private static SaveFileDialog CreateSaveMarkdownDialog() => new()
    {
        Filter = "Markdown 文件 (*.md)|*.md|所有文件 (*.*)|*.*",
        DefaultExt = ".md",
        AddExtension = true,
        FileName = "未命名.md",
    };

    private void SaveTo(string path) => UiOperation.Run(() => WriteMarkdown(path), UiOperation.IsFileError, "保存失败");

    private void WriteMarkdown(string path)
    {
        AtomicOutput.Write(path, WriteEditorText);
        CompleteSave(Path.GetFullPath(path));
    }

    private void WriteEditorText(string path) => File.WriteAllText(path, Editor.Text, Encoding.UTF8);

    private void CompleteSave(string fullPath)
    {
        SetSavedPath(fullPath);
        MessageHelper.ShowInfo($"已保存：{fullPath}");
    }

    private void SetSavedPath(string fullPath)
    {
        loads.Invalidate();
        UpdateMarkdownPath(fullPath);
    }

    private void UpdateMarkdownPath(string fullPath)
    {
        currentMdPath = fullPath;
        RefreshPreview();
    }

    private void ResetStyles_Click(object sender, RoutedEventArgs e) => ResetStyles(DocxStyleSettings.CreateDefault());

    private void ResetStyles(DocxStyleSettings defaults)
    {
        ReplaceSettings(defaults);
        SaveSettings();
    }

    private void ReplaceSettings(DocxStyleSettings defaults)
    {
        ReplaceStyleRows(defaults);
        SetGenerateToc(defaults.GenerateToc);
    }

    private void ReplaceStyleRows(DocxStyleSettings defaults)
    {
        settings.Rows.Clear();
        AddStyleRows(defaults.Rows);
    }

    private void AddStyleRows(IEnumerable<ContentStyleRow> rows)
    {
        foreach (ContentStyleRow row in rows) settings.Rows.Add(row);
    }

    private void SetGenerateToc(bool generate)
    {
        settings.GenerateToc = generate;
        SetTocCheckBox();
    }

    private void SetTocCheckBox() => GenerateTocCheckBox.IsChecked = settings.GenerateToc;

    private void GenerateToc_Click(object sender, RoutedEventArgs e)
    {
        SetGenerateToc(GenerateTocCheckBox.IsChecked == true);
        SaveSettings();
    }

    private void StyleGrid_CellEditEnding(object? sender, DataGridCellEditEndingEventArgs e) =>
        Dispatcher.BeginInvoke(new Action(SaveSettings), DispatcherPriority.Background);

    private void SaveSettings() => DocxStyleSettingsStore.Save(settings);

    private sealed record MarkdownFile(string Path, string Text);

    private const string DefaultSample =
        "# 示例标题\n\n这是正文，支持 **加粗**、*斜体* 与 `行内代码`。\n\n" +
        "## 二级标题\n\n| 列1 | 列2 |\n| --- | --- |\n| A | B |\n\n" +
        "拖入或打开一个 .md 文件，在左侧编辑、右侧预览，点击「导出 Word」或「导出 PDF」生成文件。\n";
}
