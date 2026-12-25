using PersonalTools.Utils;
using System.IO;
using System.Reflection.PortableExecutable;
using PersonalTools.PEAnalyzer.Models;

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

        internal static ushort MachineOf(PEInfo info) => info.CLRInfo?.Architecture.StartsWith("Any CPU", StringComparison.Ordinal) == true
            ? (ushort)0 : info.NtHeaders.FileHeader.Machine;

        internal static string Describe(string path, ushort target) => new Candidate(path, target).Inspect();

        private sealed record Candidate(string Path, ushort Target)
        {
            public string Inspect() => OperationGuard.Run(Read, Unknown);
            private static string Unknown(Exception error) => IsReadError(error) ? "候选架构未知" : OperationGuard.Rethrow<string>(error);
            private static bool IsReadError(Exception error) => error is IOException or UnauthorizedAccessException or BadImageFormatException or ArgumentException;

            private string Read()
            {
                BackgroundWork.CheckCancellation();
                return ReadHeaders();
            }

            private string ReadHeaders()
            {
                using (var stream = File.OpenRead(Path)) return InspectHeaders(stream);
            }

            private string InspectHeaders(Stream stream)
            {
                using (var reader = new PEReader(stream)) return DescribeHeaders(reader.PEHeaders);
            }

            private string DescribeHeaders(PEHeaders headers) => headers.PEHeader is null ? "候选架构未知" : Match(headers.CoffHeader.Machine, headers.CorHeader);
            private string Match(Machine machine, CorHeader? clr) => IsNeutral(machine, clr) ? "AnyCPU，架构待定" : MatchMachine(machine);
            private static bool IsNeutral(Machine machine, CorHeader? clr) => machine == Machine.I386 && clr is not null && NeutralFlags(clr.Flags);
            private static bool NeutralFlags(CorFlags flags) => (flags & (CorFlags.ILOnly | CorFlags.Requires32Bit)) == CorFlags.ILOnly || flags.HasFlag(CorFlags.Prefers32Bit);
            private string MatchMachine(Machine machine) => Known(machine) && Known((Machine)Target) ? Compare(machine) : $"{machine}，架构待定";
            private static bool Known(Machine machine) => machine is Machine.Amd64 or Machine.Arm64 or Machine.I386 or Machine.ArmThumb2 or Machine.IA64;
            private string Compare(Machine machine) => (ushort)machine == Target ? $"{machine}，架构匹配" : $"{machine}，架构不匹配";
        }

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
