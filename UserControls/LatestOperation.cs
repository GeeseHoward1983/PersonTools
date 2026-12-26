using PersonalTools.Utils;

namespace PersonalTools.UserControls;

/// <summary>Dispatcher-owned operation; replacing it cancels queued and cooperative work.</summary>
internal sealed class LatestOperation
{
    // CompleteAsync owns and disposes the source; controls only hold a cancellation callback.
    private Action? cancelCurrent;
    internal bool IsRunning => cancelCurrent is not null;

    public void Invalidate()
    {
        cancelCurrent?.Invoke();
        cancelCurrent = null;
    }

    public Task RunAsync<T>(Func<T> read, Action<T> publish, Func<Exception, bool> handles, string context) =>
        RunReportingAsync(read, publish, handles, Reporter(context));

    private static Action<Exception> Reporter(string context) => error => UiOperation.Report(context, error);

    internal Task RunReportingAsync<T>(Func<T> read, Action<T> publish, Func<Exception, bool> handles, Action<Exception> failure) =>
        Start(new Request<T>(read, publish, handles, failure));

    private Task Start<T>(Request<T> request)
    {
        Invalidate();
        return Start(new CancellationTokenSource(), request);
    }

    private Task Start<T>(CancellationTokenSource source, Request<T> request)
    {
        Register(source);
        return CompleteAsync(source, request);
    }

    private void Register(CancellationTokenSource source) => cancelCurrent = source.Cancel;

    public Task LoadFileAsync<T>(string path, Func<string, T> read, Action<T> publish) =>
        RunFileAsync(path, read, publish, "处理文件时发生错误");

    public Task RunFileAsync<T>(string path, Func<string, T> read, Action<T> publish, string context) =>
        RunPathAsync(path, read, publish, IsFileLoadError, context);

    public Task RunPathAsync<T>(string path, Func<string, T> read, Action<T> publish, Func<Exception, bool> handles, string context) =>
        RunAsync(Bind(path, read), publish, handles, context);

    internal static Func<T> Bind<T>(string path, Func<string, T> read) => () => read(path);

    public Task LoadHexAsync(string path, Action<string> publish) => LoadFileAsync(path, ReadHex, publish);

    private async Task CompleteAsync<T>(CancellationTokenSource source, Request<T> request)
    {
        using (source) await CompleteOwnedAsync(source, request).ConfigureAwait(true);
    }

    private async Task CompleteOwnedAsync<T>(CancellationTokenSource source, Request<T> request)
    {
        using (new Registration(this, source)) await DispatchAsync(request, source.Token).ConfigureAwait(true);
    }

    private static Task DispatchAsync<T>(Request<T> request, CancellationToken token) =>
        AwaitCompletion(request.Execute(token).ConfigureAwait(true), token);

    private static async Task AwaitCompletion(System.Runtime.CompilerServices.ConfiguredTaskAwaitable operation, CancellationToken token)
    {
        try { await operation; }
        catch (OperationCanceledException) when (token.IsCancellationRequested) { }
    }

    private void ClearCurrent(CancellationTokenSource source)
    {
        if (cancelCurrent == source.Cancel) cancelCurrent = null;
    }

    private readonly struct Registration(LatestOperation owner, CancellationTokenSource source) : IDisposable
    {
        public void Dispose() => owner.ClearCurrent(source);
    }

    private static bool IsFileLoadError(Exception ex) => UiOperation.IsFileError(ex) || ex is ArgumentException;
    private static string ReadHex(string path) => ConvertUtils.ToHexString(FileDropHelper.ReadDisplayBytes(path));

    private sealed record Request<T>(Func<T> Work, Action<T> Success, Func<Exception, bool> Handles, Action<Exception> Failure)
    {
        public async Task Execute(CancellationToken token) => PublishCurrent(await Schedule(token).ConfigureAwait(true), token);
        private Task<Result<T>> Schedule(CancellationToken token) => BackgroundWork.TryRunAsync(Read, token) ?? Busy();
        private static Task<Result<T>> Busy() => Task.FromResult(new Result<T>(default!, new BackgroundWork.QueueFullException()));
        private void PublishCurrent(Result<T> result, CancellationToken token)
        {
            if (!token.IsCancellationRequested) Publish(result);
        }

        private Result<T> Read() => OperationGuard.Run(ReadValue, ReadError);
        private Result<T> ReadValue() => new(Work(), null);
        private Result<T> ReadError(Exception error) => Handles(error) ? new(default!, error) : OperationGuard.Rethrow<Result<T>>(error);

        public void Publish(Result<T> result)
        {
            if (result.Error is { } error) Failure(error);
            else Success(result.Value);
        }
    }

    private sealed record Result<T>(T Value, Exception? Error);
}
