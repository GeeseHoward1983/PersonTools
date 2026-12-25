using PersonalTools.Utils;
using System.Windows.Controls;

namespace PersonalTools.UserControls;

// Keep earlier results inaccessible while a new version is pending, and after any failed reload.
internal sealed class AnalysisView(TabControl data, TextBlock status)
{
    private readonly LatestOperation loads = new();
    private int revision;
    internal Action<string>? InitialFailure { get; set; }
    public void Cancel() => loads.Invalidate();

    public Task LoadAsync<T>(Func<T> read, Action<T> show, Func<Exception, bool> handles)
    {
        Loading();
        return Start(read, show, handles);
    }

    private void Loading() => SetState(false, $"第 {++revision} 次加载中…");
    private Task Start<T>(Func<T> read, Action<T> show, Func<Exception, bool> handles) =>
        loads.RunReportingAsync(read, Publisher(show), handles, Failed);

    private Action<T> Publisher<T>(Action<T> show) => value => Publish(show, value);

    private void Publish<T>(Action<T> show, T value)
    {
        show(value);
        Complete();
    }

    private void Complete()
    {
        InitialFailure = null;
        ShowSuccess();
    }

    private void ShowSuccess() => SetState(true, $"第 {revision} 次加载成功 · {DateTime.Now:yyyy-MM-dd HH:mm:ss}");

    private void Failed(Exception error)
    {
        if (InitialFailure is { } report) report(error.Message);
        else ShowError(error.Message);
    }

    private void ShowError(string message) => SetState(false, $"第 {revision} 次加载失败，旧结果已隐藏：{message}");

    private void ShowData(bool visible) => data.Visibility = UiOperation.VisibleWhen(visible);

    private void SetState(bool visible, string message)
    {
        ShowData(visible);
        status.Text = message;
    }
}
