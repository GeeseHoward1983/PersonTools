namespace PersonalTools.PEAnalyzer.Models
{
    // 导入函数信息
    internal sealed class ImportFunctionInfo
    {
        public string DllName { get; set; } = string.Empty;
        public string FunctionName { get; set; } = string.Empty;
        public int Ordinal { get; set; }
        public bool IsOrdinalImport { get; set; }
        public ushort? Hint { get; set; }
        public int? ImportOrdinal => IsOrdinalImport ? Ordinal : null;
        public string ImportType => IsOrdinalImport ? "序号" : "名称";
        public bool IsDelayLoaded { get; set; }   // 添加延迟加载标记

        // 序号显示属性：同时显示十进制和十六进制。PE 序号为 16 位，用 X4 补齐 4 位十六进制
        public string OrdinalDisplay => ImportOrdinal is int number ? $"{number} (0x{number:X4})" : string.Empty;
    }
}