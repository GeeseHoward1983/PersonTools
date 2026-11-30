using PersonalTools.PEAnalyzer.Models;
using PersonalTools.Utils;
using PersonalTools.PEAnalyzer.Parsers;

namespace PersonalTools.PEAnalyzer
{
    /// <summary>
    /// 将 PEInfo 转换为「分组标题 → 键值表」的展示数据。
    /// 把对 PE 头/可选头/CLR/节等模型与 Utilities 的引用从 UI 控件中剥离，降低控件类耦合。
    /// </summary>
    internal static class PEHeaderPresenter
    {
        public static List<(string Title, Dictionary<string, string> Info)> BuildHeaderSections(PEInfo peInfo)
            => [.. EnumerateHeaderSections(peInfo)];

        private static IEnumerable<(string, Dictionary<string, string>)> EnumerateHeaderSections(PEInfo info)
            => BasicHeaders(info).Concat(ExtendedHeaders(info));

        private static (string, Dictionary<string, string>)[] BasicHeaders(PEInfo info) =>
        [
            ("文件信息", CreateFileInfo(info)), ("DOS头信息", Project(DosFields, info.DosHeader)),
            ("NT头信息", Project(NtFields, info.NtHeaders)), ("可选头信息", Project(OptionalFields, info)),
        ];

        private static IEnumerable<(string, Dictionary<string, string>)> ExtendedHeaders(PEInfo info)
            => AppendSections(OptionalClrSection(info.CLRInfo), info.SectionHeaders);

        private static IEnumerable<(string, Dictionary<string, string>)> OptionalClrSection(CLRInfo? clr)
            => clr is null ? [] : [ClrSection(clr)];

        private static IEnumerable<(string, Dictionary<string, string>)> AppendSections(
            IEnumerable<(string, Dictionary<string, string>)> groups, List<IMAGE_SECTION_HEADER> sections)
            => groups.Append(SectionsSection(sections));

        private static (string, Dictionary<string, string>) ClrSection(CLRInfo clr) => (".NET CLR信息", Project(ClrFields, clr));
        private static (string, Dictionary<string, string>) SectionsSection(List<IMAGE_SECTION_HEADER> sections)
            => ("节信息", CreateSectionInfo(sections));

        private static Dictionary<string, string> Project<T>((string Key, Func<T, string> Value)[] fields, T value)
            => fields.ToDictionary(FieldKey, FieldProjection(value));

        private static string FieldKey<T>((string Key, Func<T, string> Value) field) => field.Key;
        private static Func<(string Key, Func<T, string> Value), string> FieldProjection<T>(T value) => field => field.Value(value);

        private static Dictionary<string, string> CreateFileInfo(PEInfo info)
            => WithDriverType(Project(FileFields, info), DriverType(info.NtHeaders.FileHeader, info.OptionalHeader));

        private static string DriverType(IMAGE_FILE_HEADER file, IMAGE_OPTIONAL_HEADER optional)
            => PEHeaderDescriptions.GetDriverType(file.Characteristics, optional.Subsystem, optional.DllCharacteristics);

        private static Dictionary<string, string> WithDriverType(Dictionary<string, string> fields, string driver)
        {
            AddDriverField(fields, driver);
            return fields;
        }

        private static void AddDriverField(Dictionary<string, string> fields, string driver)
        {
            if (driver.Length != 0) fields.Add("驱动程序类型", driver);
        }

        private static readonly (string Key, Func<PEInfo, string> Value)[] FileFields =
        [
            ("文件路径", static peInfo => peInfo.FilePath),
            ("文件类型", static peInfo => PEHeaderDescriptions.GetDetailedFileType(peInfo.NtHeaders.FileHeader.Characteristics, peInfo.OptionalHeader.Subsystem)),
            ("架构", static peInfo => GetArchitectureInfo(peInfo)),
            ("位数", static peInfo => GetBitInfo(peInfo)),
        ];

        private static readonly (string Key, Func<IMAGE_DOS_HEADER, string> Value)[] DosFields =
        [
            ("签名(e_magic)", static dos => $"0x{dos.e_magic:X4} ('{ToPrintableChar(dos.e_magic & 0xFF)}{ToPrintableChar(dos.e_magic >> 8)}')"),
            ("NT头偏移(e_lfanew)", static dos => $"0x{dos.e_lfanew:X8}"),
        ];

        private static readonly (string Key, Func<IMAGE_NT_HEADERS, string> Value)[] NtFields =
        [
            ("签名", static nt => $"0x{nt.Signature:X8}"),
            ("机器类型", static nt => PEHeaderDescriptions.GetMachineTypeDescription(nt.FileHeader.Machine)),
            ("节数量", static nt => $"0x{nt.FileHeader.NumberOfSections:X4}"),
            ("时间戳", static nt => FormatTimestamp(nt.FileHeader.TimeDateStamp)),
            ("可选头大小", static nt => $"0x{nt.FileHeader.SizeOfOptionalHeader:X4}"),
            ("特征标志", static nt => $"0x{nt.FileHeader.Characteristics:X4}"),
        ];

