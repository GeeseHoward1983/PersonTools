using PersonalTools.Utils;
using System.IO;

namespace PersonalTools.PEAnalyzer.Parsers
{
    /// <summary>为依赖树查找本机候选文件，不模拟 Windows 加载器，也不加载 DLL。</summary>
    internal static class DependencyResolver
    {
        private static readonly string[] PathDirectories = (Environment.GetEnvironmentVariable("PATH") ?? string.Empty)
            .Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

        public static string? Resolve(string dllName, string? baseDir, bool? targetIs64Bit)
            => PathSafety.IsBareFileName(dllName) ? FindCandidate(dllName, SearchDirectories(baseDir, targetIs64Bit)) : null;

        private static string? FindCandidate(string dllName, IEnumerable<string?> directories)
            => directories.OfType<string>().Select(dir => ResolveCandidate(dir, dllName)).FirstOrDefault(File.Exists);

        private static string? ResolveCandidate(string directory, string dllName)
        {
            try { return string.IsNullOrEmpty(directory) ? null : Path.GetFullPath(Path.Combine(directory, dllName)); }
            catch (Exception ex) when (IsPathError(ex)) { return null; }
        }

        private static bool IsPathError(Exception ex)
            => ex is ArgumentException or IOException or NotSupportedException or System.Security.SecurityException;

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
