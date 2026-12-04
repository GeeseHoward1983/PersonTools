using System.Windows;
using System.Windows.Controls;
using PersonalTools.Utils;

namespace PersonalTools.UserControls
{
    /// <summary>
    /// UrlEncoderDecoderControl.xaml 的交互逻辑
    /// </summary>
    #pragma warning disable CA1515 // 符合WPF框架要求，需要保持public访问修饰符
    public partial class UrlEncoderDecoderControl : UserControl
    {
        #pragma warning restore CA1515
        public UrlEncoderDecoderControl()
        {
            InitializeComponent();
        }

        // URL编码
        private void UrlEncode_Click(object sender, RoutedEventArgs e) =>
            UiOperation.WithText(UrlInput, "请输入要编码的URL", Encode);

        // URL解码
        private void UrlDecode_Click(object sender, RoutedEventArgs e) =>
            UiOperation.WithText(UrlResult, "输出框中没有可解码的内容", Decode);

        private void Encode(string input) => UrlResult.Text = Uri.EscapeDataString(input);
        private void Decode(string input) => UrlInput.Text = Uri.UnescapeDataString(input);

        // URL清空
        private void UrlClear_Click(object sender, RoutedEventArgs e)
        {
            UrlInput.Clear();
            UrlResult.Clear();
        }
    }
}
