using Microsoft.Win32;
using System.IO;
using PersonalTools.MarkdownToWord;
using System.Windows;
using System.Windows.Controls;
using PersonalTools.Utils;

namespace PersonalTools.UserControls
{
    /// <summary>
    /// Base64EncoderDecoderControl.xaml 的交互逻辑
    /// </summary>
    #pragma warning disable CA1515 // 符合WPF框架要求，需要保持public访问修饰符
    public partial class Base64EncoderDecoderControl : UserControl
    {
        #pragma warning restore CA1515
        private readonly LatestOperation drops = new();

        public Base64EncoderDecoderControl()
        {
            InitializeComponent();
            UiOperation.WatchInputs(this, InputChanged);
        }

        private void InputChanged(object sender, RoutedEventArgs e) => drops.Invalidate();

        private void Grid_PreviewDragOver(object sender, DragEventArgs e) => UiOperation.PreviewFileDrag(sender, e);

        private void Base64Encode_Click(object sender, RoutedEventArgs e) => Encode(Base64Input.Text, Base64HexInputRadio.IsChecked == true);

        private async void Encode(string input, bool hex) => await EncodeAsync(input, hex).ConfigureAwait(true);
        private Task EncodeAsync(string input, bool hex) => drops.RunAsync(Encoder(input, hex), ShowEncodedFile, UiOperation.IsInputError, "Base64 编码失败");
        private static Func<string> Encoder(string input, bool hex) => () => EncodeText(input, hex);

        private static string EncodeText(string input, bool hex) => Convert.ToBase64String(ConvertUtils.InputBytes(input, hex));

        private void Base64Decode_Click(object sender, RoutedEventArgs e) => Decode(Base64Result.Text);

        private async void Decode(string input) => await DecodeAsync(input).ConfigureAwait(true);
        private Task DecodeAsync(string input) => drops.RunAsync(Decoder(input), ShowDecoded, UiOperation.IsInputError, "Base64 解码失败");
        private static Func<(string, bool)> Decoder(string input) => () => DecodeText(input);

        private static (string Text, bool Hex) DecodeText(string input) => DecodeBytes(Convert.FromBase64String(input));
        private static (string, bool) DecodeBytes(byte[] bytes) => FormatBytes(bytes, RequiresHex(bytes));
        private static (string, bool) FormatBytes(byte[] bytes, bool hex) => (ConvertUtils.OutputString(bytes, hex), hex);

        private void ShowDecoded((string Text, bool Hex) result)
        {
            ShowInput(result.Text);
            SelectInputMode(result.Hex);
        }

        private void ShowInput(string text) => Base64Input.Text = text;

        private void SelectInputMode(bool hex) => (hex ? Base64HexInputRadio : Base64StringInputRadio).IsChecked = true;

        internal static bool RequiresHex(byte[] bytes) => ConvertUtils.RequiresHex(bytes);

        private readonly LatestOperation files = new();

        private void EncodeFile_Click(object sender, RoutedEventArgs e) => SelectSource(true);
        private void DecodeFile_Click(object sender, RoutedEventArgs e) => SelectSource(false);
        private void SelectSource(bool encode) => UiOperation.PickFile(new OpenFileDialog(), path => SelectOutput(path, encode));
        private void SelectOutput(string path, bool encode) => UiOperation.PickFile(new SaveFileDialog(), target => ConvertFile(path, target, encode));

        private async void ConvertFile(string source, string target, bool encode)
        {
            await RunFile(new FileJob(source, target, encode)).ConfigureAwait(true);
        }

        // A superseded job can still be flushing/cleaning its temporary file during shutdown.
        internal Task PendingConversions { get; private set; } = Task.CompletedTask;

        private Task RunFile(FileJob job)
        {
            BeginProgress(job);
            return TrackConversion(StartFile(job));
        }

        private Task TrackConversion(Task current)
        {
            PendingConversions = JoinPending(current);
            return current;
        }

        private Task JoinPending(Task current) => PendingConversions.IsCompleted ? current : Task.WhenAll(PendingConversions, current);

