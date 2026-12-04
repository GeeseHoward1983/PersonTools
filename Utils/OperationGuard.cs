using System.Runtime.CompilerServices;
using System.Runtime.ExceptionServices;

namespace PersonalTools.Utils;

internal static class OperationGuard
{
    public static void Run(Action action, Action<Exception> handle) => new Boundary(handle).Run(action);

    public static T Run<T>(Func<T> action, Func<Exception, T> handle) => new Attempt<T>(action, handle).Run();

    public static Task RunAsync(Func<Task> action, Action<Exception> handle) => new Boundary(handle).RunAsync(InvokeAsync(action));
    private static async Task InvokeAsync(Func<Task> action) => await action().ConfigureAwait(true);

    public static T Rethrow<T>(Exception error)
    {
        ExceptionDispatchInfo.Throw(error);
        return default!;
    }

    public static void Rethrow(Exception error) => ExceptionDispatchInfo.Throw(error);

    private sealed class Boundary(Action<Exception> handle)
    {
        public void Run(Action operation)
        {
            try { operation(); }
#pragma warning disable CA1031 // The receiver handles expected errors or rethrows with the original stack.
            catch (Exception error) { Handle(error); }
#pragma warning restore CA1031
        }

        public Task RunAsync(Task operation) => AwaitAsync(operation.ConfigureAwait(true));

        private async Task AwaitAsync(ConfiguredTaskAwaitable operation)
        {
            try { await operation; }
#pragma warning disable CA1031 // The receiver handles expected errors or rethrows with the original stack.
            catch (Exception error) { Handle(error); }
#pragma warning restore CA1031
        }

        private void Handle(Exception error) => handle(error);
    }

    private sealed class Attempt<T>(Func<T> action, Func<Exception, T> handle)
    {
        private T result = default!;

        public T Run()
        {
            OperationGuard.Run(Invoke, Recover);
            return result;
        }

        private void Invoke() => result = action();
        private void Recover(Exception error) => result = handle(error);
    }
}
