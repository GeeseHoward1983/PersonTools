using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace PersonalTools.UserControls
{
    /// <summary>
    /// ErrorCodeQueryItem.xaml 的交互逻辑
    /// </summary>
    #pragma warning disable CA1515 // 符合WPF框架要求，需要保持public访问修饰符
    public partial class ErrorCodeQueryItem : UserControl
    {
        #pragma warning restore CA1515
        // 依赖属性定义
        public static readonly DependencyProperty ErrorCodeMapLongProperty =
            DependencyProperty.Register(nameof(ErrorCodeMap), typeof(IReadOnlyDictionary<long, string>), typeof(ErrorCodeQueryItem));

        public static readonly DependencyProperty ErrorCodeMapStringProperty =
            DependencyProperty.Register(nameof(ErrorCodeMapString), typeof(IReadOnlyDictionary<string, string>), typeof(ErrorCodeQueryItem));

        #pragma warning disable CA2227 // 符合WPF依赖属性要求，需要公共setter
        public IReadOnlyDictionary<long, string>? ErrorCodeMap
        {
            get => (IReadOnlyDictionary<long, string>?)GetValue(ErrorCodeMapLongProperty);
            set => SetValue(ErrorCodeMapLongProperty, value);
        }

        public IReadOnlyDictionary<string, string>? ErrorCodeMapString
        {
            get => (IReadOnlyDictionary<string, string>?)GetValue(ErrorCodeMapStringProperty);
            set => SetValue(ErrorCodeMapStringProperty, value);
        }
        #pragma warning restore CA2227

        internal Func<long, long>? NormalizeNumericCode { get; set; }

        internal Func<string, long?>? ParseNumericAlias { get; set; }

        public ErrorCodeQueryItem()
        {
            InitializeComponent();
        }

        // 查询按钮点击事件
        private void QueryButton_Click(object sender, RoutedEventArgs e)
        {
            PerformQuery();
        }

        // 输入框回车键事件
        private void ErrorCodeInput_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Enter)
            {
                PerformQuery();
            }
        }

        // 执行查询
        private void PerformQuery()
        {
            string input = ErrorCodeInput.Text.Trim();

            // 首先尝试使用数字类型的错误码字典
            ResultTextBox.Text = string.IsNullOrWhiteSpace(input) switch
            {
                true => "请输入错误码",
                _ => ErrorCodeMap switch
                {
                    null => ErrorCodeMapString switch
                    {
                        null => "错误码字典未设置",
                        _ => ErrorCodeMapString.TryGetValue(input, out string? errorMessage) switch
                        {
                            true => $"错误码: {input}\n错误信息: {errorMessage}",
                            false => $"未找到错误码 {input} 的相关信息"
                        }
                    },
                    _ => TryParseNumericInput(input, out long errorCode) switch
                    {
                        true => ErrorCodeMap.TryGetValue(NormalizeNumericCode?.Invoke(errorCode) ?? errorCode, out string? errorMessage) switch
                        {
                            true => $"错误码: {errorCode}\n错误信息: {errorMessage}",
                            false => $"未找到错误码 {errorCode} 的相关信息"
                        },
                        false => "输入的不是有效的数字"
                    }
                }
            };
        }

        private bool TryParseNumericInput(string input, out long code)
        {
            if (ParseNumericAlias?.Invoke(input) is long alias)
            {
                code = alias;
                return true;
            }

            return TryParseErrorCode(input, out code);
        }

        // 十进制支持符号；十六进制使用 0x/0X 前缀，只接受 long 的非负范围。
        // 目录若有别名，在解析之后转换查表键。
        private static bool TryParseErrorCode(string input, out long value)
        {
            return input.StartsWith("0x", StringComparison.OrdinalIgnoreCase) switch
            {
                true => long.TryParse(input.AsSpan(2), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out value) && value >= 0,
                _ => long.TryParse(input, NumberStyles.Integer, CultureInfo.InvariantCulture, out value)
            };
        }
    }
}