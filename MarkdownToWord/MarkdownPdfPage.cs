using System.IO;
using System.Runtime.CompilerServices;
using Microsoft.Web.WebView2.Core;

namespace PersonalTools.MarkdownToWord;

// One navigation and print job, scoped to a dedicated WebView2 controller.
internal sealed class MarkdownPdfPage(CoreWebView2Controller controller, MarkdownPreviewPage snapshot, CoreWebView2PrintSettings settings) : IDisposable
{
    private readonly TaskCompletionSource loaded = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private ulong? navigationId;
    private CoreWebView2 View => controller.CoreWebView2;

    public async Task PrintAsync(string path)
    {
        using (var host = new MarkdownWebHost(View)) await PrintLoadedAsync(path, host).ConfigureAwait(true);
    }

    private async Task PrintLoadedAsync(string path, MarkdownWebHost host)
    {
        await Load(host);
        await Publish(path);
    }

    private ConfiguredTaskAwaitable Load(MarkdownWebHost host)
    {
        Navigate(host);
        return WaitForLoad();
    }

    private ConfiguredTaskAwaitable WaitForLoad() => loaded.Task.WaitAsync(TimeSpan.FromSeconds(60)).ConfigureAwait(true);

    private void Navigate(MarkdownWebHost host)
    {
        Prepare();
        host.Show(snapshot);
    }

    private void Prepare()
    {
        Hide();
        WatchNavigation();
    }

    private void Hide() => controller.IsVisible = false;

    private void WatchNavigation()
    {
        WatchStarting();
        View.NavigationCompleted += NavigationCompleted;
    }

    private void WatchStarting() => View.NavigationStarting += NavigationStarting;

    private void NavigationStarting(object? sender, CoreWebView2NavigationStartingEventArgs e)
    {
        if (snapshot.CanNavigate(e.Uri)) Track(e);
        else e.Cancel = true;
    }

    private void Track(CoreWebView2NavigationStartingEventArgs e) => navigationId = e.NavigationId;

    private void NavigationCompleted(object? sender, CoreWebView2NavigationCompletedEventArgs e)
    {
        if (e.NavigationId == navigationId) CompleteLoad(e);
    }

    private void CompleteLoad(CoreWebView2NavigationCompletedEventArgs e)
    {
        if (e.IsSuccess) loaded.TrySetResult();
        else loaded.TrySetException(new IOException($"无法加载 PDF 页面：{e.WebErrorStatus}"));
    }

    private ConfiguredTaskAwaitable Publish(string path) =>
        AtomicOutput.WriteAsync(path, WritePdfAsync).ConfigureAwait(true);

    private async Task WritePdfAsync(string path)
    {
        if (!await View.PrintToPdfAsync(path, settings).ConfigureAwait(true)) throw new IOException("WebView2 未能生成 PDF。");
    }

    public void Dispose() => controller.Close();
}
