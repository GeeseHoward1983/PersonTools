using System.IO;
using System.Windows;
using System.Windows.Controls;
using PersonalTools.Utils;
using PersonalTools.Utils.Hash;

namespace PersonalTools.UserControls;

#pragma warning disable CA1515 // WPF
public partial class HashComputeControl : UserControl
#pragma warning restore CA1515
{
    private readonly LatestOperation drops = new();
    private readonly LatestOperation sha3Calculations = new();
    private readonly HashAlgorithmRow[] hashRows = CreateRows();

    public HashComputeControl()
    {
        InitializeComponent();
        BindInputs();
    }

    private void BindInputs()
    {
        HashItemsControl.ItemsSource = hashRows;
        SetupSha3();
    }

    private void SetupSha3()
    {
        InitializeSha3();
        UiOperation.WatchInputs(Sha3Inputs, Sha3Changed);
    }

    private void Sha3Changed(object sender, RoutedEventArgs e)
    {
        drops.Invalidate();
        InvalidateSha3();
    }

    private void InvalidateSha3()
    {
        sha3Calculations.Invalidate();
        if (Sha3.IsSupported) ShowSha3Result("等待计算...");
    }

    private void InitializeSha3()
    {
        UiOperation.SetSelection(SHA3AlgorithmComboBox, Sha3Algorithms());
        if (!Sha3.IsSupported) DisableSha3();
    }

    private static int[] Sha3Algorithms() => [256, 384, 512];

    private void DisableSha3()
    {
        Sha3Inputs.IsEnabled = false;
        ShowSha3Result("当前平台不支持 SHA3 算法（需 Windows 11 build 25324 及以上）");
    }

    private static HashAlgorithmRow[] CreateRows() => Array.ConvertAll(Algorithms(), static entry => new HashAlgorithmRow(entry));

    private static FileHashAlgorithm[] Algorithms() =>
        [FileHashAlgorithm.Md5, FileHashAlgorithm.Sha1, FileHashAlgorithm.Sha224Bits, FileHashAlgorithm.Sha256,
         FileHashAlgorithm.Sha384, FileHashAlgorithm.Sha512];

    private void Grid_PreviewDragOver(object sender, DragEventArgs e) => UiOperation.PreviewFileDrag(sender, e);

    private void HashCompute_Click(object sender, RoutedEventArgs e) => UiOperation.Use(RowFor(sender), ComputeRow);
    private void HashClear_Click(object sender, RoutedEventArgs e)
    {
        drops.Invalidate();
        RowFor(sender)?.Clear();
    }
    private static HashAlgorithmRow? RowFor(object sender) => (sender as Button)?.DataContext as HashAlgorithmRow;

    private static void ComputeRow(HashAlgorithmRow row) => ComputeRow(row, row.InputText);

    private static void ComputeRow(HashAlgorithmRow row, string input) =>
        UiOperation.RunInput(() => WriteRowResult(row, input), $"计算{row.Name}时发生错误");

    private static void WriteRowResult(HashAlgorithmRow row, string input) => row.Result = row.Algorithm.Compute(ReadRowBytes(row, input));
    private static byte[] ReadRowBytes(HashAlgorithmRow row, string input) => ConvertUtils.InputBytes(input, row.IsHexMode);

    private void CalculateSHA3_Click(object sender, RoutedEventArgs e) =>
        SelectSha3(SHA3InputTextBox.Text);

    private void SelectSha3(string input)
    {
        if (SHA3AlgorithmComboBox.SelectedItem is int bits) StartSha3(input, bits);
        else MessageHelper.ShowInfo("请选择SHA3算法类型");
    }

    private async void StartSha3(string input, int bits) =>
        await CalculateSha3(new Sha3Input(input, SHA3HexInputRadio.IsChecked == true, bits)).ConfigureAwait(true);

    private Task CalculateSha3(Sha3Input input) =>
        sha3Calculations.RunAsync(input.Compute, ShowSha3Result, IsSha3Error, "计算SHA3时发生错误");

    private static bool IsSha3Error(Exception ex) => UiOperation.IsInputError(ex) || ex is PlatformNotSupportedException;

    private void ClearSHA3_Click(object sender, RoutedEventArgs e)
    {
        drops.Invalidate();
        ResetSha3();
    }

    private void ResetSha3()
    {
        sha3Calculations.Invalidate();
        ClearSha3Fields();
    }

    private void ClearSha3Fields()
    {
        SHA3InputTextBox.Clear();
        if (Sha3.IsSupported) ShowSha3Result("等待计算...");
    }

    private void ShowSha3Result(string value) => SHA3ResultLabel.Content = value;

    private void HashTab_Drop(object sender, DragEventArgs e) => UiOperation.WithDroppedFile(e, LoadFile);
    private async void LoadFile(string path)
    {
        InvalidateSha3();
        await ComputeHashesAsync(path).ConfigureAwait(true);
    }

    private Task ComputeHashesAsync(string path) => drops.LoadFileAsync(path, ReadFile, ShowFile);
    private FileHashes ReadFile(string path) => ReadFile(new HashFileStream(path), path);

    // 平台哈希函数自己拉取数据；在两种同步读取入口都响应当前任务的取消请求。
    private sealed class HashFileStream(string path) : FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read)
    {
        public override int Read(Span<byte> buffer)
        {
            BackgroundWork.CheckCancellation();
            return base.Read(buffer);
        }

        public override int Read(byte[] buffer, int offset, int count)
        {
            BackgroundWork.CheckCancellation();
            return base.Read(buffer, offset, count);
        }
    }

    private void CancelFile_Click(object sender, RoutedEventArgs e) => drops.Invalidate();

    private FileHashes ReadFile(FileStream stream, string path)
    {
        using (stream) return ReadNamedFile(stream, path);
    }

    private FileHashes ReadNamedFile(Stream stream, string path) => ReadFile(stream, Path.GetFileName(path));

    private FileHashes ReadFile(Stream stream, string name) => stream.Length <= FileDropHelper.HexDisplayWarnBytes
        ? ReadSmallFile(stream, name) : new FileHashes(name, ReadLargeFile(stream), null);

    private FileHashes ReadSmallFile(Stream stream, string name) => ReadSmallFile(FileDropHelper.ReadDisplayBytes(stream), name);

    private FileHashes ReadSmallFile(byte[] bytes, string name) => new(name, ReadSmallFile(bytes), ConvertUtils.ToHexString(bytes));

    private string[] ReadSmallFile(byte[] bytes) => Array.ConvertAll(hashRows, new HashBuffer(bytes).Compute);
    private string[] ReadLargeFile(Stream stream) => Array.ConvertAll(hashRows, new HashStream(stream).Compute);

    private sealed record HashBuffer(byte[] Bytes)
    {
        public string Compute(HashAlgorithmRow row) => row.Algorithm.Compute(Bytes);
    }

    private sealed record HashStream(Stream Stream)
    {
        public string Compute(HashAlgorithmRow row) => row.Algorithm.Compute(Stream);
    }

    private void ShowFile(FileHashes result)
    {
        ShowFileHashes(result);
        ShowSha3File(result);
    }

    private void ShowFileHashes(FileHashes file)
    {
        for (int index = 0; index < file.Hashes.Length; index++) hashRows[index].FileResult = file.Format(index);
    }

    private void ShowSha3File(FileHashes result)
    {
        ResetSha3();
        DisplaySha3Input(result);
    }

    private void DisplaySha3Input(FileHashes result)
    {
        DisplaySha3Hex(result.Hex);
        ShowFileHint(result.Message);
    }

    private void DisplaySha3Hex(string? hex) => UiOperation.Use(hex, ShowSha3Hex);

    private void ShowFileHint(string text) => FileDropHint.Text = text;
    private void ShowSha3Hex(string hex) => UiOperation.ShowHex(SHA3InputTextBox, SHA3HexInputRadio, hex);

    private sealed record FileHashes(string Name, string[] Hashes, string? Hex)
    {
        public string Format(int index) => $"文件 {Name}：{Hashes[index]}";
        public string Message => Hex is null ? LargeFileMessage : NormalMessage;
        private string LargeFileMessage => $"已加载文件: {Name}（文件较大，仅计算上方各哈希）";
        private string NormalMessage => $"已加载文件: {Name}，可在上方选择 SHA3 类型并计算";
    }

    private sealed record Sha3Input(string Text, bool Hex, int Bits)
    {
        public string Compute() => ConvertUtils.ToHexString(Sha3.ComputeHash(ReadBytes(), Bits));
        private byte[] ReadBytes() => ConvertUtils.InputBytes(Text, Hex);
    }
}
