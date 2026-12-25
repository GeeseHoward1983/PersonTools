namespace PersonalTools.PEAnalyzer.Models
{
    internal sealed record ManagedPublicType(string Name, int MetadataToken);

    // PE信息类
    internal sealed class PEInfo
    {
        public string FilePath { get; set; } = string.Empty;
        internal IMAGE_DOS_HEADER DosHeader { get; set; }
        internal IMAGE_NT_HEADERS NtHeaders { get; set; }
        internal IMAGE_OPTIONAL_HEADER OptionalHeader { get; set; }
        internal List<IMAGE_SECTION_HEADER> SectionHeaders { get; set; } = [];
        public List<ImportFunctionInfo> ImportFunctions { get; set; } = [];
        public List<ExportFunctionInfo> ExportFunctions { get; set; } = [];
        public List<ManagedPublicType> ManagedPublicTypes { get; } = [];
        public DirectoryReport Imports { get; } = new("导入");
        public DirectoryReport DelayImports { get; } = new("延迟导入");
        public DirectoryReport Exports { get; } = new("原生导出");
        public DirectoryReport Managed { get; } = new("CLR 公开类型");
        public DirectoryReport Versions { get; } = new("版本");
        public DirectoryReport Certificates { get; } = new("证书表");
        public DirectoryReport IconReport { get; } = new("图标");
        internal DirectoryReport CurrentDirectory { get; set; } = new("目录");
        internal string MetadataStatus => $"{Versions.Summary}  {Certificates.Summary}  {IconReport.Summary}";
        public List<DependencyInfo> Dependencies { get; set; } = [];
        public List<IconInfo> Icons { get; set; } = [];
        public CLRInfo? CLRInfo { get; set; }
        public PEAdditionalInfo AdditionalInfo { get; set; } = new PEAdditionalInfo();
    }
}