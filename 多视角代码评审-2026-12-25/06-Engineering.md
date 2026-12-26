# 工程与测试有效性评审（2026-12-25）

## 范围

以 E:\repos\PersonTools 当前工作树全量文件为准，不按 Git 历史筛选。检查 scripts 全量、项目与解决方案配置、SDK 固定、CI、可维护性指标、跨模块回归有效性，以及 README 和设计文档的现行说明与实现是否一致。仅评审常规工程正确性。不运行整套回归或指标。

## 发现

### ENG-01 [P2] PE 补测把合法的无导出 DLL 判为失败

- 位置：`README.md:88`；`scripts/Test-PEExportAndVersion.ps1:53-56,107-119,127,153-157,357,383-390`。
- 复现：用 `-SamplePath bin/Release/net10.0-windows7.0/PersonalTools.dll` 补测，或传入其他无原生导出表的正常 DLL。期望比较空导出列表。
- 原因与影响：对照函数不判目录缺席，直接把 RVA 0 映射到节；普通节不覆盖 0，抛出 `Unmapped RVA 0`。解析和界面两个断言共享该错误对照，应用即使正确区分 CLR 类型和原生导出也会被报错。只影响自选此类样本，默认样本有导出。
- 证据：只读检查现有 Release DLL 的 PE 可选头，实测 Magic 为 `0x10B`、导出目录 RVA 和大小均为 0；异常路径为静态推导，未跑套件。
- 修复与验证：对明确缺席的导出目录返回空列表，仍区分损坏目录。用该 DLL 断言零条原生导出并继续版本和界面比较，再用现有带转发导出的样本确认仍逐项比较。

### ENG-02 [P3] Markdown 编码回归无法区分 GB18030 与 GBK

- 位置：`README.md:23`；`MarkdownToWord/MarkdownTextFile.cs:38-45`；`scripts/MarkdownToWord.Checks/Regression.cs.txt:43-54`。
- 复现与影响：若旧中文读取分支从 54936 误改为 936，默认回归依旧通过，但带四字节字符的无 BOM GB18030 文档将不能正确打开。这里指回归漏检，并非现行实现已选错编码。
- 原因与证据：夹具用 936 写入“标题”，只比较原样保存后的字节，不校验解码文本。独立用本机 .NET 严格编码实测，两者对“标题”都给出 `B1 EA CC E2`，而 U+1F600 在 54936 为 `94 39 FC 36`，936 无法编码。
- 修复与验证：保留兼容样本，增加固定四字节序列，断言解码文本、编辑追加字符及保存字节；临时用 936 替代 54936 时新断言应失败。

### ENG-03 [P2] Windows PowerShell 误读中文 NuGet 缓存路径，统一回归中断

- 位置：`README.md:7-17`；`scripts/Test-ProjectMetrics.ps1:24-30`；同样读取见 `scripts/Test-AnalyzerMetrics.ps1:23`、`scripts/Test-Utils.ps1:22`、`scripts/Test-ConstString.ps1:24`、`scripts/Test-ELFHeaderHelper.ps1:43`、`scripts/Test-PEHeaderDescriptions.ps1:23`、`scripts/Test-WordFieldUpdater.ps1:32`。
- 复现：在非 UTF-8 系统代码页的 Windows PowerShell 5.1 中，让 NuGet 包只还原至含中文的用户目录或 `NUGET_PACKAGES`，按 README 的 `powershell` 命令运行。
- 原因与影响：`project.assets.json` 为无 BOM UTF-8，脚本未指定编码，读出的 `packageFolders` 被错误解码。即使构建成功，首个指标步骤也找不到已还原的分析器并中止后续测试。CI 用 `pwsh`（`.github/workflows/windows.yml:14-16`），不能代表此环境。
- 实测证据：在临时目录离线还原无包依赖的最小项目，Windows PowerShell 5.1、系统代码页 936；同一资产文件以脚本读法得到末段 `缂撳瓨`，显式 UTF-8 得到 `缓存`。未运行仓库指标，后续查找失败由路径拼接和 `Test-Path` 静态确认。
- 修复与验证：统一封装资产文件读取，显式 `Get-Content -Raw -Encoding UTF8` 或 `File.ReadAllText`。在 5.1 和 7 下用同一中文缓存路径验证解析值与实际目录一致，且能定位分析器文件。

### ENG-04 [P3] DOCX 颜色断言会用后文匹配掩盖粗体文字丢色

- 位置：`scripts/MarkdownToWord.Checks/Regression.cs.txt:151-171`；`README.md:29-33`。
- 复现：在夹具所示的嵌套样式中，若仅开头粗体 `blue` 丢失前景或底色，而后面的 `blue-again` 保持正确，两个蓝色检查都会通过。
- 原因与证据：静态检查发现 `CheckRun` 在整个正文用 `Any` 和 `InnerText.Contains(text)` 查找，两个预期颜色完全相同，`blue-again` 同时满足两次查找。因而无法证明嵌套粗体继承了外层颜色。
- 修复与验证：改用互不包含的标记，按顺序定位独立文本区间并验证首段粗体与颜色。仅移除首处颜色应失败，恢复后应通过。

## 边界与验证

- 按目录枚举 scripts 的脚本、指标源码、回归夹具、快照及检查项目，追踪默认与可选入口；核对主项目、解决方案、SDK、工作流和项目配置。生成的 bin/obj 不作为手写代码计评。设计文档以第 3–44 行为现行说明，第 46 行以下历史方案不作现行缺陷。
- 静态校验：Windows PowerShell 解析全部脚本无语法错误，主项目显式 Page 路径及设计文档当前章节的本地链接目标均存在。检查了 ELF UI 包装脚本到核心回归的调用链，未因独立脚本名未列在 Test-All 中判定漏跑。
- 小型验证仅限读取已有 PE 头、编码对照和临时空项目资产文件读取。未运行整套回归、指标、托管 CI、Word 或 WebView2 实机测试；所列变异场景为静态推导和后续验证建议，未改写业务及测试文件。未按 Git 历史筛选，未操作 Git 状态。
