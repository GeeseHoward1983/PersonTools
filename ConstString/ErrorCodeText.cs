using System.Globalization;
using System.Text;
using PersonalTools.Enums;
using PersonalTools.Utils;

namespace PersonalTools.ConstString;

internal static class ErrorCodeText
{
    internal static string QueryCaption() => Localize("Search", "查询", "查詢");
    internal static string MessageCaption() => Localize("Error message", "错误信息", "錯誤訊息");
    internal static string EmptyInput() => Localize("Enter an error code.", "请输入错误码", "請輸入錯誤碼");
    internal static string InvalidNumber() => Localize("Enter a valid number.", "输入的不是有效的数字", "輸入的不是有效的數字");
    internal static string MissingCatalog() => Localize("No error code catalog is configured.", "错误码字典未设置", "錯誤碼字典未設定");

    private static string CodeCaption() => Localize("Error code", "错误码", "錯誤碼");
    private static readonly CompositeFormat Missing = CompositeFormat.Parse(MissingTemplate());
    private static string MissingTemplate() => Localize("No information found for error code {0}.", "未找到错误码 {0} 的相关信息", "未找到錯誤碼 {0} 的相關資訊");

    internal static string NotFound<T>(T code) => string.Format(CultureInfo.CurrentCulture, Missing, code);
    internal static string Result<T>(T code, string message) => $"{CodeCaption()}: {code}\n{MessageCaption()}: {message}";

    private static string Localize(string english, string simplified, string traditional) => GlobalState.CurrentLanguageType switch
    {
        LanguageType.SimplifiedChinese => simplified,
        LanguageType.TraditionalChinese => traditional,
        _ => english
    };
}
