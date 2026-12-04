using System.Windows;
using System.Windows.Threading;
using PersonalTools.Utils;

namespace PersonalTools;

#pragma warning disable CA1515 // WPF
public partial class App : Application
#pragma warning restore CA1515
{
    protected override void OnStartup(StartupEventArgs e)
    {
        RegisterUnhandledEvents();
        base.OnStartup(e);
    }

    protected override void OnExit(ExitEventArgs e)
    {
        UnregisterUnhandledEvents();
        base.OnExit(e);
    }

    private void RegisterUnhandledEvents()
    {
        DispatcherUnhandledException += OnDispatcherException;
        RegisterBackgroundEvents();
    }

    private static void RegisterBackgroundEvents()
    {
        RegisterDomainHandler();
        TaskScheduler.UnobservedTaskException += OnTaskException;
    }

    private static void RegisterDomainHandler() => AppDomain.CurrentDomain.UnhandledException += OnUnhandledException;

    private void UnregisterUnhandledEvents()
    {
        DispatcherUnhandledException -= OnDispatcherException;
        UnregisterBackgroundEvents();
    }

    private static void UnregisterBackgroundEvents()
    {
        UnregisterDomainHandler();
        TaskScheduler.UnobservedTaskException -= OnTaskException;
    }

    private static void UnregisterDomainHandler() => AppDomain.CurrentDomain.UnhandledException -= OnUnhandledException;

    private static void OnDispatcherException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        e.Handled = true;
        ReportDispatcherFailure(e.Exception);
    }

    private static void ReportDispatcherFailure(Exception error) => ReportFailure(error, "DispatcherUnhandledException", "发生未处理的错误，操作未能完成。");

    private static void OnTaskException(object? sender, UnobservedTaskExceptionEventArgs e)
    {
        LogFailure("UnobservedTaskException", e.Exception);
        e.SetObserved();
    }

    private static void OnUnhandledException(object sender, UnhandledExceptionEventArgs e)
    {
        if (e.ExceptionObject is Exception error) ReportUnhandledFailure(error);
    }

    private static void ReportUnhandledFailure(Exception error) => ReportFailure(error, "UnhandledException", "发生严重错误。");

    private static void ReportFailure(Exception error, string context, string message)
    {
        LogFailure(context, error);
        ShowErrorSafely(message);
    }

    private static void LogFailure(string context, Exception error) => AppLogger.Log($"[{context}] {error}");

    private static void ShowErrorSafely(string message) => OperationGuard.Run(() => MessageHelper.ShowError(message), LogDisplayFailure);

    private static void LogDisplayFailure(Exception error) => LogFailure("显示错误提示失败", error);
}
