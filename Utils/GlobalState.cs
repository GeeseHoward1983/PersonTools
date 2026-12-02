using System.Globalization;
using PersonalTools.Enums;

namespace PersonalTools.Utils
{
    /// <summary>缓存应用程序首次访问时的界面语言。</summary>
    internal static class GlobalState
    {
        public static LanguageType CurrentLanguageType { get; } = GetLanguageType(CultureInfo.CurrentUICulture);

        internal static LanguageType GetLanguageType(CultureInfo culture) =>
            IsChinese(culture) ? ChineseLanguageType(culture.Name) : LanguageType.English;

        private static bool IsChinese(CultureInfo culture) => culture.TwoLetterISOLanguageName == "zh";

        private static LanguageType ChineseLanguageType(string name) =>
            IsTraditional(name) ? LanguageType.TraditionalChinese : LanguageType.SimplifiedChinese;

        private static bool IsTraditional(string name) =>
            name.StartsWith("zh-Hant", StringComparison.OrdinalIgnoreCase) || IsTraditionalRegion(name);

        private static bool IsTraditionalRegion(string name) => name is "zh-TW" or "zh-HK" or "zh-MO" or "zh-CHT";
    }
}
