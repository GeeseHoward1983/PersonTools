using System.IO;

namespace PersonalTools.MarkdownToWord.Docx;

// Accept only relative files below the Markdown directory. Check both the lexical path and
// the resolved path: a junction in an intermediate directory must not escape the base.
internal static class LocalImagePath
{
    internal static string? Resolve(string? url, string? directory) => string.IsNullOrWhiteSpace(url) || string.IsNullOrEmpty(directory)
        ? null : ResolveLocal(DecodePath(url), Path.GetFullPath(directory));

    // Split the raw URL first: %23 belongs to the filename, whereas # starts a fragment.
    internal static string DecodePath(string url) => Uri.UnescapeDataString(PathComponent(url));
    private static string PathComponent(string url) => url.AsSpan().IndexOfAny('?', '#') is >= 0 and var end ? url[..end] : url;

    private static string? ResolveLocal(string name, string directory) => IsDrivePath(directory) ? ResolveRelative(name, directory) : null;

    private static string? ResolveRelative(string name, string directory) => string.IsNullOrWhiteSpace(name) || Path.IsPathRooted(name) || name.Contains(':', StringComparison.Ordinal)
        ? null : CheckLocation(Path.GetFullPath(name, directory), directory);

    private static string? CheckLocation(string file, string directory) => IsChild(file, directory) && HasRegularComponents(file)
        ? file : null;

    private static bool IsDrivePath(string path) => path.Length >= 3 && char.IsAsciiLetter(path[0]) && path[1] == ':' && Path.IsPathFullyQualified(path);
    private static bool IsChild(string file, string directory) => file.StartsWith(WithSeparator(directory), StringComparison.Ordinal);
    private static string WithSeparator(string path) => Path.EndsInDirectorySeparator(path) ? path : path + Path.DirectorySeparatorChar;

    private static bool HasRegularComponents(string path) => IsDrivePath(path) && CheckSegments(Path.GetPathRoot(path)!, path);
    private static bool CheckSegments(string root, string path) => CheckSegments(new SegmentPath(root), path[root.Length..].Split(Path.DirectorySeparatorChar));
    private static bool CheckSegments(SegmentPath parent, string[] names) => names.All(parent.Check) && File.Exists(parent.Current);

    private sealed class SegmentPath(string root)
    {
        internal string Current { get; private set; } = root;
        internal bool Check(string name)
        {
            Advance(name);
            return IsPlain(Current);
        }
        private void Advance(string name) => Current = Path.Combine(Current, name);
        private static bool IsPlain(string path) => (File.GetAttributes(path) & FileAttributes.ReparsePoint) == 0;
    }
}
