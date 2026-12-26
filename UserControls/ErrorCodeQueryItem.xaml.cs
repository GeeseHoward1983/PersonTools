using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using PersonalTools.ConstString;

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
            LocalizeControls();
        }

        private void LocalizeControls()
        {
            QueryButton.Content = ErrorCodeText.QueryCaption();
            LocalizeResultHeader();
        }

        private void LocalizeResultHeader() => ResultGroupBox.Header = ErrorCodeText.MessageCaption();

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
        private void PerformQuery() => ResultTextBox.Text = Query(ErrorCodeInput.Text.Trim());

        private string Query(string input) => input.Length == 0 ? ErrorCodeText.EmptyInput() : QueryNonEmpty(input);

        private string QueryNonEmpty(string input) => ErrorCodeMap is { } map
            ? QueryNumber(map, input) : QueryString(ErrorCodeMapString, input);

        private string QueryNumber(IReadOnlyDictionary<long, string> map, string input) => ParseNumericInput(input) is long code
            ? QueryNumber(map, code) : ErrorCodeText.InvalidNumber();

        private string QueryNumber(IReadOnlyDictionary<long, string> map, long code) =>
            FormatResult(code, map.GetValueOrDefault(Normalize(code)));

        private long Normalize(long code) => NormalizeNumericCode?.Invoke(code) ?? code;

        private static string QueryString(IReadOnlyDictionary<string, string>? map, string input) => map is null
            ? ErrorCodeText.MissingCatalog() : FormatResult(input, map.GetValueOrDefault(input));

        private static string FormatResult<T>(T code, string? message) => message is null
            ? ErrorCodeText.NotFound(code) : ErrorCodeText.Result(code, message);

        private long? ParseNumericInput(string input) => ParseNumericAlias?.Invoke(input) ?? ParseNumber(input);
        private static long? ParseNumber(string input) => TryParseErrorCode(input, out long code) ? code : null;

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
