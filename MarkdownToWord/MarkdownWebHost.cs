using System.IO;
using Microsoft.Web.WebView2.Core;

namespace PersonalTools.MarkdownToWord;

// Both preview and printing intercept all requests, including other origins. No request is forwarded.
internal sealed class MarkdownWebHost : IDisposable
{
    private readonly CoreWebView2 view;
    private readonly MarkdownAssetRequests requests = new();
    private MarkdownPreviewPage? page;
    private bool disposed;

    internal MarkdownWebHost(CoreWebView2 view)
    {
        this.view = view;
        Subscribe();
    }

    private void Subscribe()
    {
        FilterAllSources();
        AttachEvents();
    }

    private void FilterAllSources() => view.AddWebResourceRequestedFilter("*", CoreWebView2WebResourceContext.All, CoreWebView2WebResourceRequestSourceKinds.All);
    private void RemoveFilter() => view.RemoveWebResourceRequestedFilter("*", CoreWebView2WebResourceContext.All, CoreWebView2WebResourceRequestSourceKinds.All);

    private void AttachEvents()
    {
        DisableActiveContent();
        AttachNavigation();
    }

    private void DisableActiveContent()
    {
        DisableScripts();
        BlockExternalActions();
    }

    private void DisableScripts() => view.Settings.IsScriptEnabled = false;

    private void BlockExternalActions()
    {
        WatchWindows();
        view.DownloadStarting += Download;
    }

    private void WatchWindows() => view.NewWindowRequested += OpenWindow;

    private void AttachNavigation()
    {
        WatchRequests();
        view.NavigationStarting += Navigate;
    }

    private void WatchRequests() => view.WebResourceRequested += Request;

    internal void Show(MarkdownPreviewPage snapshot)
    {
        ChangePage(snapshot);
        Open(snapshot);
    }

    private void ChangePage(MarkdownPreviewPage? snapshot)
    {
        requests.Clear();
        page = snapshot;
    }

    private void Open(MarkdownPreviewPage snapshot) => view.Navigate(snapshot.Address.AbsoluteUri);

    private void Navigate(object? sender, CoreWebView2NavigationStartingEventArgs args) => args.Cancel = page?.CanNavigate(args.Uri) != true;
    private static void OpenWindow(object? sender, CoreWebView2NewWindowRequestedEventArgs args) => args.Handled = true;
    private static void Download(object? sender, CoreWebView2DownloadStartingEventArgs args) => args.Cancel = true;

    private void Request(object? sender, CoreWebView2WebResourceRequestedEventArgs args) => Serve(args, args.Request.Uri);

    private void Serve(CoreWebView2WebResourceRequestedEventArgs args, string uri)
    {
        if (page?.CanNavigate(uri) == true) args.Response = Response(page.Resolve(uri));
        else RequestAsset(args, uri);
    }

    private void RequestAsset(CoreWebView2WebResourceRequestedEventArgs args, string uri)
    {
        // Default deny also applies when a deferral is ended early on navigation or disposal.
        Block(args);
        ReadAsset(args, uri);
    }

    private void Block(CoreWebView2WebResourceRequestedEventArgs args) => args.Response = Response(null);

    private void ReadAsset(CoreWebView2WebResourceRequestedEventArgs args, string uri)
    {
        if (page != null) requests.Begin(page, uri, args, Approved);
    }

    private CoreWebView2WebResourceResponse Response(MarkdownWebResource? resource) => resource is null
        ? view.Environment.CreateWebResourceResponse(null, 404, "Blocked", "Cache-Control: no-store") : Approved(resource);

    private CoreWebView2WebResourceResponse Approved(MarkdownWebResource resource) => view.Environment.CreateWebResourceResponse(
        new MemoryStream(resource.Content, writable: false), 200, "OK", Headers(resource.Mime));

    private static string Headers(string mime) => $"Content-Type: {mime}\r\nCache-Control: no-store\r\nX-Content-Type-Options: nosniff";

    public void Dispose()
    {
        if (!disposed) Unsubscribe();
        disposed = true;
    }

    private void Unsubscribe()
    {
        DetachNavigation();
        DetachDownloads();
    }

    private void DetachNavigation()
    {
        ClearRequests();
        view.NavigationStarting -= Navigate;
    }

    private void ClearRequests()
    {
        UnwatchRequests();
        ChangePage(null);
    }

    private void UnwatchRequests()
    {
        RemoveFilter();
        view.WebResourceRequested -= Request;
    }

    private void DetachDownloads()
    {
        UnwatchWindows();
        view.DownloadStarting -= Download;
    }

    private void UnwatchWindows() => view.NewWindowRequested -= OpenWindow;
}
