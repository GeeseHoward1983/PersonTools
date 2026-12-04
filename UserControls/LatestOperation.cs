using PersonalTools.Utils;

namespace PersonalTools.UserControls;

/// <summary>Runs work off the dispatcher. Only the most recent UI request may publish a result or error.</summary>
internal sealed class LatestOperation
{
    private int generation;

    public void Invalidate() => generation++;

    public Task RunAsync<T>(Func<T> read, Action<T> publish, Func<Exception, bool> handles, string context) =>
        CompleteAsync(++generation, new Request<T>(read, publish, handles, context));

    public Task LoadFileAsync<T>(string path, Func<string, T> read, Action<T> publish) =>
        RunFileAsync(path, read, publish, "处理文件时发生错误");

    public Task RunFileAsync<T>(string path, Func<string, T> read, Action<T> publish, string context) =>
        RunPathAsync(path, read, publish, IsFileLoadError, context);

    public Task RunPathAsync<T>(string path, Func<string, T> read, Action<T> publish, Func<Exception, bool> handles, string context) =>
        RunAsync(BindPath(path, read), publish, handles, context);

    private static Func<T> BindPath<T>(string path, Func<string, T> read) => () => read(path);

    public Task LoadHexAsync(string path, Action<string> publish) => LoadFileAsync(path, ReadHex, publish);

    private async Task CompleteAsync<T>(int token, Request<T> request) =>
        Complete(token, request, await Task.Run(request.Read).ConfigureAwait(true));

    private void Complete<T>(int token, Request<T> request, Result<T> result)
    {
        if (generation == token) request.Publish(result);
    }

    private static bool IsFileLoadError(Exception ex) =>
        UiOperation.IsFileError(ex) || ex is OutOfMemoryException or ArgumentException;

    private static string ReadHex(string path) => ConvertUtils.ToHexString(FileDropHelper.ReadDisplayBytes(path));

    private sealed record Request<T>(Func<T> Work, Action<T> Success, Func<Exception, bool> Handles, string Context)
    {
        public Result<T> Read() => OperationGuard.Run(ReadValue, ReadError);
        private Result<T> ReadValue() => new(Work(), null);
        private Result<T> ReadError(Exception error) => Handles(error) ? new(default!, error) : OperationGuard.Rethrow<Result<T>>(error);

        public void Publish(Result<T> result)
        {
            if (result.Error is { } error) UiOperation.Report(Context, error);
            else Success(result.Value);
        }
    }

    private sealed record Result<T>(T Value, Exception? Error);
}
