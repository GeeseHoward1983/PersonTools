using System.Runtime.CompilerServices;
using Microsoft.Web.WebView2.Core;

namespace PersonalTools.MarkdownToWord;

internal sealed class MarkdownPdfExporter(CoreWebView2Environment environment, IntPtr parentWindow)
{
    private const double A4Width = 210.0 / 25.4;
    private const double A4Height = 297.0 / 25.4;

    public Task ExportAsync(string path, string markdown, string? baseDirectory) =>
        ExportAsync(path, markdown, baseDirectory, MarkdownPreviewFile.Create());

    private async Task ExportAsync(string path, string markdown, string? baseDirectory, MarkdownPreviewFile snapshot)
    {
        using (snapshot) await RenderSnapshot(path, snapshot, markdown, baseDirectory);
    }

    private ConfiguredTaskAwaitable RenderSnapshot(string path, MarkdownPreviewFile snapshot, string markdown, string? baseDirectory) =>
        RenderAsync(path, snapshot, snapshot.WriteHtml(markdown, baseDirectory)).ConfigureAwait(true);

    // A private controller keeps editor updates and other preview navigations out of the export.
    private async Task RenderAsync(string path, MarkdownPreviewFile snapshot, string address) =>
        await AwaitPage(path, address, await CreatePageAsync(snapshot).ConfigureAwait(true));

    private Task<MarkdownPdfPage> CreatePageAsync(MarkdownPreviewFile snapshot) => CreatePageAsync(snapshot, PrintSettings());

    private async Task<MarkdownPdfPage> CreatePageAsync(MarkdownPreviewFile snapshot, CoreWebView2PrintSettings settings) =>
        new(await CreateController(), snapshot, settings);

    private ConfiguredTaskAwaitable<CoreWebView2Controller> CreateController() =>
        environment.CreateCoreWebView2ControllerAsync(parentWindow).ConfigureAwait(true);

    private static ConfiguredTaskAwaitable AwaitPage(string path, string address, MarkdownPdfPage page) =>
        RenderPageAsync(path, address, page).ConfigureAwait(true);

    private static async Task RenderPageAsync(string path, string address, MarkdownPdfPage page)
    {
        using (page) await PrintPage(path, address, page);
    }

    private static ConfiguredTaskAwaitable PrintPage(string path, string address, MarkdownPdfPage page) =>
        page.PrintAsync(path, address).ConfigureAwait(true);

    private CoreWebView2PrintSettings PrintSettings() => A4(ColorPrint(environment.CreatePrintSettings()));

    private static CoreWebView2PrintSettings ColorPrint(CoreWebView2PrintSettings settings)
    {
        settings.ShouldPrintBackgrounds = true;
        return settings;
    }

    private static CoreWebView2PrintSettings A4(CoreWebView2PrintSettings settings)
    {
        settings.PageWidth = A4Width;
        return SetA4Height(settings);
    }

    private static CoreWebView2PrintSettings SetA4Height(CoreWebView2PrintSettings settings)
    {
        settings.PageHeight = A4Height;
        return settings;
    }
}
