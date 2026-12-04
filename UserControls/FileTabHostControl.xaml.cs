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

    private void Exit_Click(object sender, RoutedEventArgs e) => Application.Current.Shutdown();
    private void Host_PreviewDragOver(object sender, DragEventArgs e) => UiOperation.PreviewFileDrag(sender, e);
    private void Host_Drop(object sender, DragEventArgs e) => UiOperation.ForwardFileDrop(e, OpenOrUpdateFiles);

    private void OpenOrUpdateFiles(IReadOnlyList<string> files)
    {
        foreach (string file in files) OpenOrUpdate(file);
    }

    private void OpenOrUpdate(string path) => UiOperation.Use(NormalizeFile(path), OpenNormalizedFile);
    private static string? NormalizeFile(string path) => ExistingFile(TryFullPath(path));
    private static string? ExistingFile(string? path) => File.Exists(path) ? path : null;

    private static string? TryFullPath(string path) => OperationGuard.Run(() => Path.GetFullPath(path), InvalidPath);

    private static string? InvalidPath(Exception error) => error is ArgumentException or NotSupportedException
        ? null : OperationGuard.Rethrow<string?>(error);

    private void OpenNormalizedFile(string path) => UiOperation.Use(GetOrCreate(path), LoadTab);
    private AnalysisTab? GetOrCreate(string path) => openTabs.TryGetValue(path, out var tab) ? tab : CreateTab(path, AnalyzerFactory);
    private AnalysisTab? CreateTab(string path, Func<IFileAnalyzerView>? factory) => factory is null ? null : CreateTab(path, factory());

    private AnalysisTab CreateTab(string path, IFileAnalyzerView view)
    {
        RegisterFileDrops(view);
        return RegisterTab(CreateTabModel(path, view));
    }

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
        UnregisterFileDrops(view);
        view.InvalidatePendingLoad();
    }

    private static void UnregisterFileDrops(IFileAnalyzerView view) => view.FilesDropped = null;

    private void RemoveTabItem(TabItem item)
    {
        RemoveTabFromHost(item);
        UpdateEmptyHint();
    }

    private void RemoveTabFromHost(TabItem item) => FileTabs.Items.Remove(item);

    private void UpdateEmptyHint() => EmptyHint.Visibility = UiOperation.VisibleWhen(openTabs.Count == 0);
    private sealed record AnalysisTab(string Path, IFileAnalyzerView View, TabItem Item);
}
