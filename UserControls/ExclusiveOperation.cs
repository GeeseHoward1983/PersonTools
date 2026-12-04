using System.Runtime.CompilerServices;
using PersonalTools.Utils;

namespace PersonalTools.UserControls;

/// <summary>Serializes a dispatcher operation without blocking or queueing repeated requests.</summary>
internal sealed class ExclusiveOperation
{
    public bool IsRunning { get; private set; }

    public Task RunAsync(Func<Task> work, Action<Exception> onError) => IsRunning
        ? Task.CompletedTask : StartAsync(work, onError);

    private Task StartAsync(Func<Task> work, Action<Exception> onError)
    {
        Begin();
        return RunGuardedAsync(work, onError);
    }

    private void Begin() => IsRunning = true;

    private Task RunGuardedAsync(Func<Task> work, Action<Exception> onError) => FinishAsync(OperationGuard.RunAsync(work, onError));

    private Task FinishAsync(Task operation) => FinishAsync(operation.ConfigureAwait(true));

    private async Task FinishAsync(ConfiguredTaskAwaitable operation)
    {
        try { await operation; }
        finally { Finish(); }
    }

    private void Finish() => IsRunning = false;
}
