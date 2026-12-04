using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using Microsoft.Web.WebView2.Core;
using PersonalTools.MarkdownToWord;
using PersonalTools.Utils;

namespace PersonalTools.UserControls;

#pragma warning disable CA1515 // WPF
public partial class MarkdownToWordControl
#pragma warning restore CA1515
{
    private readonly DispatcherTimer previewTimer = new() { Interval = TimeSpan.FromMilliseconds(300) };
    private Window? previewHost;
    private MarkdownPreviewFile? previewFile;
    private bool previewClosed;
    private readonly ExclusiveOperation previewInitialization = new();
    private bool previewReady;

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        if (!IsDesignPreview()) StartPreview();
    }

    private bool IsDesignPreview() => DesignerProperties.GetIsInDesignMode(this) || IsDesignProcess();
    private static bool IsDesignProcess() => AppDomain.CurrentDomain.FriendlyName.Contains("DesignToolsServer", StringComparison.OrdinalIgnoreCase);

    private void StartPreview()
    {
        AttachPreviewEvents();
        OpenPreview();
    }

    private void AttachPreviewEvents()
    {
        SubscribeTimer();
        AttachHost();
    }

    private void SubscribeTimer()
    {
        UnsubscribeTimer();
        previewTimer.Tick += PreviewTimer_Tick;
    }

    private void AttachHost()
    {
        if (previewHost is null) UiOperation.Use(Window.GetWindow(this), WatchHost);
    }

    private void WatchHost(Window window)
    {
        previewHost = window;
        SubscribeHost(window);
    }

    private void SubscribeHost(Window window) => window.Closed += OnHostWindowClosed;

    private void OpenPreview()
    {
        if (previewReady) RefreshPreview();
        else InitializePreview();
    }

    private async void InitializePreview() => await RunPreviewInitialization().ConfigureAwait(true);

    private Task RunPreviewInitialization() => previewInitialization.RunAsync(EnsurePreviewAsync, HandleInitializationError);

    private void HandleInitializationError(Exception error)
    {
        if (IsPreviewError(error)) ReportInitializationFailure(error);
        else OperationGuard.Rethrow(error);
    }

    private async Task EnsurePreviewAsync()
    {
        await CreateWebViewAsync().ConfigureAwait(true);
        ActivateWebView();
    }

    private Task CreateWebViewAsync() => Preview.EnsureCoreWebView2Async();

    private void ActivateWebView()
    {
        if (!previewClosed) UiOperation.Use(Preview.CoreWebView2, EnablePreview);
    }

    private void EnablePreview(CoreWebView2 core)
    {
        RegisterNavigation(core);
        MarkPreviewReady();
    }

    private void RegisterNavigation(CoreWebView2 core)
    {
        EnsurePreviewFile();
        core.NavigationStarting += OnPreviewNavigationStarting;
    }

    private void EnsurePreviewFile() => previewFile ??= MarkdownPreviewFile.Create();

    private void MarkPreviewReady()
    {
        previewReady = true;
        RefreshPreview();
    }

    private void ReportInitializationFailure(Exception exception)
    {
        if (!previewClosed) ShowPreviewWarning(exception);
    }

    private static void ShowPreviewWarning(Exception exception) =>
        MessageHelper.ShowWarning($"预览初始化失败（需要 WebView2 运行时）：{exception.Message}");

    private void OnPreviewNavigationStarting(object? sender, CoreWebView2NavigationStartingEventArgs e) =>
        e.Cancel = previewFile?.CanNavigate(e.Uri) != true;

    private void OnUnloaded(object sender, RoutedEventArgs e) => StopPreviewTimer();

    private void StopPreviewTimer()
    {
        previewTimer.Stop();
        UnsubscribeTimer();
    }

    private void UnsubscribeTimer() => previewTimer.Tick -= PreviewTimer_Tick;

    private void OnHostWindowClosed(object? sender, EventArgs e)
    {
        previewClosed = true;
        ClosePreview();
    }

    private void ClosePreview()
    {
        DetachPreviewEvents();
        DisposePreview();
    }

    private void DetachPreviewEvents()
    {
        StopPreviewTimer();
        DetachHost();
    }

    private void DetachHost()
    {
        if (previewHost is { } window) window.Closed -= OnHostWindowClosed;
    }

    private void DisposePreview()
    {
        Preview.Dispose();
        previewFile?.Delete();
    }

    private void Editor_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (CanRefreshPreview) RestartPreviewTimer();
    }

    private void RestartPreviewTimer()
    {
        previewTimer.Stop();
        previewTimer.Start();
    }

    private void PreviewTimer_Tick(object? sender, EventArgs e)
    {
        previewTimer.Stop();
        RefreshPreview();
    }

    private bool CanRefreshPreview => previewReady && IsLoaded && !previewClosed;

    private void RefreshPreview()
    {
        if (CanRefreshPreview) RefreshPreviewCore();
    }

    private void RefreshPreviewCore() => OperationGuard.Run(RenderPreview, HandlePreviewError);

    private static void HandlePreviewError(Exception error)
    {
        if (IsPreviewError(error)) LogPreviewError(error);
        else OperationGuard.Rethrow(error);
    }

    private void RenderPreview() => Preview.CoreWebView2.Navigate(previewFile!.WriteHtml(Editor.Text, BaseDirectory));

    private static bool IsPreviewError(Exception ex) => UiOperation.IsFileError(ex) || IsPreviewStateError(ex);
    private static bool IsPreviewStateError(Exception ex) => ex is WebView2RuntimeNotFoundException or InvalidOperationException or ArgumentException or UriFormatException;
    private static void LogPreviewError(Exception ex) => AppLogger.Log($"刷新预览失败: {ex.Message}");
}
