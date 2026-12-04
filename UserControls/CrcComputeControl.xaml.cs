using System.Globalization;
using System.Windows.Controls;
using PersonalTools.Utils;
using PersonalTools.Utils.Hash;

namespace PersonalTools.UserControls
{
    /// <summary>
    /// CrcComputeControl.xaml 的交互逻辑
    /// </summary>
    #pragma warning disable CA1515 // 符合WPF框架要求，需要保持public访问修饰符
    public partial class CrcComputeControl : UserControl
    {
        #pragma warning restore CA1515
        private readonly LatestOperation drops = new();
        private readonly LatestOperation calculations = new();

        public CrcComputeControl()
        {
            InitializeComponent();
            UiOperation.SetSelection(CRCAlgorithmComboBox, CrcCalculator.Algorithms);
        }

        private void CalculateCRC_Click(object sender, System.Windows.RoutedEventArgs e)
        {
            if (CRCAlgorithmComboBox.SelectedItem is CrcAlgorithm algorithm) CalculateCrc(algorithm);
            else MessageHelper.ShowInfo("请选择一个CRC算法");
        }

        private void CalculateCrc(CrcAlgorithm algorithm) =>
            UiOperation.WithText(CRCInputTextBox, "请输入要计算CRC的值", input => StartCalculation(input, algorithm));

        private async void StartCalculation(string input, CrcAlgorithm algorithm) =>
            await CalculateAsync(new CrcInput(input, CRCHexInputRadio.IsChecked == true, algorithm)).ConfigureAwait(true);

        private Task CalculateAsync(CrcInput input) =>
            calculations.RunAsync(input.Compute, ShowResult, UiOperation.IsInputError, "计算CRC时发生错误");

        private void ShowResult(string value) => CRCResultLabel.Content = value;

        private sealed record CrcInput(string Text, bool Hex, CrcAlgorithm Algorithm)
        {
            public string Compute() => Format(CrcCalculator.Compute(ConvertUtils.InputBytes(Text, Hex), Algorithm));
            private string Format(uint crc) => crc.ToString(WidthFormat(Algorithm.Width), CultureInfo.InvariantCulture);
            private static string WidthFormat(int width) => width <= 8 ? "X2" : WordFormat(width);
            private static string WordFormat(int width) => width <= 16 ? "X4" : "X8";
        }

        private void ClearCRC_Click(object sender, System.Windows.RoutedEventArgs e)
        {
            drops.Invalidate();
            ClearCalculation();
        }

        private void ClearCalculation()
        {
            calculations.Invalidate();
            ResetFields();
        }

        private void ResetFields()
        {
            CRCInputTextBox.Clear();
            ShowResult("等待计算...");
        }

        private void CrcTab_Drop(object sender, System.Windows.DragEventArgs e) => UiOperation.WithDroppedFile(e, LoadFile);

        private void Grid_PreviewDragOver(object sender, System.Windows.DragEventArgs e) => UiOperation.PreviewFileDrag(sender, e);

        private async void LoadFile(string path) => await drops.LoadHexAsync(path, ShowFile).ConfigureAwait(true);

        private void ShowFile(string hex)
        {
            ClearCalculation();
            UiOperation.ShowHex(CRCInputTextBox, CRCHexInputRadio, hex);
        }
    }
}
