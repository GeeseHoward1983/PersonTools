using System.Globalization;
using System.Windows.Controls;
using System.Windows.Data;
using PersonalTools.MarkdownToWord.Models;

namespace PersonalTools.UserControls;

// Validate the converted number before DataGrid commits it to the style row.
internal static class IndentBinding
{
    public static Binding FirstLine => new(nameof(ContentStyleRow.FirstLineIndentChars)) { ValidationRules = { new IndentRule() } };

    private sealed class IndentRule() : ValidationRule(ValidationStep.ConvertedProposedValue, false)
    {
        public override ValidationResult Validate(object value, CultureInfo cultureInfo) =>
            value is double chars && ContentStyleRow.IsValidIndent(chars)
                ? ValidationResult.ValidResult : new(false, "首行缩进请输入 0–99 之间的数字，可含小数。");
    }
}
