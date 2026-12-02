using System.Globalization;
using System.IO;
using System.Threading;

namespace PersonalTools.Utils
{
    /// <summary>
    /// 轻量文件日志 sink。应用为 <c>OutputType=WinExe</c>（无控制台），<c>Console.WriteLine</c> 写出的
    /// 诊断信息实际丢失；本类把日志追加到 <c>%LocalAppData%/PersonalTools/logs/app.log</c>，
    /// 使解析/导出/兜底处理器记录的异常可被事后排查。线程安全，任何写日志失败都被吞掉，绝不影响主流程。
    /// </summary>
    internal static class AppLogger
    {
        private static readonly Lazy<LogTarget> Target = new(static () => new LogTarget());

        public static void Log(string message) => BestEffort(() => Target.Value.TryWrite(message));

#pragma warning disable CA1031 // 写日志失败不得影响主流程。
        private static void BestEffort(Action write)
        {
            try
            {
                write();
            }
            catch (Exception)
            {
                // 磁盘或互斥锁故障不影响调用方。
            }
        }
#pragma warning restore CA1031

        private sealed class MutexLease : IDisposable
        {
            public static void Write(string path, string line, Mutex? mutex) =>
                WriteWithLease(path, line, new MutexLease(mutex));

            private static void WriteWithLease(string path, string line, MutexLease lease)
            {
                using (lease)
                {
                    lease.Append(path, line);
                }
            }

            private readonly Mutex? _mutex;
            private bool _timedOut;

            public MutexLease(Mutex? mutex)
            {
                _mutex = mutex;
                WaitIfPresent(mutex);
            }

            private void WaitIfPresent(Mutex? mutex)
            {
                if (mutex is not null)
                    Wait(mutex);
            }

            private void Wait(Mutex mutex)
            {
                try
                {
                    _timedOut = !mutex.WaitOne(2000);
                }
                catch (AbandonedMutexException)
                {
                    // WaitOne 抛出此异常时已取得所有权；保留 _timedOut=false。
                }
            }

            public void Append(string path, string line)
            {
                if (!_timedOut)
                    LogFile.Append(path, line);
            }

            public void Dispose()
            {
                if (!_timedOut)
                    _mutex?.ReleaseMutex();
            }
        }

        private static class LogFile
        {
            // 写入前若达到此阈值，滚动保留一代（.1）。
            private const long MaxLogBytes = 5L * 1024 * 1024;

            public static void Append(string path, string line)
            {
                RollIfNeeded(new FileInfo(path));
                File.AppendAllText(path, line);
            }

            private static void RollIfNeeded(FileInfo file)
            {
                if (ShouldRoll(file))
                {
                    Roll(file);
                }
            }

            private static bool ShouldRoll(FileInfo file) => file.Exists && file.Length >= MaxLogBytes;

            private static void Roll(FileInfo file) => file.MoveTo(file.FullName + ".1", overwrite: true);
        }

        private sealed class LogTarget
        {
            private readonly object _gate = new();

            public LogTarget()
            {
                BestEffort(ResolvePath);
                BestEffort(OpenLock);
            }

            private string? FilePath { get; set; }
            private Mutex? Mutex { get; set; }

            public void TryWrite(string message)
            {
                if (FilePath is { } path)
                    Write(path, message);
            }

            private void Write(string path, string message) => WriteLocked(path, LogLine.Format(message), Mutex);
            private void WriteLocked(string path, string line, Mutex? mutex)
            {
                lock (_gate)
                {
                    MutexLease.Write(path, line, mutex);
                }
            }

            private void ResolvePath() => FilePath = LocalLogFile();
            // 不能创建命名互斥量时退化成进程内 lock。
            private void OpenLock() => Mutex = NewMutex();

            private static string? LocalLogFile() => LogFileIn(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData));

            private static string? LogFileIn(string localAppData) => string.IsNullOrEmpty(localAppData)
                ? null
                : PrepareLogFile(Path.Combine(localAppData, "PersonalTools", "logs"));

            private static string PrepareLogFile(string directory)
            {
                Directory.CreateDirectory(directory);
                return Path.Combine(directory, "app.log");
            }

            private static Mutex NewMutex() => new(false, @"Global\PersonalTools_AppLogger_app_log");
        }

        private static class LogLine
        {
            public static string Format(string message) =>
                string.Create(CultureInfo.InvariantCulture, $"{DateTime.Now:yyyy-MM-dd HH:mm:ss.fff} {SanitizeForLog(message)}{Environment.NewLine}");

            private static string SanitizeForLog(string message) => string.IsNullOrEmpty(message)
                ? string.Empty
                : string.Create(message.Length, message, CopySingleLine);

            private static void CopySingleLine(Span<char> destination, string source)
            {
                // 先整体复制，再在原地规范化控制符和 Unicode 行分隔符。
                source.AsSpan().CopyTo(destination);
                NormalizeLine(destination);
            }

            private static void NormalizeLine(Span<char> line)
            {
                foreach (ref char value in line)
                {
                    value = SingleLineCharacter(value);
                }
            }

            private static char SingleLineCharacter(char value) => IsLineBreaking(value) ? ' ' : value;

            private static bool IsLineBreaking(char value) => char.IsControl(value) || value is '\u2028' or '\u2029';
        }
    }
}
