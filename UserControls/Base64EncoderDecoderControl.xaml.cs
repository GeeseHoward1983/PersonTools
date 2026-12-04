using System.Text;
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
        private static readonly UTF8Encoding StrictUtf8 = new(false, true);
        private readonly LatestOperation drops = new();

        public Base64EncoderDecoderControl() => InitializeComponent();

        private void Grid_PreviewDragOver(object sender, DragEventArgs e) => UiOperation.PreviewFileDrag(sender, e);

        private void Base64Encode_Click(object sender, RoutedEventArgs e) =>
            UiOperation.WithText(Base64Input, "请输入要编码的文本", Encode);

        private void Encode(string input) => UiOperation.RunInput(() => EncodeInput(input), "Base64编码时发生错误");

        private void EncodeInput(string input) => Base64Result.Text = Convert.ToBase64String(ReadInput(input));

        private byte[] ReadInput(string input) => ConvertUtils.InputBytes(input, Base64HexInputRadio.IsChecked == true);

        private void Base64Decode_Click(object sender, RoutedEventArgs e) =>
            UiOperation.WithText(Base64Result, "请输入要解码的文本", Decode);

        private void Decode(string input) => UiOperation.RunInput(() => ShowDecoded(Convert.FromBase64String(input)), "Base64解码时发生错误");

        private void ShowDecoded(byte[] bytes) => ShowDecoded(bytes, RequiresHex(bytes));

        private void ShowDecoded(byte[] bytes, bool hex)
        {
            ShowInput(ConvertUtils.OutputString(bytes, hex));
            SelectInputMode(hex);
        }

        private void ShowInput(string text) => Base64Input.Text = text;

        private void SelectInputMode(bool hex) => (hex ? Base64HexInputRadio : Base64StringInputRadio).IsChecked = true;

        internal static bool RequiresHex(byte[] bytes) => bytes.Any(IsInvisibleControl) || !IsValidUtf8(bytes);

        private static bool IsInvisibleControl(byte value) => value is (< 32 and not (9 or 10 or 13)) or 127;

        private static bool IsValidUtf8(byte[] bytes) => OperationGuard.Run(() => ValidateUtf8(bytes), InvalidUtf8);
        private static bool InvalidUtf8(Exception error) => error is DecoderFallbackException ? false : OperationGuard.Rethrow<bool>(error);

        private static bool ValidateUtf8(byte[] bytes)
        {
            _ = StrictUtf8.GetCharCount(bytes);
            return true;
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
