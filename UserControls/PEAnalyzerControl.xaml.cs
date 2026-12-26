using PersonalTools.PEAnalyzer;
using PersonalTools.PEAnalyzer.Models;
using PersonalTools.PEAnalyzer.Parsers;
using PersonalTools.Utils;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Section = (string Title, System.Collections.Generic.Dictionary<string, string> Info);

namespace PersonalTools.UserControls;

#pragma warning disable CA1515 // WPF
public partial class PEAnalyzerControl : UserControl, IFileAnalyzerView
#pragma warning restore CA1515
{
    private readonly AnalysisView analysis;
    private DependencyNode? selectedDependency;

    public PEAnalyzerControl()
    {
        InitializeComponent();
        analysis = CreateView();
    }

    private AnalysisView CreateView() => new(AnalysisTabs, LoadStatus);

    Action<string>? IFileAnalyzerView.InitialFailure { set => analysis.InitialFailure = value; }
    public Action<IReadOnlyList<string>>? FilesDropped { get; set; }

    private void Grid_PreviewDragOver(object sender, DragEventArgs e) => UiOperation.PreviewFileDrag(sender, e);
    private void PEAnalyzer_Drop(object sender, DragEventArgs e) => UiOperation.ForwardFileDrop(e, FilesDropped);

    void IFileAnalyzerView.InvalidatePendingLoad()
    {
        analysis.Cancel();
        ResetTree();
    }

    private void ClearSelectedDependency() => selectedDependency = null;

    public void LoadFile(string filePath) => LoadPEFile(filePath);

    public async void LoadPEFile(string filePath) => await LoadDisplayAsync(filePath).ConfigureAwait(true);

    private Task LoadDisplayAsync(string filePath)
    {
        ResetTree();
        return BeginAnalysis(filePath);
    }

    private void ResetTree()
    {
        ClearSelectedDependency();
        ReleaseTree();
    }

    private void ReleaseTree()
    {
        rootNode?.Cancel();
        UnbindRoot();
    }

    private void UnbindRoot()
    {
        rootNode = null;
        ClearTreeItems();
    }

    private void ClearTreeItems() => DependencyTree.ItemsSource = null;

    private DependencyNode? rootNode;
    private Task BeginAnalysis(string filePath) =>
        analysis.LoadAsync(LatestOperation.Bind(filePath, ReadDisplay), ApplyDisplay, DependencyNode.IsParseError);

    private static PeDisplay ReadDisplay(string path) => new(PEParser.ParsePEFile(path) ?? throw new BadImageFormatException("无效的 PE 文件。"));

    private void ApplyDisplay(PeDisplay file)
    {
        ShowDetails(file);
        ShowDependencies(file.Info);
    }

    private void ShowDetails(PeDisplay file)
    {
        ShowSections(file);
        ShowFunctionsAndIcons(file);
    }

    private void ShowSections(PeDisplay file)
    {
        ShowHeader(file.Header);
        ShowAdditionalInfo(file);
    }

    private void ShowAdditionalInfo(PeDisplay file)
    {
        SetMetadataStatus(file.Info);
        ShowAdditional(file.Additional);
    }

    private void SetMetadataStatus(PEInfo? info) => MetadataStatus.Text = info?.MetadataStatus;
    private void ShowHeader(List<Section> sections) => DisplaySections(HeaderInfoPanel, sections, false);
    private void ShowAdditional(List<Section> sections) => DisplaySections(AdditionalInfoPanel, sections, true);

    private void ShowFunctionsAndIcons(PeDisplay file)
    {
        ShowFunctions(file.Info);
        ShowIcons(file.Icons);
    }

    private void ShowIcons(IEnumerable<IconViewModel> icons) => IconsDataGrid.ItemsSource = icons;

    private void ShowDependencies(PEInfo info) => ShowDependencies(DependencyNode.CreateRoot(info));

    private void ShowDependencies(DependencyNode root)
    {
        rootNode = root;
        BindDependencyRoot(root);
    }

    private void BindDependencyRoot(DependencyNode root) => DependencyTree.ItemsSource = ExpandedRoot(root);

    private static DependencyNode[] ExpandedRoot(DependencyNode root)
    {
        root.IsExpanded = true;
        return [root];
    }

    private void DependencyNode_Expanded(object sender, RoutedEventArgs e) =>
        UiOperation.Use(GetDependency(e.OriginalSource), LoadDependency);

    private static DependencyNode? GetDependency(object source) => (source as TreeViewItem)?.DataContext as DependencyNode;

    private static async void LoadDependency(DependencyNode node) => await node.EnsureLoadedAsync().ConfigureAwait(true);

    private void DependencyTree_MouseDoubleClick(object sender, MouseButtonEventArgs e) =>
        UiOperation.Use(DependencyTree.SelectedItem as DependencyNode, SelectDependency);

    private async void SelectDependency(DependencyNode node) => await LoadSelectedDependencyAsync(node).ConfigureAwait(true);

    private Task LoadSelectedDependencyAsync(DependencyNode node)
    {
        selectedDependency = node;
        return ShowDependencyAsync(node);
    }

    private async Task ShowDependencyAsync(DependencyNode node)
    {
        await node.EnsureLoadedAsync().ConfigureAwait(true);
        ShowSelectedDependency(node);
    }

    private void ShowSelectedDependency(DependencyNode node)
    {
        if (ReferenceEquals(selectedDependency, node)) ShowFunctions(node.Info);
    }

    private void ShowFunctions(PEInfo? info)
    {
        ShowImports(info);
        ShowExports(info);
    }

    private void ShowImports(PEInfo? info)
    {
        ShowImportsRows(info);
        ShowImportsTitle(info);
    }

    private void ShowImportsRows(PEInfo? info) => ImportFunctionsGrid.ItemsSource = info?.ImportFunctions;
    private void ShowImportsTitle(PEInfo? info) => ImportGroup.Header = ImportHeading(info);
    private string ImportHeading(PEInfo? info) => info is null ? UnavailableHeading() : ImportTitle(info);
    private string UnavailableHeading() => selectedDependency is { } node ? $"导入：{node.UnavailableReason}" : ImportTitle(null);

    private static string ImportTitle(PEInfo? info) => info is null ? "导入" : $"{info.Imports.Summary}  {info.DelayImports.Summary}";

    private void ShowExports(PEInfo? info)
    {
        ShowNative(info);
        ShowManaged(info);
    }

    private void ShowNative(PEInfo? info)
    {
        ShowNativeRows(info);
        ShowNativeTitle(info);
    }

    private void ShowNativeRows(PEInfo? info) => ExportFunctionsGrid.ItemsSource = info?.ExportFunctions;
    private void ShowNativeTitle(PEInfo? info) => ExportTab.Header = info?.Exports.Summary ?? "原生导出";

    private void ShowManaged(PEInfo? info)
    {
        ShowManagedRows(info);
        ShowManagedTitle(info);
    }

    private void ShowManagedRows(PEInfo? info) => ManagedTypesGrid.ItemsSource = info?.ManagedPublicTypes;
    private void ShowManagedTitle(PEInfo? info) => ManagedTab.Header = info?.Managed.Summary ?? "CLR 公开类型";

    private static void DisplaySections(Panel target, List<Section> sections, bool showEmpty)
    {
        target.Children.Clear();
        AddSections(target, sections, showEmpty);
    }

    private static void AddSections(Panel target, List<Section> sections, bool showEmpty)
    {
        foreach (Section section in sections) target.Children.Add(CreateSection(section, showEmpty));
    }

    private static GroupBox CreateSection(Section section, bool showEmpty) => new()
    {
        Header = section.Title,
        Margin = new Thickness(0, 5, 0, 5),
        Content = CreateSectionBody(section.Info, showEmpty),
    };

    private static StackPanel CreateSectionBody(Dictionary<string, string> lines, bool showEmpty) =>
        PopulateSection(new StackPanel { Margin = new Thickness(5) }, lines, showEmpty);

    private static StackPanel PopulateSection(StackPanel panel, Dictionary<string, string> lines, bool showEmpty)
    {
        AddSectionLines(panel, lines, showEmpty);
        return panel;
    }

    private static void AddSectionLines(StackPanel panel, Dictionary<string, string> lines, bool showEmpty)
    {
        if (lines.Count == 0) AddEmptyLine(panel, showEmpty);
        else AddSectionLines(panel, lines);
    }

    private static void AddSectionLines(StackPanel panel, Dictionary<string, string> lines)
    {
        foreach (var line in lines) panel.Children.Add(SectionLine(line));
    }

    private static TextBlock SectionLine(KeyValuePair<string, string> line) => new()
    {
        Text = $"{line.Key}: {line.Value ?? "无"}",
        Margin = new Thickness(0, 2, 0, 2),
        TextWrapping = TextWrapping.Wrap,
    };

    private static void AddEmptyLine(Panel panel, bool showEmpty)
    {
        if (showEmpty) panel.Children.Add(EmptyLine());
    }

    private static TextBlock EmptyLine() => new()
    {
        Text = "未找到相关信息",
        Margin = new Thickness(0, 2, 0, 2),
        FontStyle = FontStyles.Italic,
        Foreground = Brushes.Gray,
    };

    private sealed class PeDisplay(PEInfo info)
    {
        public PEInfo Info { get; } = info;
        public List<Section> Header { get; } = PEHeaderPresenter.BuildHeaderSections(info);
        public List<Section> Additional { get; } = PEHeaderPresenter.BuildAdditionalSections(info);
        public IEnumerable<IconViewModel> Icons { get; } = ReadIcons(info);

        private static IconViewModel[] ReadIcons(PEInfo? info) => info?.Icons is { } icons ? ReadIcons(icons) : [];
        private static IconViewModel[] ReadIcons(List<IconInfo> icons) => icons.Select(IconImageFactory.TryCreate).OfType<IconViewModel>().ToArray();
    }
}
