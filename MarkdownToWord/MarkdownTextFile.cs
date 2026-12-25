using System.IO;
using System.Text;

namespace PersonalTools.MarkdownToWord;

internal sealed record MarkdownTextFile(string Path, string Text, Encoding Encoding)
{
    internal const int MaxBytes = 8 * 1024 * 1024;
    private static readonly Encoding NoBomUtf8 = new UTF8Encoding(false, true);
    private static readonly Encoding[] BomEncodings = CreateBomEncodings();
    private static Encoding[] CreateBomEncodings() =>
    [
        Utf32(false), Utf32(true), Utf16(false), Utf16(true), new UTF8Encoding(true, true),
    ];

    private static UTF32Encoding Utf32(bool bigEndian) => new(bigEndian, true, true);
    private static UnicodeEncoding Utf16(bool bigEndian) => new(bigEndian, true, true);
    internal string? FilePath => Path.Length == 0 ? null : Path;
    internal static Encoding DefaultEncoding => NoBomUtf8;

    internal static MarkdownTextFile Read(string path, bool legacy) => Decode(System.IO.Path.GetFullPath(path), ReadBytes(path), legacy);

    private static byte[] ReadBytes(string path)
    {
        using (FileStream input = File.OpenRead(path)) return ReadBytes(input, input.Length);
    }

    private static byte[] ReadBytes(Stream input, long length) => length <= MaxBytes
        ? ReadExactly(input, new byte[length]) : throw TooLarge();

    private static byte[] ReadExactly(Stream input, byte[] bytes)
    {
        input.ReadExactly(bytes);
        return bytes;
    }

    internal static MarkdownTextFile Decode(string path, byte[] bytes, bool legacy) =>
        Decode(path, bytes, Detect(bytes) ?? SelectEncoding(legacy));

    private static Encoding? Detect(byte[] bytes) => BomEncodings.FirstOrDefault(PrefixFilter(bytes));
    private static Func<Encoding, bool> PrefixFilter(byte[] bytes) => encoding => HasPrefix(bytes, encoding);
    private static bool HasPrefix(byte[] bytes, Encoding encoding) => bytes.AsSpan().StartsWith(encoding.Preamble);
    private static Encoding SelectEncoding(bool legacy) => legacy ? LegacyEncoding() : NoBomUtf8;
    private static Encoding LegacyEncoding() => CodePagesEncodingProvider.Instance.GetEncoding(54936, EncoderFallback.ExceptionFallback, DecoderFallback.ExceptionFallback)!;
    private static MarkdownTextFile Decode(string path, byte[] bytes, Encoding encoding) =>
        new(path, RequireText(encoding.GetString(bytes.AsSpan(encoding.Preamble.Length))), encoding);

    private static string RequireText(string text) => text.Any(IsBinaryControl)
        ? throw new IOException("检测到非文本内容，无法作为 Markdown 编辑。") : text;

    private static bool IsBinaryControl(char value) => char.IsControl(value) && value is not ('\t' or '\n' or '\r' or '\f');

    internal static bool IsMarkdownPath(string path) => System.IO.Path.GetExtension(path).ToUpperInvariant() is ".MD" or ".MARKDOWN";

    private void CheckDestination()
    {
        if (!IsMarkdownPath(Path)) throw new IOException("请另存为 .md 或 .markdown 文件。");
    }

    internal void Save()
    {
        ValidateSave();
        AtomicOutput.Write(Path, WriteText);
    }

    private void ValidateSave()
    {
        CheckDestination();
        CheckSize();
    }

    private void CheckSize() => VerifySize(Encoding.GetByteCount(Text), Encoding.Preamble.Length);
    private static void VerifySize(int length, int preamble)
    {
        if (length > MaxBytes - preamble) throw TooLarge();
    }

    private static IOException TooLarge() => new("Markdown 超过 8 MiB 上限，未读取或覆盖目标。");
    private void WriteText(string path) => File.WriteAllText(path, Text, Encoding);
}
