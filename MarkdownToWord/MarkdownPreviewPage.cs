using System.IO;
using System.Text;
using Microsoft.Web.WebView2.Core;
using PersonalTools.MarkdownToWord.Docx;
using PersonalTools.Utils;

namespace PersonalTools.MarkdownToWord;

// Immutable, in-memory document. A unique virtual origin separates every generation and PDF job.
internal sealed record MarkdownPreviewPage(Uri Address, string? Directory, byte[] Html)
{
    private const string Assets = "/assets/";
    private const string Document = "/index.html";
    private const int MaxCharacters = 2_000_000;

    internal static MarkdownPreviewPage Create(string markdown, string? directory) => Render(markdown, directory, NewAddress());
    private static Uri NewAddress() => new($"https://{Guid.NewGuid():N}.personaltools.invalid{Document}");
    private static MarkdownPreviewPage Render(string markdown, string? directory, Uri address) =>
        new(address, directory, Encode(markdown, new Uri(address, Assets).AbsoluteUri));

    private static byte[] Encode(string markdown, string assets) => Encoding.UTF8.GetBytes(RenderHtml(markdown, assets));
    private static string RenderHtml(string markdown, string assets) => markdown.Length <= MaxCharacters
        ? MarkdownService.BuildPreviewHtml(markdown, assets) : throw new IOException("预览/PDF 文本超过 200 万字符上限。");

    internal bool CanNavigate(string url) => Uri.TryCreate(url, UriKind.Absolute, out var target) && Address.Equals(target);
    internal MarkdownWebResource? Resolve(string url) => Uri.TryCreate(url, UriKind.Absolute, out var target) ? Resolve(target) : null;
    private MarkdownWebResource? Resolve(Uri target) => Address.Equals(target) ? new(Html, "text/html; charset=utf-8") : ResolveAsset(target);
    private MarkdownWebResource? ResolveAsset(Uri uri) => IsImageLocation(uri) ? ReadLocalAsset(uri.AbsolutePath[Assets.Length..]) : null;
    private bool IsImageLocation(Uri uri) => SameOrigin(uri) && uri.AbsolutePath.StartsWith(Assets, StringComparison.Ordinal);
    private bool SameOrigin(Uri uri) => Uri.Compare(Address, uri, UriComponents.SchemeAndServer, UriFormat.SafeUnescaped, StringComparison.OrdinalIgnoreCase) == 0;
    private MarkdownWebResource? ReadLocalAsset(string relative) => MarkdownWebResource.Read(relative, Directory);
}

internal sealed record MarkdownWebResource(byte[] Content, string Mime)
{
    private const int MaxBytes = 8 * 1024 * 1024;

    internal static MarkdownWebResource? Read(string relative, string? directory) =>
        OperationGuard.Run(new Asset(relative, directory).Load, HandleUnreadable);

    private sealed record Asset(string Relative, string? BaseDirectory)
    {
        public MarkdownWebResource? Load() => ReadLocal(Relative, BaseDirectory);
    }

    private static MarkdownWebResource? HandleUnreadable(Exception error) => error is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException
        ? null : OperationGuard.Rethrow<MarkdownWebResource?>(error);

    private static MarkdownWebResource? ReadLocal(string relative, string? directory) =>
        LocalImagePath.Resolve(relative, directory) is { } path ? Open(path) : null;

    private static MarkdownWebResource? Open(string path)
    {
        using (var input = File.OpenRead(path)) return ReadBounded(input);
    }

    private static MarkdownWebResource? ReadBounded(Stream input) =>
        input.Length is > 0 and <= MaxBytes ? Read(input, new byte[input.Length]) : null;

    private static MarkdownWebResource? Image(byte[] bytes) => ImageMime(bytes) is { } mime ? new(bytes, mime) : null;

    private static MarkdownWebResource? Read(Stream input, byte[] bytes)
    {
        input.ReadExactly(bytes);
        return Image(bytes);
    }

    private static string? ImageMime(ReadOnlySpan<byte> bytes) => bytes switch
    {
        [137, 80, 78, 71, 13, 10, 26, 10, ..] => "image/png",
        [255, 216, 255, ..] => "image/jpeg",
        [(byte)'G', (byte)'I', (byte)'F', (byte)'8', ..] => "image/gif",
        [(byte)'B', (byte)'M', ..] => "image/bmp",
        _ => null,
    };
}
