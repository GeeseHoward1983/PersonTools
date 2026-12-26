using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Input;
using System.IO;
using DocumentFormat.OpenXml.Packaging;
using Microsoft.Win32;
using PersonalTools.MarkdownToWord;
using PersonalTools.MarkdownToWord.Docx;
using PersonalTools.MarkdownToWord.Models;
using PersonalTools.Utils;

namespace PersonalTools.UserControls;

#pragma warning disable CA1515 // WPF
public partial class MarkdownToWordControl
#pragma warning restore CA1515
{
    private readonly ExclusiveOperation exports = new();
    private bool CanExport => !loads.IsRunning && !exports.IsRunning;
    internal Task PendingExport { get; private set; } = Task.CompletedTask;

    private void Export_Click(object sender, RoutedEventArgs e)
    {
        if (CanExport) UiOperation.PickFile(CreateExportDialog(".docx", "Word 文档 (*.docx)|*.docx"), Export);
    }

    private SaveFileDialog CreateExportDialog(string extension, string filter) => new()
    {
        Filter = filter,
        DefaultExt = extension,
        AddExtension = true,
        InitialDirectory = BaseDirectory ?? string.Empty,
        FileName = ExportFileName(extension),
    };

    private string ExportFileName(string extension) => ExportStem(currentMdPath) + extension;
    private static string ExportStem(string? path) => Path.GetFileNameWithoutExtension(path) ?? "导出文档";

    private async void Export(string path) => await RunExportAsync(path).ConfigureAwait(true);

    private Task RunExportAsync(string path) => PendingExport = exports.RunAsync(CreateExportOperation(path), ReportExportError);
    private Func<Task> CreateExportOperation(string path) => () => ExportAndReportAsync(path);

    private static void ReportExportError(Exception error)
    {
        if (IsExportError(error)) UiOperation.Report("导出失败", error);
        else OperationGuard.Rethrow(error);
    }

    private async Task ExportAndReportAsync(string path) =>
        ReportExport(path, await ExportWithWaitCursorAsync(CaptureExport(path)).ConfigureAwait(true));

    private ExportRequest CaptureExport(string path) => new(path, Editor.Text, BaseDirectory, settings.Snapshot(), UpdateFields.IsChecked == true);

    private static Task<FieldRefresh> ExportWithWaitCursorAsync(ExportRequest request) => ExportWithWaitCursorAsync(request, new ExportCursor());

    private static async Task<FieldRefresh> ExportWithWaitCursorAsync(ExportRequest request, ExportCursor cursor)
    {
        using (cursor) return await WriteInBackground(request);
    }

    private static ConfiguredTaskAwaitable<FieldRefresh> WriteInBackground(ExportRequest request) => Task.Run(request.Write).ConfigureAwait(true);

    private static bool IsExportError(Exception error) => UiOperation.IsFileError(error) || IsDocumentError(error);
    private static bool IsDocumentError(Exception error) => error is InvalidOperationException or OpenXmlPackageException or InvalidDataException;

    private void ReportExport(string path, FieldRefresh refresh)
    {
        SaveSettings();
        MessageHelper.ShowInfo(ExportMessage(path, refresh));
    }

    private enum FieldRefresh { NotRequested, Updated, StillRunning, Skipped }

    private static string ExportMessage(string path, FieldRefresh refresh) => $"DOCX 已写出：{path}\n{FieldMessage(refresh)}";

    private static string FieldMessage(FieldRefresh refresh) => refresh switch
    {
        FieldRefresh.Updated => "目录与图表编号已自动更新。",
        FieldRefresh.StillRunning => "Word 后台任务尚未退出，本次未提交域更新。请等待任务结束后再刷新域。",
        FieldRefresh.NotRequested => "未启用域刷新。可在 Word 中按 Ctrl+A 全选，再按 F9 手动更新。",
        _ => "未能刷新域（Word 不可用、文件已变更或更新失败）。请先确认文件内容，再在 Word 中按 Ctrl+A、F9。",
    };

    private sealed record ExportRequest(string Path, string Markdown, string? BaseDirectory, DocxStyleSettings Styles, bool RefreshFields)
    {
        public FieldRefresh Write()
        {
            return UpdateIfRequested(WriteDocument());
        }

        private FieldRefresh UpdateIfRequested(byte[] version) => RefreshFields ? Update(version) : FieldRefresh.NotRequested;
        private FieldRefresh Update(byte[] version) => WordFieldUpdater.TryUpdateExportedFields(Path, version) ? FieldRefresh.Updated : Uncommitted();
        private static FieldRefresh Uncommitted() => WordFieldUpdater.IsRefreshRunning ? FieldRefresh.StillRunning : FieldRefresh.Skipped;
        private byte[] WriteDocument() => DocxWriter.WriteWithFingerprint(MarkdownService.Parse(Markdown), Styles, Path, BaseDirectory);
    }

    private sealed class ExportCursor : IDisposable
    {
#pragma warning disable CA2213 // This cursor is borrowed from WPF, not owned by the scope.
        private readonly Cursor? previous = Mouse.OverrideCursor;
#pragma warning restore CA2213
        public ExportCursor() => Mouse.OverrideCursor = Cursors.Wait;
        public void Dispose() => Mouse.OverrideCursor = previous;
    }
}
