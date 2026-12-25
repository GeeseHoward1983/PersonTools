using System.IO;

namespace PersonalTools.Utils;

// One budget per synchronous analysis job. Row and byte charges include repeated projections.
internal sealed class AnalysisBudget
{
    internal const int FileLimit = 128 * 1024 * 1024;
    private long remaining = 192L * 1024 * 1024;

    internal static void CheckFile(long length)
    {
        if (length > FileLimit) throw new IOException("分析文件超过 128 MiB 上限。");
    }

    internal static int Rows(int count)
    {
        Charge(160L * count);
        return count;
    }

    internal static void Charge(long bytes)
    {
        BackgroundWork.CheckCancellation();
        BackgroundWork.Budget?.Spend(bytes);
    }

    private void Spend(long bytes)
    {
        if ((remaining -= bytes) < 0) throw new AnalysisLimitException();
    }
}

// Not an IOException: an optional directory may recover from an I/O error, never from budget exhaustion.
internal sealed class AnalysisLimitException : InvalidOperationException
{
    public AnalysisLimitException() : this("单个文件的解析或展示预算已用尽，未显示不完整结果。") { }
    public AnalysisLimitException(string message) : base(message) { }
    public AnalysisLimitException(string message, Exception innerException) : base(message, innerException) { }
}
