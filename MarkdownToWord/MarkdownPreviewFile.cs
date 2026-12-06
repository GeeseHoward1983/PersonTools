using System.IO;
using System.Text;
using PersonalTools.Utils;

namespace PersonalTools.MarkdownToWord;

/// <summary>A single preview page owned by one editor instance.</summary>
internal sealed class MarkdownPreviewFile(string path) : IDisposable
{
    private readonly Uri uri = new(path);

    public static MarkdownPreviewFile Create() => new(NewPreviewPath());

    private static string NewPreviewPath() => Path.Combine(Path.GetTempPath(), FileName());
    private static string FileName() => $"PersonalTools-md-preview-{Guid.NewGuid():N}.html";

    public bool CanNavigate(string address) => Uri.TryCreate(address, UriKind.Absolute, out Uri? target) && uri.Equals(target);

    public string WriteHtml(string markdown, string? baseDirectory) => WriteHtml(MarkdownService.BuildPreviewHtml(markdown, baseDirectory));

    private string WriteHtml(string html)
    {
        SaveHtml(html);
        return uri.AbsoluteUri;
    }

    private void SaveHtml(string html) => File.WriteAllText(path, html, Encoding.UTF8);

    public void Delete() => OperationGuard.Run(DeleteFile, HandleDeletionFailure);

    public void Dispose() => Delete();

    private void DeleteFile() => File.Delete(path);

    private static void HandleDeletionFailure(Exception error)
    {
        if (error is IOException or UnauthorizedAccessException) ReportDeletionFailure(error);
        else OperationGuard.Rethrow(error);
    }

    private static void ReportDeletionFailure(Exception error) => AppLogger.Log($"清理预览文件失败: {error.Message}");
}
