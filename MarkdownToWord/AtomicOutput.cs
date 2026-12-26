using System.IO;
using System.Runtime.CompilerServices;

namespace PersonalTools.MarkdownToWord;

// Publish only a finished, closed file. The temporary file is in the destination directory.
internal static class AtomicOutput
{
    internal static void Write(string path, Action<string> write) => WriteFullPath(Path.GetFullPath(path), write);

    // The caller can serialize cancellation with the final rename, after the writer has closed.
    internal static void WriteWithCommit(string path, Action<string> write, Action<Action> commit)
    {
        using (TempFile temp = new(Path.GetFullPath(path))) temp.Publish(write, commit);
    }

    // For compare-and-commit writers the transaction, not a subsequent rename, publishes the result.
    internal static T WithStagedFile<T>(string path, Func<string, T> stage)
    {
        using (TempFile temp = new(Path.GetFullPath(path))) return stage(temp.Path);
    }

    internal static T WriteResult<T>(string path, Func<string, T> write)
    {
        using (TempFile temp = new(Path.GetFullPath(path))) return temp.PublishResult(write);
    }

    internal static Task WriteAsync(string path, Func<string, Task> write) => WriteAsync(new TempFile(Path.GetFullPath(path)), write);

    private static async Task WriteAsync(TempFile temp, Func<string, Task> write)
    {
        using (temp) await temp.PublishAsync(write).ConfigureAwait(false);
    }

    private static void WriteFullPath(string target, Action<string> write)
    {
        using TempFile temp = new(target);
        temp.Publish(write);
    }

    private sealed class TempFile(string target) : IDisposable
    {
        internal string Path { get; } = Reserve(System.IO.Path.Combine(System.IO.Path.GetDirectoryName(target)!, System.IO.Path.GetRandomFileName()));
        private static string Reserve(string candidate)
        {
            File.Open(candidate, FileMode.CreateNew).Dispose();
            return candidate;
        }
        internal void Publish(Action<string> write)
        {
            write(Path);
            Publish();
        }
        internal void Publish(Action<string> write, Action<Action> commit)
        {
            write(Path);
            commit(Publish);
        }
        internal T PublishResult<T>(Func<string, T> write) => Complete(write(Path));
        private T Complete<T>(T result)
        {
            Publish();
            return result;
        }
        internal async Task PublishAsync(Func<string, Task> write)
        {
            await CompleteWrite(write);
            Publish();
        }
        private ConfiguredTaskAwaitable CompleteWrite(Func<string, Task> write) => write(Path).ConfigureAwait(false);
        private void Publish() => File.Move(Path, target, overwrite: true);
        public void Dispose() => DeleteTemp(Path);
    }

    private static void DeleteTemp(string temp)
    {
        try { File.Delete(temp); }
        catch (IOException) { } // Do not mask a failed export with a cleanup error.
        catch (UnauthorizedAccessException) { }
    }
}
