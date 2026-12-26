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
    private MarkdownWebHost? previewResources;
    private readonly LatestOperation previewRenders = new();
    private bool previewClosed;
    private readonly ExclusiveOperation previewInitialization = new();
    private bool previewReady;
    private bool previewStale = true;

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
        if (previewReady) ResumePreview();
        else InitializePreview();
    }

    private void ResumePreview()
    {
        if (previewStale) RefreshPreview();
    }

    private void RefreshPreview_Click(object sender, RoutedEventArgs e) => InvalidatePreview();

    private void InvalidatePreview()
    {
        previewStale = true;
        RefreshPreview();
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
        previewResources ??= new MarkdownWebHost(core);
    }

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

    private void OnUnloaded(object sender, RoutedEventArgs e) => StopPreviewWork();

    private void StopPreviewWork()
    {
        previewRenders.Invalidate();
        StopPreviewTimer();
    }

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
        StopPreviewWork();
        DetachHost();
    }

    private void DetachHost()
    {
        if (previewHost is { } window) window.Closed -= OnHostWindowClosed;
    }

    private void DisposePreview()
    {
        previewResources?.Dispose();
        Preview.Dispose();
    }

    private void Editor_TextChanged(object sender, TextChangedEventArgs e)
    {
        OnEditorChanged();
        QueuePreview();
    }

    private void QueuePreview()
    {
        MarkPreviewStale();
        if (IsLoaded) RestartPreviewTimer();
    }

    private void MarkPreviewStale()
    {
        previewStale = true;
        previewRenders.Invalidate();
    }

    private void RestartPreviewTimer()
    {
        previewTimer.Stop();
        previewTimer.Start();
    }

    private void PreviewTimer_Tick(object? sender, EventArgs e)
    {
        RefreshPreview();
    }

    private bool CanRefreshPreview => previewReady && IsLoaded && !previewClosed;

    private void RefreshPreview()
    {
        previewTimer.Stop();
        RefreshSnapshot();
    }

    private void RefreshSnapshot()
    {
        ShowDirty(IsDirty);
        if (CanRefreshPreview) RefreshPreviewCore();
    }

    private async void RefreshPreviewCore() => await RenderPreview(Editor.Text, BaseDirectory).ConfigureAwait(true);

    private Task RenderPreview(string markdown, string? directory) => previewRenders.RunReportingAsync(
        Snapshot(markdown, directory), ShowPreview, IsPreviewError, HandlePreviewError);

    private static Func<MarkdownPreviewPage> Snapshot(string markdown, string? directory) => () => MarkdownPreviewPage.Create(markdown, directory);

    private void ShowPreview(MarkdownPreviewPage page)
    {
        if (CanRefreshPreview) NavigatePreview(page);
    }

    private void NavigatePreview(MarkdownPreviewPage page) => OperationGuard.Run(() => Present(page), HandlePreviewError);

    private void Present(MarkdownPreviewPage page)
    {
        SetPreviewState(true, "预览（外部图片已禁用）");
        DisplayPage(page);
    }

    private void DisplayPage(MarkdownPreviewPage page)
    {
        previewResources!.Show(page);
        previewStale = false;
    }

    private void HandlePreviewError(Exception error)
    {
        if (IsPreviewError(error)) LogPreviewError(error);
        else OperationGuard.Rethrow(error);
    }

    private static bool IsPreviewError(Exception ex) => UiOperation.IsFileError(ex) || IsPreviewStateError(ex);
    private static bool IsPreviewStateError(Exception ex) => ex is WebView2RuntimeNotFoundException or InvalidOperationException or ArgumentException or UriFormatException;
    private void LogPreviewError(Exception ex)
    {
        AppLogger.Log($"刷新预览失败: {ex.Message}");
        SetPreviewState(false, ex.Message);
    }

    private void SetPreviewState(bool visible, string title)
    {
        PreviewGroup.Header = title;
        SetPreviewVisibility(visible);
    }

    private void SetPreviewVisibility(bool visible) => Preview.Visibility = UiOperation.VisibleWhen(visible);
}
