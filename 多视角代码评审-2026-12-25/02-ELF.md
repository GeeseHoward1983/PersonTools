# 02 · ELF 解析与展示代码评审

评审日期：2026-12-25。范围：`ELFAnalyzer/` 全部、相关 `Enums`、`UserControls/ELF*`、`ElfDisplayData` 及对应夹具。基于当前工作区全量代码独立评审，不按 Git 历史筛选。关注普通本地 ELF 输入的解析正确性、展示、格式兼容、性能和可维护性。

## 评审发现

### ELF-01 [P3] RISC-V 属性节被标成 ARM 属性节

- 位置：`ELFAnalyzer/Presentation/ELFSectionPresentation.cs:32-35`、`ELFAnalyzer/Core/ELFSectionHeaderReader.cs:8-17`、`Enums/SectionType.cs:40-44`；段类型同样见 `ELFAnalyzer/Presentation/ELFProgramPresentation.cs:11-18`、`Enums/ProgramHeaderType.cs:15-20`。
- 触发与影响：打开带 `.riscv.attributes` 的 RISC-V 目标文件，节头页把本架构的属性标成 `SHT_ARM_ATTRIBUTES`；带旧式属性段的文件还会显示未知段类型。不是属性内容整体无法解析。
- 静态证据：RISC-V ELF psABI 的 Section Types 与 Program Header Table 都使用 `0x70000003`。节头格式化只传 `sh_type`，该值在通用枚举只有 ARM 名；段类型表没有对应项。`scripts/fixtures/ELFCoreRegression.cs.txt:225,232-246` 检查属性内容而非节头名称。
- 修复与验证：将 `e_machine` 传到处理器专用类型的解析处，按机器和编号联合查表，未识别时保留数值；勿仅增加同值枚举别名。给 ARM、RISC-V 同编号样本分别断言节头类型和属性正文，并覆盖 RISC-V 属性段。

### ELF-02 [P2] 压缩相对重定位 RELR 整表漏显

- 位置：`ELFAnalyzer/Core/ELFRelocationReader.cs:14-20,46-49,82-90`、`Enums/SectionType.cs:19-23`、`Enums/DynamicTag.cs:38-41`、`UserControls/ElfDisplayData.cs:42-50`、`UserControls/ELFAnalyzerControl.xaml.cs:136-143`。
- 触发与影响：打开链接时启用 `-z pack-relative-relocs` 且含 `.relr.dyn` 的 PIE 或共享库。普通 RELA/PLT 仍可见，但打包的相对重定位地址全部缺席，界面没有提示遗漏；若普通重定位列表为空，对应页也不显示。
- 静态证据：ELF gABI 的 `SHT_RELR` 为 19，不等于白名单中的 `SHT_RELA`（4）或 `SHT_REL`（9）。`ReadAll` 在读表前就排除它，动态标签 35–37 也没有名称。此问题与已修的“按节名筛选 REL/RELA”不同，改节名或取消名称筛选均无效。
- 修复与验证：为 RELR 单独按字长、端序解码地址和位图，不套用带 `r_info` 的记录布局；补齐 `DT_RELRSZ/DT_RELR/DT_RELRENT`，未实现解码前至少提示存在未展开表。增加 ELF64 字 `[0x1000, 0xb]` 的夹具，期望地址 `0x1000、0x1008、0x1018`；再测与 RELA 共存及 ELF32 大端，与 `readelf -rW` 对照。

### ELF-03 [P2] ARM 目标文件的异常索引按已链接地址解读

- 位置：`ELFAnalyzer/Core/ELFExidxInfo.cs:23-31,64-71,81-84,106-109,185-201`、`ELFAnalyzer/Core/ELFVirtualAddressReader.cs:12-14,26-29,37-42`、`Enums/ARMRelocationType.cs:52`。
- 触发与影响：带展开表的 ARM `ET_REL` 对象，例如按函数分节编译、`.ARM.exidx.*` 通过 `R_ARM_PREL31` 指向不同 `.text.*`。函数标签会串节；若第二字也待重定位，还可能把代码当作 `.ARM.extab` 展开信息。
- 静态证据：路径只判断机器，不看文件类型或重定位记录。两个起址均为 0 的索引节，首字都为 0、分别重定位到两个节内偏移为 0 的函数时，程序都算出地址 0；符号排序与查询不区分目标节，必然返回同一结果。外部展开表也只按地址查第一个匹配的 `PROGBITS`。`scripts/fixtures/ELFCoreRegression.cs.txt:51-56,264-278` 用的是 `ET_DYN` 和已形成的相对值。
- 修复与验证：对 `ET_REL` 保留索引节编号，按重定位目标节和字偏移找符号、加数及实际目标节，按节内位置定位函数和展开表。暂不支持时明确标记待重定位，勿猜测绝对地址。用上述两函数样本、跨节 extab 和现有已链接双端序样本分别验证。

### ELF-04 [P2] 扩展编号文件的头信息把实际节数显示为零