        private static readonly (string Key, Func<PEInfo, string> Value)[] OptionalFields =
        [
            ("魔数", static peInfo => $"0x{peInfo.OptionalHeader.Magic:X4} ({peInfo.OptionalHeader.Magic switch { 0x10b => "PE32", 0x20b => "PE32+", _ => "Unknown" }})"),
            ("链接器版本", static peInfo => $"{PEHeaderDescriptions.GetLinkerVersionDescription(peInfo.OptionalHeader.MajorLinkerVersion, peInfo.OptionalHeader.MinorLinkerVersion)}"),
            ("编译器版本", static peInfo => $"{PEHeaderDescriptions.GetCompilerVersionDescription(peInfo.OptionalHeader.MajorLinkerVersion, peInfo.OptionalHeader.MinorLinkerVersion, peInfo.CLRInfo != null)}"),
            ("代码大小", static peInfo => $"0x{peInfo.OptionalHeader.SizeOfCode:X8}"),
            ("已初始化数据大小", static peInfo => $"0x{peInfo.OptionalHeader.SizeOfInitializedData:X8}"),
            ("未初始化数据大小", static peInfo => $"0x{peInfo.OptionalHeader.SizeOfUninitializedData:X8}"),
            ("入口点RVA", static peInfo => $"0x{peInfo.OptionalHeader.AddressOfEntryPoint:X8}"),
            ("代码基址", static peInfo => $"0x{peInfo.OptionalHeader.BaseOfCode:X8}"),
            ("数据基址", static peInfo => PEParserUtils.Is64Bit(peInfo.OptionalHeader) ? "N/A (PE32+)" : $"0x{peInfo.OptionalHeader.BaseOfData:X8}"),
            ("镜像基址", static peInfo => $"0x{peInfo.OptionalHeader.ImageBase:X8}"),
            ("节对齐", static peInfo => $"0x{peInfo.OptionalHeader.SectionAlignment:X8}"),
            ("文件对齐", static peInfo => $"0x{peInfo.OptionalHeader.FileAlignment:X8}"),
            ("操作系统版本", static peInfo => PEHeaderDescriptions.GetOperatingSystemVersionDescription(peInfo.OptionalHeader.MajorOperatingSystemVersion, peInfo.OptionalHeader.MinorOperatingSystemVersion)),
            ("镜像版本", static peInfo => PEHeaderDescriptions.GetImageVersionDescription(peInfo.OptionalHeader.MajorImageVersion, peInfo.OptionalHeader.MinorImageVersion)),
            ("子系统版本", static peInfo => PEHeaderDescriptions.GetSubsystemVersionDescription(peInfo.OptionalHeader.MajorSubsystemVersion, peInfo.OptionalHeader.MinorSubsystemVersion)),
            ("镜像大小", static peInfo => $"0x{peInfo.OptionalHeader.SizeOfImage:X8}"),
            ("头部大小", static peInfo => $"0x{peInfo.OptionalHeader.SizeOfHeaders:X8}"),
            ("校验和", static peInfo => $"0x{peInfo.OptionalHeader.CheckSum:X8}"),
            ("子系统", static peInfo => PEHeaderDescriptions.GetSubsystemDescription(peInfo.OptionalHeader.Subsystem)),
            ("DLL特征", static peInfo => $"0x{peInfo.OptionalHeader.DllCharacteristics:X4}"),
            ("栈保留大小", static peInfo => $"0x{peInfo.OptionalHeader.SizeOfStackReserve:X8}"),
            ("栈提交大小", static peInfo => $"0x{peInfo.OptionalHeader.SizeOfStackCommit:X8}"),
            ("堆保留大小", static peInfo => $"0x{peInfo.OptionalHeader.SizeOfHeapReserve:X8}"),
            ("堆提交大小", static peInfo => $"0x{peInfo.OptionalHeader.SizeOfHeapCommit:X8}"),
            ("数据目录数量", static peInfo => $"0x{peInfo.OptionalHeader.NumberOfRvaAndSizes:X8}"),
        ];

        private static readonly (string Key, Func<CLRInfo, string> Value)[] ClrFields =
        [
            ("运行时版本", static clr => $"v{clr.RuntimeVersion}"),
            ("架构类型", static clr => clr.Architecture),
            ("标志位", static clr => ConvertUtils.EnumerableToString(", ", clr.FlagDescriptions)),
            ("入口点", static clr => $"0x{clr.EntryPointTokenOrRva:X8}"),
            ("包含元数据", static clr => clr.HasMetaData ? "是" : "否"),
            ("包含资源", static clr => clr.HasResources ? "是" : "否"),
            ("强名称签名", static clr => clr.HasStrongNameSignature ? "是" : "否"),
        ];

