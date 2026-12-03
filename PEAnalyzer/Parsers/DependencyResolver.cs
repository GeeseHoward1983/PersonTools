using PersonalTools.Utils;
using System.IO;

namespace PersonalTools.PEAnalyzer.Parsers
{
    /// <summary>为依赖树查找本机候选文件，不模拟 Windows 加载器，也不加载 DLL。</summary>
    internal static class DependencyResolver
    {
        private static readonly string[] PathDirectories = ReadPathDirectories();

        private static string[] ReadPathDirectories() => ReadPathVariable()
            .Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

        private static string ReadPathVariable() => Environment.GetEnvironmentVariable("PATH") ?? string.Empty;

        public static string? Resolve(string dllName, string? baseDir, bool? targetIs64Bit)
            => PathSafety.IsBareFileName(dllName) ? FindCandidate(dllName, SearchDirectories(baseDir, targetIs64Bit)) : null;

        private static string? FindCandidate(string dllName, IEnumerable<string?> directories)
            => FindExisting(ResolveCandidates(directories, dllName));

        private static string? FindExisting(IEnumerable<string?> paths)
            => ExistingFullPath(paths.FirstOrDefault(File.Exists));

        private static string? ExistingFullPath(string? path) => path is null ? null : Path.GetFullPath(path);

        private static IEnumerable<string?> ResolveCandidates(IEnumerable<string?> directories, string dllName)
            => directories.OfType<string>().Select(CandidatePath(dllName));

        private static Func<string, string?> CandidatePath(string name) => directory => ResolveCandidate(directory, name);

        private static string? ResolveCandidate(string directory, string dllName)
            => directory.Length == 0 ? null : Path.Join(directory, dllName);

        private static IEnumerable<string?> SearchDirectories(string? baseDir, bool? targetIs64Bit)
            => SystemDirectories(Environment.GetFolderPath(Environment.SpecialFolder.Windows), targetIs64Bit)
                .Prepend(baseDir).Concat(PathDirectories);

        private static IEnumerable<string?> SystemDirectories(string windows, bool? targetIs64Bit)
            => OrderedSystemDirectories(NativeSystemDirectory(windows),
                WindowsDirectory(windows, "SysWOW64"), targetIs64Bit).Concat([WindowsDirectory(windows, "System"), windows]);

        private static string NativeSystemDirectory(string windows)
            => WindowsDirectory(windows, NativeSystemDirectoryName()) ?? Environment.SystemDirectory;

        private static string NativeSystemDirectoryName()
            => Environment.Is64BitOperatingSystem && !Environment.Is64BitProcess ? "Sysnative" : "System32";

        private static string? WindowsDirectory(string windows, string name)
            => string.IsNullOrEmpty(windows) ? null : Path.Combine(windows, name);

        private static string?[] OrderedSystemDirectories(string system32, string? sysWow64, bool? targetIs64Bit)
            => targetIs64Bit == false ? [sysWow64, system32] : [system32, sysWow64];
    }
}
