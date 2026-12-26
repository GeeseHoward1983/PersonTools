# 数据专项评审（2026-12-25）

范围：不按提交历史筛选，独立核对 Enums/、ConstString/ 各目录中的常量、映射、表列、名称和本地化数据与调用端的匹配性。仅核对常规输入的显示正确性，排除翻译偏好、单纯缺覆盖和已记录问题（含 ELF-01）。

### DATA-01 [P3] PowerPC64 动态表的 OPD 地址和大小被标成 MIPS 标签

- 位置：`Enums/DynamicTag.cs:78-80`、`ELFAnalyzer/Core/ELFDynamicInfo.cs:10`、`ELFAnalyzer/Presentation/ELFDynamicPresentation.cs:30-31`。
- 普通输入与影响：打开带函数描述符表的 PowerPC64 ELFv1 共享库，查看动态表。`0x70000001`、`0x70000002` 的原始数值保留，但类型分别显示为 `DT_MIPS_RLD_VERSION`、`DT_MIPS_TIME_STAMP`，把表地址、字节数说成版本、时间戳。
- 静态证据：本机 Go `src/debug/elf/elf.go:942,993-994` 与 Cygwin `usr/include/elf.h:1556,2255-2256` 区分同值的 `DT_PPC64_OPD`、`DT_PPC64_OPDSZ` 和 MIPS 标签。展示层只传 `d_tag`；`ELFAnalyzer/Core/ELFParserUtils.cs:80-88` 以枚举类型和数值查名，没有机器字段。
- 修复与验证：处理器专用区按 `e_machine` 分表，未识别时保留原值，不在一个枚举中叠加同值别名。分别用 PPC64 与 MIPS 的上述两个值断言类型和原始数值，再确认通用 `DT_NEEDED` 不变。
### DATA-02 [P3] MIPS 运行时过程段被标为 ARM 异常索引段

- 位置：`Enums/ProgramHeaderType.cs:16`、`ELFAnalyzer/Core/ELFProgramHeaderInfo.cs:8`、`ELFAnalyzer/Presentation/ELFProgramPresentation.cs:17`。
- 普通输入与影响：打开含 `PT_MIPS_RTPROC` 的 MIPS ELF，程序头页把运行时过程段列为 `PT_EXIDX`，误导用户按 ARM 异常索引识别段用途。这里是已命中错误名称的 `p_type=0x70000001`，不是 ELF-01 的 RISC-V 属性节或未知属性段。
- 静态证据：本机 Go `src/debug/elf/elf.go:790,796` 与 Cygwin `usr/include/elf.h:1546,2318` 均将该值按 MIPS、ARM 分别定义。当前只传 `p_type`，唯一命中的是枚举中注释明确限定 AArch32 的 `PT_EXIDX`。
- 修复与验证：段类型查名传入机器码，分别返回 `PT_MIPS_RTPROC` 和 ARM 异常索引名。用两个机器码的同值程序头核对类型列，另以 `PT_LOAD` 验证通用分支。
### DATA-03 [P3] MIPS 合并标志在节头中显示为 ARM 纯代码标志

- 位置：`Enums/SectionAttributes.cs:18`、`ELFAnalyzer/Core/ELFSectionLabels.cs:18`、`ELFAnalyzer/Core/ELFSectionHeaderReader.cs:21-30`、`ELFAnalyzer/Presentation/ELFSectionPresentation.cs:51`。
- 普通输入与影响：MIPS 目标文件中带 `SHF_MIPS_MERGE` 的已分配数据节（`sh_flags=0x20000002`），标志列会多出表示 ARM 纯指令的 `y`，把数据节误示为纯代码。此处取决于标志位而非节类型。
- 静态证据：本机 Cygwin `usr/include/elf.h:1381` 定义 `SHF_MIPS_MERGE=0x20000000`。调用端只传 `sh_flags`；公共字符表按位匹配 `0x2 → A`、`0x20000000 → y`，结果为 `Ay`，不检查机器码。
- 修复与验证：将处理器专用位从通用字符表分离，仅 ARM 显示该 `y`，MIPS 显示对应含义或保留数值。对两架构相同标志组合断言 `A` 均保留而 `y` 只见于 ARM。
## 覆盖与边界

- 扫描 `Enums/` 全部 59 个 C# 文件，提取显式数字常量，与本机 Cygwin、Go、Android NDK 和 pyelftools 中可匹配的同名项交叉比对，追到相应展示列。仅报告有明确错误输出的映射；未把历史别名、工具间定义差异、缺项或无显示调用的常量计为发现。非字面量、未匹配项不代表已获外部核证。
- 核对 `ConstString/` 10 个 C# 文件及 `Data/` 9 表共 8,892 行数据。全表检查 UTF-8、表头、列数、空值、数值键或 SQLSTATE、重复键、三语列数字及中文字符异常；结合 `ConstString/LocalizedCodeCatalog.cs:24-29,94`、`UserControls/ErrorCodeQueryControl.xaml.cs:35-93`、`UserControls/ErrorCodeQueryItem.xaml.cs:65-80` 核对列选择、目录绑定、别名与回显。另对照本机 UCRT、Go Linux/Darwin amd64 errno、Windows SDK 可直接识别的符号名及 MySQL 8.0 头文件。未确认新的目录显示错误；不等于逐句审定全部翻译或跨版本核实全部数据库消息。
- 以上为只读静态链路与内存脚本核对，非界面实测；未运行整套回归，未更改源码、测试或 Git 索引。共 3 项 P3，无 P1/P2。