        private void ReplaceJob(FileJob job)
        {
            activeFile?.TryCancel();
            activeFile = job;
        }

        private FileJob? activeFile;
        private void BeginProgress(FileJob job)
        {
            ReplaceJob(job);
            InitProgress(job);
        }

        private void InitProgress(FileJob job)
        {
            SetStatus("转换中… 0%");
            job.Progress = CreateProgress(job);
        }

        private Progress<int> CreateProgress(FileJob job) => new(percent => ShowProgress(job, percent));
        private void ShowProgress(FileJob job, int percent)
        {
            if (ReferenceEquals(activeFile, job)) SetStatus($"转换中… {percent}%");
        }

        private Task StartFile(FileJob job) => files.RunReportingAsync(job.Run, ShowStatus, IsFileError, ShowError);
        private static bool IsFileError(Exception ex) => UiOperation.IsFileError(ex) || UiOperation.IsInputError(ex);
        private void ShowError(Exception error) => ShowStatus($"失败：{error.Message}");
        private void ShowStatus(string text)
        {
            activeFile = null;
            SetStatus(text);
        }

        private void SetStatus(string text) => FileStatus.Text = text;
        private void CancelFile_Click(object sender, RoutedEventArgs e)
        {
            if (activeFile?.TryCancel() == true) CancelFile();
        }

        private void CancelFile()
        {
            files.Invalidate();
            ShowStatus("已请求取消");
        }

        private sealed record FileJob(string Source, string Target, bool Encode)
        {
            public IProgress<int>? Progress { get; set; }
            public string Run()
            {
                ValidatePaths();
                Publish();
                return "文件转换完成";
            }

            // A cancellation can win until the rename starts. If it loses, keep the real
            // success/error callback. Only workers take this lock, never the Dispatcher.
            private static readonly Lock Publications = new();
            private int state;
            private const int Cancelled = 1;
            private const int Publishing = 2;
            internal bool TryCancel() => Claim(Cancelled);
            private bool Claim(int next) => Interlocked.CompareExchange(ref state, next, 0) == 0;
            private void Publish() => AtomicOutput.WriteWithCommit(Target, Write, Commit);

            private void Commit(Action publish)
            {
                lock (Publications) PublishIfCurrent(publish);
            }

            private void PublishIfCurrent(Action publish)
            {
                BackgroundWork.CheckCancellation();
                if (Claim(Publishing)) publish();
            }

            private void ValidatePaths()
            {
                if (string.Equals(Source, Target, StringComparison.OrdinalIgnoreCase)) throw new IOException("请选择不同的输出文件。");
            }

            private void Write(string temp)
            {
                using (FileStream input = File.OpenRead(Source)) TransferToFile(input, temp);
            }

            private void TransferToFile(Stream input, string temp)
            {
                using (FileStream output = File.OpenWrite(temp)) Transfer(input, output);
            }

            private void Transfer(Stream input, Stream output) => new Base64FileTransfer(input, output, Progress).Run(Encode);
        }

        private void Base64Clear_Click(object sender, RoutedEventArgs e)
        {
            drops.Invalidate();
            ClearText();
        }

        private void ClearText()
        {
            Base64Input.Clear();
            Base64Result.Clear();
        }

        private void Base64Tab_Drop(object sender, DragEventArgs e) => UiOperation.WithDroppedFile(e, LoadFile);

        private async void LoadFile(string path) => await drops.LoadFileAsync(path, EncodeFile, ShowFile).ConfigureAwait(true);

        private static (string Hex, string Base64) EncodeFile(string path) => EncodeFile(FileDropHelper.ReadDisplayBytes(path));

        private static (string Hex, string Base64) EncodeFile(byte[] bytes) =>
            (ConvertUtils.ToHexString(bytes), Convert.ToBase64String(bytes));

        private void ShowEncodedFile(string text) => Base64Result.Text = text;
        private void ShowHexFile(string text) => UiOperation.ShowHex(Base64Input, Base64HexInputRadio, text);

        private void ShowFile((string Hex, string Base64) result)
        {
            ShowHexFile(result.Hex);
            ShowEncodedFile(result.Base64);
        }
    }
}
