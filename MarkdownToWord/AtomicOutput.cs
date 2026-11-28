using System.IO;

namespace PersonalTools.MarkdownToWord;

// Publish only a finished, closed file. The temporary file is in the destination directory.
internal static class AtomicOutput
{
    internal static void Write(string path, Action<string> write) => WriteFullPath(Path.GetFullPath(path), write);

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
        internal void Publish(Action<string> write) => AtomicOutput.Publish(Path, target, write);
        public void Dispose() => DeleteTemp(Path);
    }

    private static void Publish(string temp, string target, Action<string> write)
    {
        write(temp);
        File.Move(temp, target, overwrite: true);
    }

    private static void DeleteTemp(string temp)
    {
        try { File.Delete(temp); }
        catch (IOException) { } // Do not mask a failed export with a cleanup error.
        catch (UnauthorizedAccessException) { }
    }
}
