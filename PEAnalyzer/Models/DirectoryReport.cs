namespace PersonalTools.PEAnalyzer.Models;

internal enum DirectoryState { Absent, Complete, Partial, Invalid }

internal sealed class DirectoryReport(string name)
{
    private bool present;
    private bool truncated;
    public string Name { get; } = name;
    public int Count { get; set; }
    public string Reason { get; private set; } = string.Empty;
    public DirectoryState State => Reason.Length == 0 ? Success : Failure;
    private DirectoryState Success => present ? DirectoryState.Complete : DirectoryState.Absent;
    private DirectoryState Failure => Count > 0 || truncated ? DirectoryState.Partial : DirectoryState.Invalid;

    internal void Declare(IMAGE_DATA_DIRECTORY directory) => present = directory.VirtualAddress != 0 || directory.Size != 0;
    internal void ResetPresence() => present = false;
    internal void Found() => present = true;
    internal void Warn(string reason)
    {
        if (Reason.Length == 0) Reason = reason;
    }

    internal bool LimitReached(string reason)
    {
        truncated = true;
        return MarkSkipped(reason);
    }

    private bool MarkSkipped(string reason) => Skip(reason, false);
    internal void RecordCount(int count) => Count = count;

    internal T Skip<T>(string reason, T fallback)
    {
        Warn(reason);
        return fallback;
    }

    internal string Summary => $"{Name}：{StatusText} ({Count}) {Reason}";
    private string StatusText => State switch
    {
        DirectoryState.Absent => "无",
        DirectoryState.Complete => "完整",
        DirectoryState.Partial => "不完整",
        _ => "无效",
    };
}
