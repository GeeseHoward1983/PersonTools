using PersonalTools.ELFAnalyzer.Models;
using PersonalTools.Utils;
using System.IO;
using System.Windows;
using System.Windows.Controls;

namespace PersonalTools.UserControls;

#pragma warning disable CA1515 // WPF
public partial class ELFAnalyzerControl : UserControl, IFileAnalyzerView
#pragma warning restore CA1515
{
    private readonly AnalysisView analysis;

    public ELFAnalyzerControl()
    {
        InitializeComponent();
        analysis = CreateView();
    }

    private AnalysisView CreateView() => new(AnalysisTabs, LoadStatus);

    public Action<IReadOnlyList<string>>? FilesDropped { get; set; }

    private void Grid_PreviewDragOver(object sender, DragEventArgs e) => UiOperation.PreviewFileDrag(sender, e);
    private void ELFAnalyzerTab_Drop(object sender, DragEventArgs e) => UiOperation.ForwardFileDrop(e, FilesDropped);

    void IFileAnalyzerView.InvalidatePendingLoad() => analysis.Cancel();

    public void LoadFile(string filePath) => AnalyzeELFFile(filePath);

    public async void AnalyzeELFFile(string filePath) => await LoadDisplayAsync(filePath).ConfigureAwait(true);

    private Task LoadDisplayAsync(string filePath) =>
        analysis.LoadAsync(LatestOperation.Bind(filePath, ElfDisplayData.Read), ApplyDisplayData, IsElfReadError);

    private static bool IsElfReadError(Exception ex) => UiOperation.IsFileError(ex) || IsInvalidElf(ex);
    private static bool IsInvalidElf(Exception ex) => ex is AnalysisLimitException or ArgumentException or FormatException or InvalidDataException or ArithmeticException or IndexOutOfRangeException;

    private void ApplyDisplayData(ElfDisplayData data)
    {
        ApplyHeaders(data);
        ApplyOptionalTabs(data);
    }

    private void ApplyHeaders(ElfDisplayData data)
    {
        ShowFileHeader(data);
        ShowLayout(data);
    }

    private void ShowFileHeader(ElfDisplayData data)
    {
        SetHeader(data.HeaderInfo);
        SetInterpreter(data.Interpreter);
    }

    private void SetHeader(string text) => ELFHeaderInfoControl.SetELFHeaderInfo(text);
    private void SetInterpreter(string text) => ELFHeaderInfoControl.SetInterpreterInfo(text);

    private void ShowLayout(ElfDisplayData data)
    {
        ShowHeaderTables(data);
        ELFSectionToSegmentMappingControl.SetSectionToSegmentInfo(data.SectionToSegment);
    }

    private void ShowHeaderTables(ElfDisplayData data)
    {
        SetProgramHeaders(data.ProgramHeaders);
        SetSectionHeaders(data.SectionHeaders);
    }

    private void SetProgramHeaders(List<ProgramHeaderInfo> values) => ELFProgramHeaderControl.SetProgramHeadersData(values);
    private void SetSectionHeaders(List<ELFSectionHeaderInfo> values) => ELFSectionHeaderControl.SetSectionHeadersData(values);

    private void ApplyOptionalTabs(ElfDisplayData data)
    {
        ShowLinkerTabs(data);
        ShowMetadataTabs(data);
    }

    private void ShowLinkerTabs(ElfDisplayData data)
    {
        ShowSymbolTabs(data);
        ShowDynamicTabs(data);
    }

    private void ShowSymbolTabs(ElfDisplayData data)
    {
        SetSymbolTable(data.SymbolTable);
        SetDynamicSymbols(data.DynsymTable);
    }

    private void SetSymbolTable(List<ELFSymbolTableInfo> values) => SetListTab(ELFSymbolTableTabItem, ELFSymbolTableControl.SetSymbolTableData, values);
    private void SetDynamicSymbols(List<ELFSymbolTableInfo> values) => SetListTab(ELFDynsymTabItem, ELFDynsymControl.SetDynsymData, values);

    private void ShowDynamicTabs(ElfDisplayData data)
    {
        ShowDynamicAndVersions(data);
        ShowRelocationsAndGot(data);
    }

    private void ShowDynamicAndVersions(ElfDisplayData data)
    {
        SetDynamicSection(data.DynamicSection);
        ShowVersionTabs(data);
    }

    private void SetDynamicSection(List<ELFDynamicSectionInfo> values) => SetListTab(ELFDynamicSectionTabItem, ELFDynamicSectionControl.SetDynamicSectionData, values);

    private void ShowVersionTabs(ElfDisplayData data)
    {
        SetVersionSymbols(data.VersionSymbolInfo);
        ShowVersions(data);
    }

    private void ShowVersions(ElfDisplayData data)
    {
        SetVersionDependencies(data.VersionDependencyInfo);
        SetDefinitions(data.VersionDefinitionInfo);
    }

    private void SetDefinitions(string text) => VersionDefinitions.SetVersionDependencyInfo(DefinitionText(text));
    private static string DefinitionText(string text) => text.Length == 0 ? "无 GNU 版本定义" : text;

    private void SetVersionSymbols(string text) => ELFVersionSymbolInfoControl.SetVersionSymbolInfo(text);
    private void SetVersionDependencies(string text) => SetTextTab(ELFVersionDependencyInfoTabItem, ELFVersionDependencyInfoControl.SetVersionDependencyInfo, text);

    private void ShowRelocationsAndGot(ElfDisplayData data)
    {
        ShowRelocations(data);
        ShowGot(data);
    }

    private void ShowRelocations(ElfDisplayData data)
    {
        SetDynamicRelocations(data.RelaDyn);
        SetPltRelocations(data.RelaPlt);
    }

    private void SetDynamicRelocations(List<ELFRelocationInfo> values) => SetListTab(ELFRelaDynTabItem, ELFRelocationControl.SetRelaDynData, values);
    private void SetPltRelocations(List<ELFRelocationInfo> values) => SetListTab(ELFRelaPltTabItem, ELFPltRelocationControl.SetRelaPltData, values);

    private void ShowGot(ElfDisplayData data)
    {
        ShowGotTab(data.Got);
        ShowGotPltTab(data.GotPlt);
    }

    private void ShowGotTab(List<ELFGotInfo> data) => SetListTab(ELFGotTabItem, ELFGotControl.SetGotData, data);
    private void ShowGotPltTab(List<ELFGotInfo> data) => SetListTab(ELFGotPltTabItem, ELFGotPltControl.SetGotData, data);

    private void ShowMetadataTabs(ElfDisplayData data)
    {
        ShowNotesAndAttributes(data);
        ShowExceptionIndex(data.ExidxInfo);
    }

    private void ShowNotesAndAttributes(ElfDisplayData data)
    {
        SetNotes(data.NoteInfo);
        SetAttributes(data.AttributeInfo);
    }

    private void SetNotes(string text) => SetTextTab(ELFNoteInfoTabItem, ELFNoteInfoControl.SetNoteInfo, text);
    private void SetAttributes(string text) => SetTextTab(ELFAttributeInfoTabItem, ELFAttributeInfoControl.SetAttributeInfo, text);

    private void ShowExceptionIndex(string text) => SetTab(ELFExidxInfoTabItem, ELFExidxInfoControl.SetExidxInfo, text, HasExceptionIndex(text));

    private static bool HasExceptionIndex(string text) => !string.IsNullOrEmpty(text) && !IsMissingExceptionIndex(text);
    private static bool IsMissingExceptionIndex(string text) => text.Contains("There are no exception index entries", StringComparison.Ordinal);

    private static void SetTextTab(TabItem tab, Action<string> show, string text) => SetTab(tab, show, text, !string.IsNullOrEmpty(text));
    private static void SetListTab<T>(TabItem tab, Action<List<T>> show, List<T> values) => SetTab(tab, show, values, values.Count > 0);

    private static void SetTab<T>(TabItem tab, Action<T> show, T value, bool visible)
    {
        show(value);
        SetTabVisibility(tab, visible);
    }

    private static void SetTabVisibility(TabItem tab, bool visible) => tab.Visibility = UiOperation.VisibleWhen(visible);
}
