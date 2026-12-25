using PersonalTools.Utils;
using Microsoft.Win32;
using System.IO;
using System.Windows;
using System.Windows.Controls;

namespace PersonalTools.UserControls;

/// <summary>Hosts one analysis view per normalized file path.</summary>
#pragma warning disable CA1515 // WPF
public partial class FileTabHostControl : UserControl
#pragma warning restore CA1515
{
    private readonly Dictionary<string, AnalysisTab> openTabs = new(StringComparer.OrdinalIgnoreCase);

    public FileTabHostControl()
    {
        InitializeComponent();
        UpdateEmptyHint();
    }

    internal Func<IFileAnalyzerView>? AnalyzerFactory { get; set; }
    public string FileFilter { get; set; } = "All files (*.*)|*.*";

    public string EmptyHintText
    {
        get => EmptyHint.Text;
        set => EmptyHint.Text = value;
    }

    private void OpenFile_Click(object sender, RoutedEventArgs e) => PickFiles(CreateFilePicker());
    private OpenFileDialog CreateFilePicker() => new() { Filter = FileFilter, Multiselect = true };

    private void PickFiles(OpenFileDialog dialog)
    {
        if (dialog.ShowDialog() == true) OpenOrUpdateFiles(dialog.FileNames);
    }

    private void Exit_Click(object sender, RoutedEventArgs e) => Application.Current.MainWindow?.Close();
    private void Host_PreviewDragOver(object sender, DragEventArgs e) => UiOperation.PreviewFileDrag(sender, e);
    private void Host_Drop(object sender, DragEventArgs e) => UiOperation.ForwardFileDrop(e, OpenOrUpdateFiles);

    private const int TabLimit = 8;
    private void OpenOrUpdateFiles(IReadOnlyList<string> files)
    {
        ClearFailures();
        new OpenBatch(this).Open(files);
    }

    private void ClearFailures() => OpenFailures.Text = string.Empty;

    private sealed class OpenBatch(FileTabHostControl host)
    {
        private int skipped;
        public void Open(IReadOnlyList<string> files)
        {
            foreach (string path in files) Visit(path);
            ReportSkipped();
        }

        private void ReportSkipped()
        {
            if (skipped > 0) ReportLimit();
        }

        private void Visit(string path)
        {
            if (host.AtCapacity(path)) skipped++;
            else host.OpenOrUpdate(path);
        }

        private void ReportLimit() => MessageHelper.ShowWarning($"每个分析器最多打开 {TabLimit} 个页签，已跳过 {skipped} 个文件。");
    }

    private bool AtCapacity(string file) => openTabs.Count >= TabLimit && !IsOpen(file);
    private bool IsOpen(string file) => openTabs.ContainsKey(TryFullPath(file) ?? string.Empty);

    private void OpenOrUpdate(string path) => UiOperation.Use(TryFullPath(path), OpenIfAvailable);
    private void OpenIfAvailable(string path)
    {
        if (openTabs.ContainsKey(path) || File.Exists(path)) OpenNormalizedFile(path);
    }

    private static string? TryFullPath(string path) => OperationGuard.Run(() => Path.GetFullPath(path), InvalidPath);

    private static string? InvalidPath(Exception error) => error is ArgumentException or NotSupportedException
        ? null : OperationGuard.Rethrow<string?>(error);

    private void OpenNormalizedFile(string path) => UiOperation.Use(GetOrCreate(path), LoadTab);
    private AnalysisTab? GetOrCreate(string path) => openTabs.TryGetValue(path, out var tab) ? tab : CreateTab(path, AnalyzerFactory);
    private AnalysisTab? CreateTab(string path, Func<IFileAnalyzerView>? factory) => factory is null ? null : CreateWithinLimit(path, factory);
    private AnalysisTab? CreateWithinLimit(string path, Func<IFileAnalyzerView> factory) => openTabs.Count < TabLimit ? CreateTab(path, factory()) : null;

    private AnalysisTab CreateTab(string path, IFileAnalyzerView view) => AttachTab(CreateTabModel(path, view));

    private AnalysisTab AttachTab(AnalysisTab tab)
    {
        RegisterCallbacks(tab);
        return RegisterTab(tab);
    }

    private void RegisterCallbacks(AnalysisTab tab)
    {
        RegisterFileDrops(tab.View);
        RegisterFailureHandler(tab);
    }

    private void RegisterFailureHandler(AnalysisTab tab) => tab.View.InitialFailure = FailureHandler(tab.Path);

    private Action<string> FailureHandler(string path) => message => OpenFailed(path, message);

    private void OpenFailed(string path, string message)
    {
        CloseTab(path);
        AppendFailure(path, message);
    }

    private void AppendFailure(string path, string message) => OpenFailures.Text += $"{path}：{message}\n";

    private void RegisterFileDrops(IFileAnalyzerView view) => view.FilesDropped = OpenOrUpdateFiles;

    private AnalysisTab CreateTabModel(string path, IFileAnalyzerView view) => new(path, view, BuildTab(path, view));

    private TabItem BuildTab(string path, IFileAnalyzerView view) => new()
    {
        ToolTip = path,
        Tag = path,
        Content = view,
        Header = Path.GetFileName(path),
        HeaderTemplate = TabHeaderTemplate,
    };

    private DataTemplate TabHeaderTemplate => (DataTemplate)Resources["FileTabHeader"];

    private AnalysisTab RegisterTab(AnalysisTab tab)
    {
        IndexTab(tab);
        return AddTabItem(tab);
    }

    private void IndexTab(AnalysisTab tab) => openTabs.Add(tab.Path, tab);

    private AnalysisTab AddTabItem(AnalysisTab tab)
    {
        AddTabItem(tab.Item);
        return tab;
    }

    private void AddTabItem(TabItem item) => FileTabs.Items.Add(item);

    private void LoadTab(AnalysisTab tab)
    {
        ShowTab(tab);
        tab.View.LoadFile(tab.Path);
    }

    private void ShowTab(AnalysisTab tab)
    {
        FileTabs.SelectedItem = tab.Item;
        UpdateEmptyHint();
    }

    private void CloseTab_Click(object sender, RoutedEventArgs e) => UiOperation.Use(TabPath(sender), CloseTab);
    private static string? TabPath(object sender) => ((sender as Button)?.Tag as TabItem)?.Tag as string;

    private void CloseTab(string path)
    {
        if (openTabs.Remove(path, out var tab)) RemoveTabItem(tab);
    }

    private void RemoveTabItem(AnalysisTab tab)
    {
        Deactivate(tab.View);
        RemoveTabItem(tab.Item);
    }

    private static void Deactivate(IFileAnalyzerView view)
    {
        UnregisterCallbacks(view);
        view.InvalidatePendingLoad();
    }

    private static void UnregisterFileDrops(IFileAnalyzerView view) => view.FilesDropped = null;

    private static void UnregisterCallbacks(IFileAnalyzerView view)
    {
        UnregisterFileDrops(view);
        view.InitialFailure = null;
    }

    private void RemoveTabItem(TabItem item)
    {
        RemoveTabFromHost(item);
        UpdateEmptyHint();
    }

    private void RemoveTabFromHost(TabItem item) => FileTabs.Items.Remove(item);

    private void UpdateEmptyHint() => EmptyHint.Visibility = UiOperation.VisibleWhen(openTabs.Count == 0);
    private sealed record AnalysisTab(string Path, IFileAnalyzerView View, TabItem Item);
}
