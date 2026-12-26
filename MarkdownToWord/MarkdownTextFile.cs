using System.IO;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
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
    internal MarkdownRevision? Revision { get; private set; }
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
        new(path, DecodeText(bytes, encoding), encoding) { Revision = MarkdownRevision.FromBytes(path, bytes) };

    private static string DecodeText(byte[] bytes, Encoding encoding) => RequireText(encoding.GetString(bytes.AsSpan(encoding.Preamble.Length)));

    private static string RequireText(string text) => text.Any(IsBinaryControl)
        ? throw new IOException("检测到非文本内容，无法作为 Markdown 编辑。") : text;

    private static bool IsBinaryControl(char value) => char.IsControl(value) && value is not ('\t' or '\n' or '\r' or '\f');

    internal static bool IsMarkdownPath(string path) => System.IO.Path.GetExtension(path).ToUpperInvariant() is ".MD" or ".MARKDOWN";

    private void CheckDestination()
    {
        if (!IsMarkdownPath(Path)) throw new IOException("请另存为 .md 或 .markdown 文件。");
    }

    internal void Save() => SaveAgainst(Revision);

    internal void SaveAgainst(MarkdownRevision? baseline)
    {
        ValidateSave();
        Revision = SaveValidated(baseline);
    }

    private MarkdownRevision SaveValidated(MarkdownRevision? baseline) => baseline?.IsSameTarget(Path) == true
        ? SaveExisting(baseline) : AtomicOutput.WriteResult(Path, WriteSnapshot);

    private MarkdownRevision SaveExisting(MarkdownRevision baseline) => AtomicOutput.WithStagedFile(Path, Stage(baseline));
    private Func<string, MarkdownRevision> Stage(MarkdownRevision baseline) => temp => baseline.Commit(temp, WriteSnapshot(temp));

    private MarkdownRevision WriteSnapshot(string temp)
    {
        WriteText(temp);
        return MarkdownRevision.FromFile(Path, temp);
    }

    private void ValidateSave()
    {
        CheckDestination();
        CheckSize();
    }

    private void CheckSize() => VerifySize(Encoding.GetByteCount(RequireText(Text)), Encoding.Preamble.Length);
    private static void VerifySize(int length, int preamble)
    {
        if (length > MaxBytes - preamble) throw TooLarge();
    }

    private static IOException TooLarge() => new("Markdown 超过 8 MiB 上限，未读取或覆盖目标。");
    private void WriteText(string path) => File.WriteAllText(path, Text, Encoding);
}

// Use the original bytes (including any BOM), not the editor's normalized line endings.
internal sealed record MarkdownRevision(string FileName, long Length, byte[] Digest)
{
    internal static MarkdownRevision FromBytes(string path, byte[] bytes) => new(Path.GetFullPath(path), bytes.Length, SHA256.HashData(bytes));
    internal static MarkdownRevision FromFile(string path, string staged) => new(Path.GetFullPath(path), new FileInfo(staged).Length, WordFieldFile.Fingerprint(staged));
    internal bool IsSameTarget(string path) => string.Equals(FileName, Path.GetFullPath(path), StringComparison.OrdinalIgnoreCase);

    internal MarkdownRevision Commit(string staged, MarkdownRevision next) => TryCommit(staged) ? next : throw Conflict();
    private bool TryCommit(string staged) => Utils.OperationGuard.Run(() => Publish(staged), OnFailure);
    private bool Publish(string staged) => WordFieldFile.CommitText(FileName, staged, Digest, Length);

    private static bool OnFailure(Exception error) => error switch
    {
        FileNotFoundException or DirectoryNotFoundException => false,
        COMException => throw new IOException("无法独占保存文件，请关闭占用它的程序或另存。", error),
        _ => Utils.OperationGuard.Rethrow<bool>(error),
    };

    private static IOException Conflict() => new("磁盘文件已被修改或删除。请另存为其他文件，或重新打开后再编辑。");
}
