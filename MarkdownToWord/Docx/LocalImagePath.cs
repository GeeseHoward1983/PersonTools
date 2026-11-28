using System.IO;

namespace PersonalTools.MarkdownToWord.Docx;

// Accept only relative files below the Markdown directory. Check both the lexical path and
// the resolved path: a junction in an intermediate directory must not escape the base.
internal static class LocalImagePath
{
    internal static string? Resolve(string? url, string? directory) => string.IsNullOrWhiteSpace(url) || string.IsNullOrEmpty(directory)
        ? null : ResolveRelative(Uri.UnescapeDataString(url), Path.GetFullPath(directory));

    private static string? ResolveRelative(string name, string directory) => Path.IsPathRooted(name) || name.Contains(':', StringComparison.Ordinal)
        ? null : CheckLocation(Path.GetFullPath(name, directory), directory);

    private static string? CheckLocation(string file, string directory) => IsChild(file, directory) && File.Exists(file)
        ? CheckResolved(ResolveLinks(file), ResolveLinks(directory)) : null;

    private static string? CheckResolved(string file, string directory) => IsChild(file, directory) ? file : null;
    private static bool IsChild(string file, string directory) => file.StartsWith(WithSeparator(directory), StringComparison.OrdinalIgnoreCase);
    private static string WithSeparator(string path) => Path.EndsInDirectorySeparator(path) ? path : path + Path.DirectorySeparatorChar;

    private static string ResolveLinks(string path) => ResolveSegments(path, Path.GetPathRoot(path)!);
    private static string ResolveSegments(string path, string root) => path[root.Length..].Split(Path.DirectorySeparatorChar, StringSplitOptions.RemoveEmptyEntries).Aggregate(root, ResolveChild);
    private static string ResolveChild(string parent, string name) => ResolveEntry(Path.Combine(parent, name));
    private static string ResolveEntry(string path) => File.ResolveLinkTarget(path, true)?.FullName ?? path;
}