- 位置：`ELFAnalyzer/Presentation/ELFHeaderPresentation.cs:17,64-73`、`ELFAnalyzer/Core/ELFSectionHeaderReader.cs:42-44`、`ELFAnalyzer/Core/ELFProgramHeaderInfo.cs:31-33`、`ELFAnalyzer/Core/ELFParser.cs:36-37`。
- 触发与影响：分函数、分数据节的大型目标文件触发扩展节数或节名表索引时，头页显示“节头数量 0”或“字符串表索引节头 65535”，而节头列表实际有数万行。扩展程序头数量同理。这是文件头展示问题，不是符号的 `SHN_XINDEX` 解析问题。
- 证据：独立临时目录生成 65,282 节的 ELF64 小端 `.o`，本机 `readelf -h` 实测数量 `0 (65282)`、节名表索引 `65535 (65281)`。静态跟踪：读取侧已从节零取 `sh_size/sh_link/sh_info`，格式化却只收到原始 header，直接插值三个哨兵。`scripts/fixtures/ELFCoreRegression.cs.txt:90,104-108` 只校验了解析侧。
- 修复与验证：共享解析后的声明值，在扩展编码时并列原值和有效值，区分真正无节表与扩展计数，不用实际读到的行数冒充声明数。复用现有扩展夹具断言头文本，再验证正常编号及无节表文件。

### ELF-05 [P3] 节头、程序头大小和重定位附加数按文本排序

- 位置：`UserControls/ELFSectionHeaderControl.xaml:17-22`、`UserControls/ELFProgramHeaderControl.xaml:16-19`、`UserControls/ELFRelocationControl.xaml:17`、`UserControls/ELFPltRelocationControl.xaml:17`；`ELFAnalyzer/Models/ELFSectionHeaderInfo.cs:3-5`、`ELFAnalyzer/Models/ProgramHeaderInfo.cs:3-4`、`ELFAnalyzer/Models/ELFRelocationInfo.cs:3-4`。
- 触发与影响：点击“大小”“文件大小”或“附加数”等列排序，不同位数或含负数的行次序不符合数值大小，按大小定位主要节、段时容易选错。
- 静态证据：`ELFAnalyzer/Presentation/ELFValueFormatting.cs:8-10`、`ELFAnalyzer/Presentation/ELFRelocationPresentation.cs:46` 转为未补齐的十进制文本，列只有字符串绑定，无数值排序键。默认升序比较 `10、100、2` 而非 `2、10、100`。未把已经提供数值键的符号大小和 GOT 序号计入。
- 修复与验证：保留原始 `ulong`、可空 `long` 等并设置 `SortMemberPath`，同时覆盖非定宽的对齐值。用实际 WPF 列验证 2、10、100 双向排序，以及 REL 空附加数与 RELA 的负数、零、正数混排。

### ELF-06 [P3] GNU 版本定义未显示父版本关系

- 位置：`ELFAnalyzer/Core/VersionSymbolParser.ParseDefinitions.cs:10-11,50-57`、`ELFAnalyzer/Core/VersionSymbolFormatter.cs:61-65`。
- 触发与影响：打开用 GNU ld 版本脚本定义 `V2` 继承 `V1` 的共享库，版本定义页可见 `Cnt: 2` 和 `V2`，却无法判断它继承哪个版本。此处不是已修的版本定义页面缺失，也不影响第一项的符号版本后缀。
- 静态证据：`vd_cnt` 仅判断大于零，`DefinitionName` 仅从 `vd_aux` 读一次名称；没有沿 `vda_next` 读取后续父项，模型只存一个 `Name`，展示无法补回父项。另一个版本依赖页读的是外部需求，并不包含这层关系。
- 修复与验证：以当前定义边界、`vd_cnt` 和 `vda_next` 遍历辅助项，首项用于符号查名，其余单列父名称。用单节点、两级继承的样本对照 `readelf -V`，确认父名称、数量和符号后缀。

### ELF-07 [P2] 重定位重复解码同一符号名并反复消耗展示预算

- 位置：`ELFAnalyzer/Presentation/ELFRelocationPresentation.cs:20-22,34-41,48-56`、`ELFAnalyzer/Core/ELFSymbolNameResolver.cs:8-12,46-47`、`ELFAnalyzer/Core/ELFParserUtils.cs:16-17,22-30,73`、`Utils/AnalysisBudget.cs:8-9,28-30`。
- 触发与影响：带大量调用点或指针初始化的 C++ 大型 `.o`，重定位集中引用少量长模板符号。每行重复查零、解码、保留相同文本；文件虽小于文件上限，后台预算耗尽时整份快照无法展示。
- 静态证据：缓存只复用字符串表字节；每条重定位仍走 `ResolveSymbol → GetSymbolName → ReadCString`，按名称字节数的两倍计费。以 20 万条引用、平均 512 字节重复名称估算，仅名称即 204,800,000 字节，超过 192 MiB（201,326,592 字节），未计行成本。这是静态阈值推算，不是实测耗时，亦不同于已缓存的动态依赖字符串。
- 修复与验证：在单次快照内按符号表节索引及符号索引复用解析结果，避免跨表或版本混用，不提高预算。用重复引用和不同表同索引两组验证字符串复用、计费及名称正确性。

## 边界与测试

- 共 7 项：P1 0、P2 4、P3 3。按当前文件及调用链评审，覆盖解析、模型、展示助手、快照及控件绑定；没有逐架构实机验证所有枚举常量。不涉及漏洞挖掘、攻防或密码分析。
- 夹具静态核对：`scripts/fixtures/ELFCoreRegression.cs.txt`、`scripts/fixtures/ELFUIHelperRegression.cs.txt`、`scripts/fixtures/UiWorkflowRegression.cs.txt:460-480`。现有双位宽、双端序、动态表回退、TLS、重定位节枚举和扩展符号索引等用例不等同于上述新增场景。
- 仅 ELF-04 在独立临时目录用 `readelf -h` 核对参考输出；未运行应用、WPF 自动化、性能基准或整套检查。各条其余验证为建议，不代表已执行。未改源码或测试，未操作 Git 状态。
