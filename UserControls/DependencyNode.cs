using PersonalTools.PEAnalyzer.Models;
using PersonalTools.PEAnalyzer.Parsers;
using PersonalTools.Utils;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.IO;

namespace PersonalTools.UserControls;

/// <summary>Lazy dependency model. Publish bound state only on the UI thread.</summary>
internal sealed class DependencyNode : INotifyPropertyChanged
{
    private const int MaxDepth = 16;
    private readonly Location location;
    private DependencySnapshots? snapshots;
    private DependencySnapshots Snapshots => snapshots ??= new(TryParsePE);
    private readonly LatestOperation loading = new();
    private Task? loadTask;
    private string? loadError;

    private DependencyNode(Location location)
    {
        this.location = location;
        AddPlaceholder();
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    public string Name => location.Name;
    public string? FullPath => location.Path;
    public PEInfo? Info { get; private set; }
    public ObservableCollection<DependencyNode> Children { get; } = [];
    public bool IsLoaded { get; private set; }
    public bool IsExpanded { get; set; }

    public string Display => loadError is null ? location.Display : $"{Name} ({loadError})";

    internal string UnavailableReason => loadError ?? TerminalReason(location);

    private static string TerminalReason(Location node) => node.Kind switch
    {
        NodeKind.Cyclic => "循环依赖",
        NodeKind.Missing => "未找到",
        NodeKind.Placeholder => node.Name,
        _ => node.CanLoad ? "未加载" : "超出最大展开深度",
    };

    public static DependencyNode CreateRoot(PEInfo info) => WithInfo(RootLocation(info.FilePath), info);

    private static DependencyNode WithInfo(Location location, PEInfo info) => new(location) { Info = info };

    private static Location RootLocation(string path) => string.IsNullOrEmpty(path) ? UnknownRoot() : KnownRoot(path);
    private static Location UnknownRoot() => new("(未知)", null, [], 0, NodeKind.Missing);
    private static Location KnownRoot(string path) => new(Path.GetFileName(path), path, EmptyBranch(), 0, NodeKind.Resolved);
    private static HashSet<string> EmptyBranch() => new(StringComparer.OrdinalIgnoreCase);

    private void AddPlaceholder() => UiOperation.Use(location.PlaceholderName, AddPlaceholder);
    private void AddPlaceholder(string name) => Children.Add(new DependencyNode(location.CreatePlaceholder(name)));

    // Expanded and double-click can request the same node together, on the dispatcher.
    public Task EnsureLoadedAsync() => location.CanLoad ? GetLoadTask() : Task.CompletedTask;

    // Rejection may complete synchronously, before LoadCoreAsync returns. Check on reuse,
    // not by clearing the field in the failure callback (the assignment would undo it).
    private Task GetLoadTask() => ReusableTask() ?? (loadTask = LoadCoreAsync());
    private Task? ReusableTask() => IsLoaded || loadTask is { IsCompleted: false } ? loadTask : null;

    internal void Cancel()
    {
        CancelBranch();
        snapshots?.Clear();
    }

    private void CancelBranch()
    {
        loading.Invalidate();
        foreach (var child in Children) child.CancelBranch();
    }

    private Task LoadCoreAsync() => loading.RunReportingAsync(Read, Publish, IsParseError, LoadFailed);
    private void LoadFailed(Exception error)
    {
        if (error is BackgroundWork.QueueFullException) ShowBusy();
        else Publish(new NodeData(ReportParseError(Name, error), []));
    }

    private void ShowBusy()
    {
        SetLoadError("队列已满，请稍后双击重试");
        ShowRetryHint();
    }

    private void ShowRetryHint()
    {
        Children.Clear();
        AddPlaceholder("请稍后重新展开父节点");
    }

    private NodeData Read() => Read(Info ?? Snapshots.Get(FullPath!));
    private NodeData Read(PEInfo? info) => info is null ? new(null, []) : new(info, ReadChildren(info));

    private Location[] ReadChildren(PEInfo info) => ReadChildren(info, new Branch(location, Bitness(info.OptionalHeader), DependencyResolver.MachineOf(info)));
    private static Location[] ReadChildren(PEInfo info, Branch branch) => info.Dependencies.Select(branch.Resolve).ToArray();

    private static bool? Bitness(IMAGE_OPTIONAL_HEADER header) => PEParserUtils.Is64Bit(header) ? true : Check32Bit(header);
    private static bool? Check32Bit(IMAGE_OPTIONAL_HEADER header) => PEParserUtils.Is32Bit(header) ? false : null;

    private void Publish(NodeData data)
    {
        SetResult(data.Info);
        ReplaceChildren(data.Children);
    }

    private void SetResult(PEInfo? info)
    {
        Info = info;
        if (info is null) SetParseFailed();
        else SetLoadError(null);
    }

    private void SetParseFailed() => SetLoadError("解析失败");

    private void SetLoadError(string? message)
    {
        loadError = message;
        NotifyDisplayChanged();
    }

    private void NotifyDisplayChanged() => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Display)));

    private void ReplaceChildren(Location[] children)
    {
        Children.Clear();
        AddChildren(children);
    }

    private void AddChildren(Location[] children)
    {
        Array.ForEach(children, AddChild);
        IsLoaded = HasSnapshot;
    }

    private bool HasSnapshot => Info is not null;
    private void AddChild(Location child) => Children.Add(new DependencyNode(child) { snapshots = Snapshots });

    private static PEInfo? TryParsePE(string path) => new ParseRequest(path).Run();

    private sealed record ParseRequest(string Path)
    {
        public PEInfo? Run() => OperationGuard.Run(Parse, Recover);
        private PEInfo? Parse() => PEParser.ParsePEFile(Path);
        private PEInfo? Recover(Exception error) => IsParseError(error) ? ReportParseError(Path, error) : OperationGuard.Rethrow<PEInfo?>(error);
    }

    internal static bool IsParseError(Exception ex) => UiOperation.IsFileError(ex) || IsInvalidPe(ex);
    private static bool IsInvalidPe(Exception ex) => ex is AnalysisLimitException or BadImageFormatException or ArgumentException or InvalidDataException or OverflowException;

    private static PEInfo? ReportParseError(string path, Exception ex)
    {
        AppLogger.Log($"依赖 PE 解析失败: {path} - {ex.Message}");
        return null;
    }

    private enum NodeKind { Resolved, Missing, Cyclic, Placeholder }

    private sealed record Location(string Name, string? Path, HashSet<string> Ancestors, int Depth, NodeKind Kind, string? Architecture = null)
    {
        public bool CanLoad => Kind == NodeKind.Resolved && Depth < MaxDepth;
        public string? PlaceholderName => Kind == NodeKind.Resolved ? DepthMessage : null;
        private string DepthMessage => Depth < MaxDepth ? "加载中..." : "(超出最大展开深度)";
        public Location CreatePlaceholder(string name) => new(name, null, Ancestors, Depth + 1, NodeKind.Placeholder);

        public string Display => Kind switch
        {
            NodeKind.Cyclic or NodeKind.Missing => $"{Name} ({TerminalReason(this)})",
            _ => CandidateDisplay,
        };

        private string CandidateDisplay => Architecture is null ? Name : $"{Name} ({Architecture})";

        public HashSet<string> ExtendBranch() => AddPath(new HashSet<string>(Ancestors, StringComparer.OrdinalIgnoreCase));
        private HashSet<string> AddPath(HashSet<string> branch)
        {
            branch.Add(Path!);
            return branch;
        }
    }

    private sealed record NodeData(PEInfo? Info, Location[] Children);

    private sealed class Branch(Location parent, bool? is64Bit, ushort machine)
    {
        private readonly string? directory = Path.GetDirectoryName(parent.Path);
        private readonly HashSet<string> paths = parent.ExtendBranch();

        public Location Resolve(DependencyInfo dependency) => Resolve(dependency.Name);
        private Location Resolve(string name) => Child(name, DependencyResolver.Resolve(name, directory, is64Bit));
        private Location Child(string name, string? path) => new(name, path, paths, parent.Depth + 1, GetKind(path), Inspect(path));
        private string? Inspect(string? path) => path is null ? null : DependencyResolver.Describe(path, machine);
        private NodeKind GetKind(string? path) => path is null ? NodeKind.Missing : ExistingKind(path);
        private NodeKind ExistingKind(string path) => paths.Contains(path) ? NodeKind.Cyclic : NodeKind.Resolved;
    }
}
