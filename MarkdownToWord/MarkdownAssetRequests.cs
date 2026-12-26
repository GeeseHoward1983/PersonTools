using Microsoft.Web.WebView2.Core;
using System.Runtime.CompilerServices;

namespace PersonalTools.MarkdownToWord;

// Only Resolve runs on a worker. Request objects, responses and deferrals belong to the WebView STA.
internal sealed class MarkdownAssetRequests
{
    private static readonly SemaphoreSlim Readers = new(4, 4);
    private readonly HashSet<CoreWebView2Deferral> pending = [];

    internal void Begin(MarkdownPreviewPage page, string uri, CoreWebView2WebResourceRequestedEventArgs args,
        Func<MarkdownWebResource, CoreWebView2WebResourceResponse> approve) =>
        Start(new Request(page, uri, args, approve));

    private void Start(Request request)
    {
        pending.Add(request.Deferral);
        Serve(request);
    }

    private async void Serve(Request request)
    {
        using (new Lifetime(this, request)) await Load(request).ConfigureAwait(true);
    }

    private readonly struct Lifetime(MarkdownAssetRequests owner, Request request) : IDisposable
    {
        public void Dispose() => owner.End(request.Deferral);
    }

    private async Task Load(Request request)
    {
        await AcquireReader();
        await UseReader(request);
    }

    private static ConfiguredTaskAwaitable AcquireReader() => Readers.WaitAsync().ConfigureAwait(true);
    private ConfiguredTaskAwaitable UseReader(Request request) => WithPermit(request).ConfigureAwait(true);

    private async Task WithPermit(Request request)
    {
        using (new Permit()) await ReadCurrent(request).ConfigureAwait(true);
    }

    private readonly struct Permit : IDisposable
    {
        public void Dispose() => Readers.Release();
    }

    private Task ReadCurrent(Request request) => IsCurrent(request) ? Read(request) : Task.CompletedTask;
    private bool IsCurrent(Request request) => pending.Contains(request.Deferral);
    private async Task Read(Request request) => Respond(request, await Task.Run(request.Resolve).ConfigureAwait(true));

    private void Respond(Request request, MarkdownWebResource? resource)
    {
        if (resource != null && IsCurrent(request)) request.Respond(resource);
    }

    internal void Clear()
    {
        foreach (var deferral in pending.ToArray()) End(deferral);
    }

    private void End(CoreWebView2Deferral deferral)
    {
        if (pending.Remove(deferral)) deferral.Dispose();
    }

    private sealed record Request(MarkdownPreviewPage Page, string Uri, CoreWebView2WebResourceRequestedEventArgs Args,
        Func<MarkdownWebResource, CoreWebView2WebResourceResponse> Approve)
    {
        internal CoreWebView2Deferral Deferral { get; } = Args.GetDeferral();
        internal MarkdownWebResource? Resolve() => Page.Resolve(Uri);
        internal void Respond(MarkdownWebResource resource) => Args.Response = Approve(resource);
    }
}
