using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using Microsoft.Web.WebView2.Core;
using PersonalTools.MarkdownToWord;
using PersonalTools.Utils;

namespace PersonalTools.UserControls;

#pragma warning disable CA1515 // WPF
public partial class MarkdownToWordControl
#pragma warning restore CA1515
{
    private void ExportPdf_Click(object sender, RoutedEventArgs e)
    {
        if (CanExport) UiOperation.PickFile(CreateExportDialog(".pdf", "PDF 文档 (*.pdf)|*.pdf"), ExportPdf);
    }

    private async void ExportPdf(string path) => await RunPdfExportAsync(path).ConfigureAwait(true);

    private Task RunPdfExportAsync(string path) => PendingExport = exports.RunAsync(CreatePdfOperation(path), ReportPdfError);
    private Func<Task> CreatePdfOperation(string path) => () => ExportAndReportPdfAsync(path);

    private async Task ExportAndReportPdfAsync(string path)
    {
        await AwaitPdfWithCursor(path);
        ReportPdfSuccess(path);
    }

    private ConfiguredTaskAwaitable AwaitPdfWithCursor(string path) =>
        ExportPdfWithCursorAsync(path, new ExportCursor()).ConfigureAwait(true);

    private async Task ExportPdfWithCursorAsync(string path, ExportCursor cursor)
    {
        using (cursor) await WritePdf(path);
    }

    private ConfiguredTaskAwaitable WritePdf(string path) =>
        CreatePdfExporter().ExportAsync(path, Editor.Text, BaseDirectory).ConfigureAwait(true);

    private void ReportPdfSuccess(string path)
    {
        if (!previewClosed) MessageHelper.ShowInfo($"PDF 导出成功：{path}");
    }

    private MarkdownPdfExporter CreatePdfExporter() => new(PreviewEnvironment(), PreviewWindowHandle());

    private CoreWebView2Environment PreviewEnvironment() => Preview.CoreWebView2?.Environment
        ?? throw new InvalidOperationException("预览尚未就绪，请确认已安装 WebView2 运行时，待预览加载后重试。");

    private IntPtr PreviewWindowHandle() => PresentationSource.FromVisual(this) is HwndSource source
        ? source.Handle : throw new InvalidOperationException("无法获取预览窗口。");

    private void ReportPdfError(Exception error)
    {
        if (IsPdfError(error)) ReportPdfFailure(error);
        else OperationGuard.Rethrow(error);
    }

    private void ReportPdfFailure(Exception error)
    {
        if (!previewClosed) UiOperation.Report("PDF 导出失败", error);
    }

    private static bool IsPdfError(Exception error) => IsPreviewError(error) || error is COMException or TimeoutException;
}
