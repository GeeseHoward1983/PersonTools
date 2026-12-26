using System.ComponentModel;
using PersonalTools.UserControls;
using System.Windows;

namespace PersonalTools
{
    #pragma warning disable CA1515 // 符合WPF框架要求，需要保持public访问修饰符
    public partial class MainWindow : Window
    {
        #pragma warning restore CA1515
        public MainWindow()
        {
            InitializeComponent();
            ConfigureAnalyzers();
        }

        protected override void OnClosing(CancelEventArgs e)
        {
            base.OnClosing(e);
            if (e is { Cancel: false }) RequestClose(e);
        }

        private bool waitingForWrites;
        private Task PendingWrites => Task.WhenAll(MarkdownEditor.PendingExport, Base64Tool.PendingConversions);

        private void RequestClose(CancelEventArgs args)
        {
            if (waitingForWrites) args.Cancel = true;
            else CheckWrites(args, PendingWrites);
        }

        private void CheckWrites(CancelEventArgs args, Task writes)
        {
            if (writes.IsCompleted) CheckEditor(args);
            else DeferClose(args, writes);
        }

        private void DeferClose(CancelEventArgs args, Task writes)
        {
            args.Cancel = true;
            OfferWait(writes);
        }

        private void OfferWait(Task writes)
        {
            if (ConfirmWait()) WaitAndClose(writes);
        }

        private bool ConfirmWait() => MessageBox.Show(this, "文件转换或导出尚未结束，是否等写入完成后退出？", "正在写入文件",
            MessageBoxButton.YesNo, MessageBoxImage.Question) == MessageBoxResult.Yes;

        private void WaitAndClose(Task writes)
        {
            waitingForWrites = true;
            CloseAfterWrites(writes);
        }

        private async void CloseAfterWrites(Task writes)
        {
            await writes.ConfigureAwait(true);
            ScheduleClose();
        }

        // Post rather than nesting Close() if a write finished during the modal prompt.
        private void ScheduleClose() => Dispatcher.BeginInvoke(ResumeClose);

        private void ResumeClose()
        {
            waitingForWrites = false;
            Close();
        }

        private void CheckEditor(CancelEventArgs args)
        {
            if (!args.Cancel) args.Cancel = !MarkdownEditor.ConfirmLeaveDocument();
        }

        private void ConfigureAnalyzers()
        {
            ConfigurePeHost();
            ConfigureElfHost();
        }

        private void ConfigurePeHost() => PEHost.AnalyzerFactory = CreatePeAnalyzer;
        private void ConfigureElfHost() => ELFHost.AnalyzerFactory = CreateElfAnalyzer;

        private static PEAnalyzerControl CreatePeAnalyzer() => new();
        private static ELFAnalyzerControl CreateElfAnalyzer() => new();
    }
}
