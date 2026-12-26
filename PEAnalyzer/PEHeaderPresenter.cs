using System.Runtime.InteropServices;
using System.Text;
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

        private static readonly (string Key, Func<PEInfo, string> Value)[] FileFields = CreateFileFields();

        private static (string Key, Func<PEInfo, string> Value)[] CreateFileFields()
            => [.. CreateFileIdentity(), .. CreateFileTarget()];

        private static (string Key, Func<PEInfo, string> Value)[] CreateFileIdentity() =>
        [
            ("文件路径", FilePath),
            ("文件类型", DetailedFileType),
        ];

        private static string FilePath(PEInfo peInfo) => peInfo.FilePath;
        private static string DetailedFileType(PEInfo peInfo) => PEHeaderDescriptions.GetDetailedFileType(peInfo.NtHeaders.FileHeader.Characteristics, peInfo.OptionalHeader.Subsystem);

        private static (string Key, Func<PEInfo, string> Value)[] CreateFileTarget() =>
        [
            ("架构", GetArchitectureInfo),
            ("位数", GetBitInfo),
        ];


        private static readonly (string Key, Func<IMAGE_DOS_HEADER, string> Value)[] DosFields = CreateDosFields();

        private static (string Key, Func<IMAGE_DOS_HEADER, string> Value)[] CreateDosFields() =>
        [
            ("签名(e_magic)", DosSignature),
            ("NT头偏移(e_lfanew)", NtOffset),
        ];

        private static string DosSignature(IMAGE_DOS_HEADER dos) => $"0x{dos.e_magic:X4} ('{ToPrintableChar(dos.e_magic & 0xFF)}{ToPrintableChar(dos.e_magic >> 8)}')";
        private static string NtOffset(IMAGE_DOS_HEADER dos) => $"0x{dos.e_lfanew:X8}";

        private static readonly (string Key, Func<IMAGE_NT_HEADERS, string> Value)[] NtFields = CreateNtFields();

        private static (string Key, Func<IMAGE_NT_HEADERS, string> Value)[] CreateNtFields()
            => [.. CreateNtIdentity(), .. CreateNtDetails()];

        private static (string Key, Func<IMAGE_NT_HEADERS, string> Value)[] CreateNtIdentity() =>
        [
            ("签名", NtSignature),
            ("机器类型", MachineType),
            ("节数量", SectionCount),
        ];

        private static string NtSignature(IMAGE_NT_HEADERS nt) => $"0x{nt.Signature:X8}";
        private static string MachineType(IMAGE_NT_HEADERS nt) => PEHeaderDescriptions.GetMachineTypeDescription(nt.FileHeader.Machine);
        private static string SectionCount(IMAGE_NT_HEADERS nt) => $"0x{nt.FileHeader.NumberOfSections:X4}";

        private static (string Key, Func<IMAGE_NT_HEADERS, string> Value)[] CreateNtDetails() =>
        [
            ("时间戳", NtTimestamp),
            ("可选头大小", OptionalHeaderSize),
            ("特征标志", FileCharacteristics),
        ];

        private static string NtTimestamp(IMAGE_NT_HEADERS nt) => nt.IsReproducible
            ? $"{nt.FileHeader.TimeDateStamp:X8} (可复现构建，非时间)" : FormatTimestamp(nt.FileHeader.TimeDateStamp);
        private static string OptionalHeaderSize(IMAGE_NT_HEADERS nt) => $"0x{nt.FileHeader.SizeOfOptionalHeader:X4}";
        private static string FileCharacteristics(IMAGE_NT_HEADERS nt) => $"0x{nt.FileHeader.Characteristics:X4}";

        private static readonly (string Key, Func<PEInfo, string> Value)[] OptionalFields = CreateOptionalFields();

        private static (string Key, Func<PEInfo, string> Value)[] CreateOptionalFields()
            => [.. CreateStandardFields(), .. CreateWindowsFields(), .. CreateMemoryFields()];

        private static (string Key, Func<PEInfo, string> Value)[] CreateStandardFields()
            => [.. CreateToolchain(), .. CreateCodeSizes(), .. CreateCodeAddresses()];

        private static (string Key, Func<PEInfo, string> Value)[] CreateWindowsFields()
            => [.. CreateImageLayout(), .. CreateImageVersions(), .. CreateImageSizes(), .. CreateSubsystemFields()];

        private static (string Key, Func<PEInfo, string> Value)[] CreateMemoryFields()
            => [.. CreateStackFields(), .. CreateHeapAndDirectories()];

        private static (string Key, Func<PEInfo, string> Value)[] CreateToolchain() =>
        [
            ("魔数", OptionalMagic),
            ("链接器版本", LinkerVersion),
            ("编译器版本", CompilerVersion),
        ];

        private static string OptionalMagicLabel(ushort magic) => magic switch
        {
            PEConstants.Pe32Magic => "PE32", PEConstants.Pe32PlusMagic => "PE32+", _ => "Unknown",
        };
        private static string OptionalMagic(PEInfo peInfo) => $"0x{peInfo.OptionalHeader.Magic:X4} ({OptionalMagicLabel(peInfo.OptionalHeader.Magic)})";
        private static string LinkerVersion(PEInfo peInfo) => PEHeaderDescriptions.GetLinkerVersionDescription(peInfo.OptionalHeader.MajorLinkerVersion, peInfo.OptionalHeader.MinorLinkerVersion);
        private static string CompilerVersion(PEInfo peInfo) => PEHeaderDescriptions.GetCompilerVersionDescription(peInfo.OptionalHeader.MajorLinkerVersion, peInfo.OptionalHeader.MinorLinkerVersion, peInfo.CLRInfo != null);

        private static (string Key, Func<PEInfo, string> Value)[] CreateCodeSizes() =>
        [
            ("代码大小", CodeSize),
            ("已初始化数据大小", InitializedDataSize),
            ("未初始化数据大小", UninitializedDataSize),
        ];

        private static string CodeSize(PEInfo peInfo) => $"0x{peInfo.OptionalHeader.SizeOfCode:X8}";
        private static string InitializedDataSize(PEInfo peInfo) => $"0x{peInfo.OptionalHeader.SizeOfInitializedData:X8}";
        private static string UninitializedDataSize(PEInfo peInfo) => $"0x{peInfo.OptionalHeader.SizeOfUninitializedData:X8}";

        private static (string Key, Func<PEInfo, string> Value)[] CreateCodeAddresses() =>
        [
            ("入口点RVA", EntryRva),
            ("代码基址", CodeBase),
            ("数据基址", DataBase),
        ];

        private static string EntryRva(PEInfo peInfo) => $"0x{peInfo.OptionalHeader.AddressOfEntryPoint:X8}";
        private static string CodeBase(PEInfo peInfo) => $"0x{peInfo.OptionalHeader.BaseOfCode:X8}";
        private static string DataBase(PEInfo peInfo) => PEParserUtils.Is64Bit(peInfo.OptionalHeader) ? "N/A (PE32+)" : $"0x{peInfo.OptionalHeader.BaseOfData:X8}";

        private static (string Key, Func<PEInfo, string> Value)[] CreateImageLayout() =>
        [
            ("镜像基址", ImageBase),
            ("节对齐", SectionAlignment),
            ("文件对齐", FileAlignment),
        ];

        private static string ImageBase(PEInfo peInfo) => $"0x{peInfo.OptionalHeader.ImageBase:X8}";
        private static string SectionAlignment(PEInfo peInfo) => $"0x{peInfo.OptionalHeader.SectionAlignment:X8}";
        private static string FileAlignment(PEInfo peInfo) => $"0x{peInfo.OptionalHeader.FileAlignment:X8}";

        private static (string Key, Func<PEInfo, string> Value)[] CreateImageVersions() =>
        [
            ("操作系统版本", OsVersion),
            ("镜像版本", ImageVersion),
            ("子系统版本", SubsystemVersion),
        ];

        private static string OsVersion(PEInfo peInfo) => PEHeaderDescriptions.GetOperatingSystemVersionDescription(peInfo.OptionalHeader.MajorOperatingSystemVersion, peInfo.OptionalHeader.MinorOperatingSystemVersion);
        private static string ImageVersion(PEInfo peInfo) => PEHeaderDescriptions.GetImageVersionDescription(peInfo.OptionalHeader.MajorImageVersion, peInfo.OptionalHeader.MinorImageVersion);
        private static string SubsystemVersion(PEInfo peInfo) => PEHeaderDescriptions.GetSubsystemVersionDescription(peInfo.OptionalHeader.MajorSubsystemVersion, peInfo.OptionalHeader.MinorSubsystemVersion);

        private static (string Key, Func<PEInfo, string> Value)[] CreateImageSizes() =>
        [
            ("镜像大小", ImageSize),
            ("头部大小", HeadersSize),
            ("校验和", Checksum),
        ];

        private static string ImageSize(PEInfo peInfo) => $"0x{peInfo.OptionalHeader.SizeOfImage:X8}";
        private static string HeadersSize(PEInfo peInfo) => $"0x{peInfo.OptionalHeader.SizeOfHeaders:X8}";
        private static string Checksum(PEInfo peInfo) => $"0x{peInfo.OptionalHeader.CheckSum:X8}";

        private static (string Key, Func<PEInfo, string> Value)[] CreateSubsystemFields() =>
        [
            ("子系统", Subsystem),
            ("DLL特征", DllCharacteristics),
        ];

        private static string Subsystem(PEInfo peInfo) => PEHeaderDescriptions.GetSubsystemDescription(peInfo.OptionalHeader.Subsystem);
        private static string DllCharacteristics(PEInfo peInfo) => $"0x{peInfo.OptionalHeader.DllCharacteristics:X4}";

        private static (string Key, Func<PEInfo, string> Value)[] CreateStackFields() =>
        [
            ("栈保留大小", StackReserve),
            ("栈提交大小", StackCommit),
        ];

        private static string StackReserve(PEInfo peInfo) => $"0x{peInfo.OptionalHeader.SizeOfStackReserve:X8}";
        private static string StackCommit(PEInfo peInfo) => $"0x{peInfo.OptionalHeader.SizeOfStackCommit:X8}";

        private static (string Key, Func<PEInfo, string> Value)[] CreateHeapAndDirectories() =>
        [
            ("堆保留大小", HeapReserve),
            ("堆提交大小", HeapCommit),
            ("数据目录数量", DirectoryCount),
        ];

        private static string HeapReserve(PEInfo peInfo) => $"0x{peInfo.OptionalHeader.SizeOfHeapReserve:X8}";
        private static string HeapCommit(PEInfo peInfo) => $"0x{peInfo.OptionalHeader.SizeOfHeapCommit:X8}";
        private static string DirectoryCount(PEInfo peInfo) => $"0x{peInfo.OptionalHeader.NumberOfRvaAndSizes:X8}";

        private static readonly (string Key, Func<CLRInfo, string> Value)[] ClrFields = CreateClrFields();

        private static (string Key, Func<CLRInfo, string> Value)[] CreateClrFields()
            => [.. CreateClrIdentity(), .. CreateClrExecution(), .. CreateClrDirectories()];

        private static (string Key, Func<CLRInfo, string> Value)[] CreateClrIdentity() =>
        [
            ("运行时版本", RuntimeVersion),
            ("架构类型", ClrArchitecture),
        ];

        private static string RuntimeVersion(CLRInfo clr) => $"v{clr.RuntimeVersion}";
        private static string ClrArchitecture(CLRInfo clr) => clr.Architecture;

        private static (string Key, Func<CLRInfo, string> Value)[] CreateClrExecution() =>
        [
            ("标志位", ClrFlags),
            ("入口点", ClrEntryPoint),
        ];

        private static string ClrFlags(CLRInfo clr) => ConvertUtils.EnumerableToString(", ", clr.FlagDescriptions);
        private static string ClrEntryPoint(CLRInfo clr) => $"0x{clr.EntryPointTokenOrRva:X8}";

        private static (string Key, Func<CLRInfo, string> Value)[] CreateClrDirectories() =>
        [
            ("包含元数据", HasMetadata),
            ("包含资源", HasResources),
            ("强名称签名", HasStrongName),
        ];

        private static string HasMetadata(CLRInfo clr) => clr.HasMetaData ? "是" : "否";
        private static string HasResources(CLRInfo clr) => clr.HasResources ? "是" : "否";
        private static string HasStrongName(CLRInfo clr) => clr.HasStrongNameSignature ? "是" : "否";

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
            { "文件版本", FileVersionText(info) },
            { "产品版本", info.ProductVersion }
        });

        private static string FileVersionText(PEAdditionalInfo info)
            => string.IsNullOrWhiteSpace(info.FileVersion) ? "未提供" : info.FileVersion;

        private static (string, Dictionary<string, string>) ProductSection(PEAdditionalInfo info) => ("公司和产品信息", new()
        {
            { "公司名称", info.CompanyName },
            { "产品名称", info.ProductName },
            { "文件描述", info.FileDescription }
        });

        private static (string, Dictionary<string, string>) CopyrightSection(PEAdditionalInfo info) => ("版权和商标信息", new()
        {
            { "版权信息", CopyrightText(info) },
            { "商标信息", info.LegalTrademarks },
            { "原始文件名", info.OriginalFileName },
            { "内部名称", info.InternalName }
        });

        private static string CopyrightText(PEAdditionalInfo info)
            => string.IsNullOrWhiteSpace(info.LegalCopyright) ? info.Copyright : info.LegalCopyright;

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
            => DecodeSectionName(MemoryMarshal.AsBytes(MemoryMarshal.CreateReadOnlySpan(in section.NameBytes, 1)));

        private static string DecodeSectionName(ReadOnlySpan<byte> name)
            => Encoding.Latin1.GetString(name.IndexOf((byte)0) is >= 0 and var end ? name[..end] : name);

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
            => seconds is 0 or uint.MaxValue ? $"{seconds:X8} (未提供时间)" : LocalTimestamp(seconds);

        private static string LocalTimestamp(uint seconds)
            => $"{seconds:X8} ({DateTimeOffset.FromUnixTimeSeconds(seconds).LocalDateTime:yyyy-MM-dd HH:mm:ss})";
    }
}
