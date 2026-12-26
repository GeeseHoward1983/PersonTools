using System.IO;
using System.Runtime.CompilerServices;

namespace PersonalTools.Utils;

// Bounded across open tabs and tools. The synchronous core can check cancellation at I/O and row boundaries.
internal static class BackgroundWork
{
    // A concurrency cap by itself still leaves an unlimited queue of captured snapshots.
    private static readonly SemaphoreSlim Capacity = new(32, 32);
    private static readonly SemaphoreSlim Workers = new(4, 4);
    [ThreadStatic] private static WorkerContext? current;
    internal static AnalysisBudget? Budget => current?.Budget;
    internal static CancellationToken CurrentToken => current?.Token ?? default;
    internal static void CheckCancellation() => CurrentToken.ThrowIfCancellationRequested();

    internal static Task<T>? TryRunAsync<T>(Func<T> work, CancellationToken token) =>
        Capacity.Wait(0, token) ? new Job<T>(work, token).QueueAsync() : null;

    // Keep existing file-error handlers compatible, but distinguish rejection before any I/O.
    internal sealed class QueueFullException : IOException
    {
        public QueueFullException() : this("后台任务队列已满，请稍后重试。") { }
        public QueueFullException(string message) : base(message) { }
        public QueueFullException(string message, Exception innerException) : base(message, innerException) { }
    }

    private readonly struct Permit(SemaphoreSlim semaphore) : IDisposable
    {
        public void Dispose() => semaphore.Release();
    }

    private sealed record WorkerContext(CancellationToken Token)
    {
        internal AnalysisBudget Budget { get; } = new();
    }

    private readonly ref struct WorkerScope
    {
        private readonly WorkerContext? previous = current;
        internal WorkerScope(CancellationToken token) => current = new WorkerContext(token);
        public void Dispose() => current = previous;
    }

    private sealed record Job<T>(Func<T> Work, CancellationToken Token)
    {
        internal async Task<T> QueueAsync()
        {
            using (new Permit(Capacity)) return await WaitForWorkerAsync().ConfigureAwait(false);
        }

        private async Task<T> WaitForWorkerAsync()
        {
            await WaitForPermit();
            return await ExecuteWithPermit();
        }

        private ConfiguredTaskAwaitable WaitForPermit() => Workers.WaitAsync(Token).ConfigureAwait(false);
        private ConfiguredTaskAwaitable<T> ExecuteWithPermit() => RunAsync().ConfigureAwait(false);

        private async Task<T> RunAsync()
        {
            using (new Permit(Workers)) return await Task.Run(Execute, Token).ConfigureAwait(false);
        }

        private T Execute()
        {
            using (new WorkerScope(Token)) return Work();
        }
    }
}