        // 附加信息分组（版本/公司/版权/证书/翻译）
        public static List<(string Title, Dictionary<string, string> Info)> BuildAdditionalSections(PEInfo peInfo)
            => [.. EnumerateAdditionalSections(peInfo.AdditionalInfo)];

        private static IEnumerable<(string, Dictionary<string, string>)> EnumerateAdditionalSections(PEAdditionalInfo info)
            => AdditionalSections(info).Concat(OptionalTranslation(info));

        private static (string, Dictionary<string, string>)[] AdditionalSections(PEAdditionalInfo info)
            => [VersionSection(info), ProductSection(info), CopyrightSection(info), CertificateSection(info)];

        private static IEnumerable<(string, Dictionary<string, string>)> OptionalTranslation(PEAdditionalInfo info)
            => info.TranslationInfo.Length == 0 ? [] : [TranslationSection(info)];

        private static (string, Dictionary<string, string>) VersionSection(PEAdditionalInfo info) => ("版本信息", new()
        {
            { "文件版本", info.FileVersion },
            { "产品版本", info.ProductVersion }
        });

        private static (string, Dictionary<string, string>) ProductSection(PEAdditionalInfo info) => ("公司和产品信息", new()
        {
            { "公司名称", info.CompanyName },
            { "产品名称", info.ProductName },
            { "文件描述", info.FileDescription }
        });

        private static (string, Dictionary<string, string>) CopyrightSection(PEAdditionalInfo info) => ("版权和商标信息", new()
        {
            { "版权信息", info.LegalCopyright },
            { "商标信息", info.LegalTrademarks },
            { "原始文件名", info.OriginalFileName },
            { "内部名称", info.InternalName }
        });

        private static (string, Dictionary<string, string>) CertificateSection(PEAdditionalInfo info) => ("证书信息", new()
        {
            { "有证书项（未验签）", info.IsSigned ? "是" : "否" },
            { "证书详情", info.CertificateInfo }
        });

        private static (string, Dictionary<string, string>) TranslationSection(PEAdditionalInfo info) => ("翻译信息", new()
        {
            { "语言和代码页", info.TranslationInfo }
        });

        private static Dictionary<string, string> CreateSectionInfo(List<IMAGE_SECTION_HEADER> sections)
            => AddSectionCount(FormatSections(sections), sections.Count);

        private static Dictionary<string, string> FormatSections(List<IMAGE_SECTION_HEADER> sections)
            => sections.Index().ToDictionary(SectionTitle, SectionDetails);

        private static Dictionary<string, string> AddSectionCount(Dictionary<string, string> info, int count)
        {
            info["总计"] = $"{count} 个节";
            return info;
        }

        private static string SectionTitle((int Index, IMAGE_SECTION_HEADER Item) section)
            => $"节 {section.Index} ({GetSectionName(section.Item)})";

        private static string GetSectionName(IMAGE_SECTION_HEADER section)
            => System.Text.Encoding.Latin1.GetString(section.Name).Trim('\0');

        private static string SectionDetails((int Index, IMAGE_SECTION_HEADER Item) section) => DescribeSection(section.Item);

        private static string DescribeSection(IMAGE_SECTION_HEADER section)
            => $"RVA: 0x{section.VirtualAddress:X8}, 大小: 0x{section.VirtualSize:X8}, Raw大小: 0x{section.SizeOfRawData:X8}, 特征: 0x{section.Characteristics:X8}";

        private static string GetArchitectureInfo(PEInfo peInfo)
        {
            return peInfo.CLRInfo != null
                ? $"{PEHeaderDescriptions.GetMachineTypeDescription(peInfo.NtHeaders.FileHeader.Machine)} (.NET: {peInfo.CLRInfo.Architecture})"
                : PEHeaderDescriptions.GetMachineTypeDescription(peInfo.NtHeaders.FileHeader.Machine);
        }

        private static string GetBitInfo(PEInfo peInfo)
        {
            return peInfo.CLRInfo switch
            {
                null => PEParserUtils.Is64Bit(peInfo.OptionalHeader) ? "64位" : "32位",
                _ => peInfo.CLRInfo.Architecture switch
                {
                    "x86" => "32位",
                    "ARM" => "32位",
                    "x64" or "IA64" => "64位",
                    "ARM64" => "64位",
                    "Any CPU" => "Any CPU",
                    "Any CPU (32-bit preferred)" => "32位（首选）",
                    _ => "未知"
                }
            };
        }

        private static char ToPrintableChar(int value) => value is >= 0x20 and < 0x7F ? (char)value : '.';

        private static string FormatTimestamp(uint seconds)
            => $"{seconds:X8} ({DateTimeOffset.FromUnixTimeSeconds(seconds).LocalDateTime:yyyy-MM-dd HH:mm:ss})";
    }
}
