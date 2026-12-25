using Microsoft.Web.WebView2.Core;

namespace PersonalTools.MarkdownToWord;

internal sealed class MarkdownPdfExporter(CoreWebView2Environment environment, IntPtr parentWindow)
{
    private const double A4Width = 210.0 / 25.4;
    private const double A4Height = 297.0 / 25.4;

    public async Task ExportAsync(string path, string markdown, string? baseDirectory) =>
        await RenderAsync(path, await MakeSnapshot(markdown, baseDirectory).ConfigureAwait(true)).ConfigureAwait(true);

    private static Task<MarkdownPreviewPage> MakeSnapshot(string markdown, string? directory) =>
        Task.Run(() => MarkdownPreviewPage.Create(markdown, directory));

    private async Task RenderAsync(string path, MarkdownPreviewPage snapshot) =>
        await PrintAsync(path, snapshot, await CreateController().ConfigureAwait(true)).ConfigureAwait(true);

    private Task<CoreWebView2Controller> CreateController() => environment.CreateCoreWebView2ControllerAsync(parentWindow);

    private async Task PrintAsync(string path, MarkdownPreviewPage snapshot, CoreWebView2Controller controller)
    {
        using (var page = CreatePage(controller, snapshot)) await page.PrintAsync(path).ConfigureAwait(true);
    }

    private MarkdownPdfPage CreatePage(CoreWebView2Controller controller, MarkdownPreviewPage snapshot) => new(controller, snapshot, PrintSettings());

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
