using System.IO;
using System.Runtime.CompilerServices;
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
    private Encoding documentEncoding = MarkdownTextFile.DefaultEncoding;
    private MarkdownRevision? savedRevision;
    private bool displayDirty;
    private string savedText = string.Empty;
    private bool IsDirty => !string.Equals(Editor.Text, savedText, StringComparison.Ordinal);

    private string? BaseDirectory => Path.GetDirectoryName(currentMdPath);

    public MarkdownToWordControl()
    {
        InitializeComponent();
        ConfigureEditor();
    }

    private void ConfigureEditor()
    {
        BindStyles();
        ApplyMarkdown(new MarkdownTextFile(string.Empty, DefaultSample, MarkdownTextFile.DefaultEncoding));
    }

    private void BindStyles()
    {
        BindSettings();
        BindStyleChoices();
    }

    private void BindSettings()
    {
        BindStyleRows();
        RefreshOptions();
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

    private void LoadMarkdown(string path)
    {
        loads.Invalidate();
        if (ConfirmLeaveDocument()) BeginLoad(path);
    }

    private async void BeginLoad(string path) => await ReadMarkdown(path, LegacyEncoding.IsChecked == true).ConfigureAwait(true);
    private Task ReadMarkdown(string path, bool legacy) => ObserveLoad(StartLoad(path, legacy).ConfigureAwait(true));

    private Task ObserveLoad(ConfiguredTaskAwaitable loading)
    {
        UpdateExportAvailability();
        return FinishLoading(loading);
    }

    private async Task FinishLoading(ConfiguredTaskAwaitable loading)
    {
        try { await loading; }
        finally { UpdateExportAvailability(); }
    }

    private void UpdateExportAvailability() => ExportActions.IsEnabled = !loads.IsRunning;

    private Task StartLoad(string path, bool legacy) => loads.RunPathAsync(path,
        Reader(legacy), ApplyMarkdown, IsMarkdownReadError, LoadError(legacy));
    private static Func<string, MarkdownTextFile> Reader(bool legacy) => candidate => MarkdownTextFile.Read(candidate, legacy);

    private static string LoadError(bool legacy) => legacy ? "无法按 GB18030/BOM 打开文件" : "打开失败（要求有效 UTF-8/BOM；旧中文文档可选择 GB18030 重试）";
    private static bool IsMarkdownReadError(Exception error) => UiOperation.IsFileError(error) || error is ArgumentException;

    private void ApplyMarkdown(MarkdownTextFile document)
    {
        AdoptDocument(document);
        ReplaceEditorText(document.Text);
    }

    private void AdoptDocument(MarkdownTextFile document)
    {
        savedRevision = document.Revision;
        SetOrigin(document);
    }

    private void SetOrigin(MarkdownTextFile document)
    {
        (currentMdPath, documentEncoding) = (document.FilePath, document.Encoding);
    }

    private void ReplaceEditorText(string text)
    {
        Editor.Text = text;
        AcceptChanges();
    }

    private void AcceptChanges()
    {
        MarkSaved();
        InvalidatePreview();
    }

    private void MarkSaved()
    {
        savedText = Editor.Text;
        ShowDirty(false);
    }

    private void OnEditorChanged()
    {
        loads.Invalidate();
        if (!displayDirty) ShowDirty(true);
    }

    private void ShowDirty(bool dirty)
    {
        displayDirty = dirty;
        UpdateDocumentStatus();
    }

    private void UpdateDocumentStatus() => DocumentStatus.Text = DocumentLabel(currentMdPath ?? "未命名.md");
    private string DocumentLabel(string path) => $"{path} · {documentEncoding.WebName}{(displayDirty ? " · 未保存" : "")}";

    internal bool ConfirmLeaveDocument() => !IsDirty || ConfirmDirtyDocument();

    private bool ConfirmDirtyDocument() => ApplyLeaveChoice(AskToSave());

    private static MessageBoxResult AskToSave() => MessageBox.Show("当前 Markdown 已修改。离开前保存？", "未保存编辑",
        MessageBoxButton.YesNoCancel, MessageBoxImage.Warning, MessageBoxResult.Cancel);

    private bool ApplyLeaveChoice(MessageBoxResult choice) => choice switch
    {
        MessageBoxResult.Yes => SaveMarkdown(currentMdPath),
        MessageBoxResult.No => true,
        _ => false,
    };

    private void SaveMd_Click(object sender, RoutedEventArgs e) => SaveMarkdown(currentMdPath);
    private void SaveAsMd_Click(object sender, RoutedEventArgs e) => SaveMarkdown(null);

    private bool SaveMarkdown(string? path)
    {
        loads.Invalidate();
        return ChooseDestination(WritablePath(path));
    }

    private static string? WritablePath(string? path) => path != null && MarkdownTextFile.IsMarkdownPath(path) ? path : null;

    private bool ChooseDestination(string? path) => path is null ? SaveAsUtf8(PickSavePath()) : TrySave(path, documentEncoding);
    private bool SaveAsUtf8(string? path) => path is not null && TrySave(path, MarkdownTextFile.DefaultEncoding);
    private static string? PickSavePath() => PickSavePath(CreateSaveMarkdownDialog());
    private static string? PickSavePath(SaveFileDialog dialog) => dialog.ShowDialog() == true ? dialog.FileName : null;

    private static SaveFileDialog CreateSaveMarkdownDialog() => new()
    {
        Filter = "Markdown 文件 (*.md;*.markdown)|*.md;*.markdown",
        DefaultExt = ".md",
        AddExtension = true,
        FileName = "未命名.md",
    };

    private bool TrySave(string path, Encoding encoding) => TrySave(new MarkdownTextFile(path, Editor.Text, encoding));
    private bool TrySave(MarkdownTextFile document) => OperationGuard.Run(() => WriteMarkdown(document), ReportSaveError);

    private static bool ReportSaveError(Exception error)
    {
        return IsMarkdownReadError(error) ? ShowSaveFailure(error) : OperationGuard.Rethrow<bool>(error);
    }

    private static bool ShowSaveFailure(Exception error)
    {
        UiOperation.Report("保存失败（原文件未覆盖）", error);
        return false;
    }

    private bool WriteMarkdown(MarkdownTextFile document)
    {
        SaveDocument(document);
        return true;
    }

    private void SaveDocument(MarkdownTextFile document)
    {
        document.SaveAgainst(savedRevision);
        Saved(document);
    }

    private void Saved(MarkdownTextFile document)
    {
        AdoptDocument(document);
        AcceptChanges();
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
        ResetOptions(defaults);
    }

    private void ResetOptions(DocxStyleSettings defaults)
    {
        SetNumbering(defaults.StripHeadingNumbers);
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
        RefreshOptions();
    }

    private void RefreshOptions()
    {
        SetTocCheckBox();
        SetNumberingCheckBox();
    }

    private void SetTocCheckBox() => GenerateTocCheckBox.IsChecked = settings.GenerateToc;
    private void SetNumberingCheckBox() => StripNumbers.IsChecked = settings.StripHeadingNumbers;
    private void SetNumbering(bool strip) => settings.StripHeadingNumbers = strip;

    private void StripNumbers_Click(object sender, RoutedEventArgs e)
    {
        SetNumbering(StripNumbers.IsChecked == true);
        SaveSettings();
    }

    private void GenerateToc_Click(object sender, RoutedEventArgs e)
    {
        SetGenerateToc(GenerateTocCheckBox.IsChecked == true);
        SaveSettings();
    }

    private void StyleGrid_CellEditEnding(object? sender, DataGridCellEditEndingEventArgs e) =>
        Dispatcher.BeginInvoke(new Action(SaveSettings), DispatcherPriority.Background);

    private void SaveSettings() => DocxStyleSettingsStore.Save(settings);

    private const string DefaultSample =
        "# 示例标题\n\n这是正文，支持 **加粗**、*斜体* 与 `行内代码`。\n\n" +
        "## 二级标题\n\n| 列1 | 列2 |\n| --- | --- |\n| A | B |\n\n" +
        "拖入或打开一个 .md 文件，在左侧编辑、右侧预览，点击「导出 Word」或「导出 PDF」生成文件。\n";
}
