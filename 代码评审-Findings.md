# PersonalTools 全量代码评审 Findings

评审日期：2026-12-12（Asia/Shanghai）｜范围：`E:\repos\PersonTools` 评审时的工作区｜状态：已逐项处理，见下表。[后续开发建议](后续开发建议.md)

## 修复跟踪（当前工作区）

**38 项均已核对：32 项应用、测试或文档修复，2 项本机钩子已处理，4 项历史副本以隔离和现行回归覆盖。** 下表记录当前实现；原评审的证据、行号、环境及当时的验证结果在后文保留，不能当成当前行为。使用方式见 [README](README.md)，实现入口见[设计文档](设计文档.md)。

| 编号 | 处理结果 | 验证或边界 |
| --- | --- | --- |
| MD-01 | 以保存基线判断修改；打开、拖入和主窗口关闭共用保存/放弃/取消决策。编辑使在途加载失效。 | [UI 夹具](scripts/fixtures/UiWorkflowRegression.cs.txt)：延迟读取、撤销、三种选择、取消另存和锁定文件保存失败。未逐个点击系统弹窗。 |
| MD-02 | 严格 UTF-8/BOM，旧中文编码可选 GB18030；保存保留编码与 BOM，另存可显式转无 BOM 的 UTF-8。 | [文档夹具](scripts/MarkdownToWord.Checks/Regression.cs.txt)：UTF-8、UTF-16 双端序、GBK 样例、非法字节不覆盖。 |
| MD-03 | 默认且仅支持离线图片；外部图片改占位，CSP 和 WebView2 资源拦截同时生效。 | HTML 及资源解析断言；未向外部地址发起验证请求。 |
| MD-04 | [统一路径检查](MarkdownToWord/Docx/LocalImagePath.cs)拒绝无基目录、绝对/网络路径、越界及重解析点。预览仅返回允许的图片字节。 | 受控相对路径、伪图片、编码后的越界路径及网络路径；未在实机创建目录联接。 |
| MD-05 | [内存页](MarkdownToWord/MarkdownPreviewPage.cs)每次使用独立虚拟源；不再创建临时 HTML。 | 预览、独立 PDF、锁定目标；不承诺 WebView2 自身不创建配置或缓存。 |
| MD-06 | 300 ms 防抖后后台渲染，编辑、切页使旧任务失效；预览/PDF 文本上限 200 万字符。 | UI 代次与并发测试、实机预览；没有持续输入帧率基准。 |
| MD-07 | 表格、块和行内嵌套超限时报告位置和数量，直接中止，不发布残缺文档。 | 上限前、等于上限和超限；超宽表格导出未覆盖已有 DOCX。 |
| MD-08 | 在发布前取成品指纹；启动 Word 读取和提交域更新时均核对版本。 | [Word 替身](scripts/WordFieldUpdater.Regression.cs.txt)在导出与刷新间替换源文件。 |
| MD-09 | 域刷新默认关闭，最多一个实际运行任务；超时不提前释放槽位，单独提示后台未退出。 | 阻塞、超时、重复请求和迟到完成，未调用桌面版 Word。 |
| MD-10 | 高亮器遇到超长行清除跨行状态。 | 跨超长行的多行注释。 |
| PE-01 | 原生导出与 CLR 公开类型分开，后者显示全名和元数据令牌。 | [PE 解析夹具](scripts/fixtures/PEParsersRegression.cs.txt)与程序集反射对照。 |
| PE-02 | 静态读取候选架构及路径，区分匹配、不匹配、未知/待定和未找到。 | 同目录不同架构与无效候选；不模拟系统加载器。 |
| PE-03 | 各目录报告无、完整、不完整或无效，附条数和原因；可恢复错误不阻塞其他目录。 | [目录状态](scripts/Test-PEExportAndVersion.ps1)、截断导入及后续目录读取。 |
| PE-04 | 分组和独立图标共用预算，仅跳过已消费的资源叶。 | [资源夹具](scripts/fixtures/PEResourcesRegression.cs.txt)覆盖独立项、分组、混合语言及无效分组。 |
| ELF-01 | 按 REL/RELA 节类型及索引枚举，展示来源、目标和符号表，名称不再作为唯一身份。 | [ELF 夹具](scripts/fixtures/ELFUIHelperRegression.cs.txt)：普通节名、同名节、动态与 PLT。 |
| ELF-02 | 原始索引与 SHNDX 解析值分开，按链接表定位；缺失或无效时标识异常。 | 扩展索引、节符号名和缺表。 |
| ELF-03 | 区分初始化 TLS 和无文件内容 TLS，校验内存及必要的文件包含关系。 | PT_LOAD/PT_TLS、部分重叠。 |
| ELF-04 | 补全 x86-64 GOTPCRELX、REX_GOTPCRELX，编号来源见[枚举](Enums/X86_64RelocationType.cs)。 | 扩展类型与原有未知编号显示回归。 |
| ELF-05 | GNU 版本定义单独显示，无数据时明确提示。 | GNU 版本样例及界面绑定检查。 |
| ELF-06 | 展示阶段一次映射动态字符串表，按偏移复用解码结果，到第一个 DT_NULL 为止。 | 1,024 / 8,192 个重复依赖，断言字符串复用和终止位置，耗时只记录不设机器相关门槛。 |
| AN-01 | 重载立即隐藏旧结果，显示代次及成功时间或失败原因。 | 同路径有效→无效→恢复，迟到任务不得发布。 |
| AN-02 | 每宿主最多 8 页；最多 4 项并行、含等待共 32 项；协作取消、128 MiB 文件上限与每任务 192 MiB 估算预算。 | 队列饱和、取消、超限和额度隔离。额度是估算值，不是进程峰值内存承诺。 |
| AN-03 | PE 导入导出序号、ELF 符号大小及 GOT 序号以数值键排序。 | 对实际 WPF 表格执行 2、10、100 排序。 |
| UTIL-01 | 默认 [AES-GCM v1](Utils/Crypto/AuthenticatedAes.cs)，随机 nonce、认证版本与标签；CBC/ECB/CFB128 标明无认证。 | [工具夹具](scripts/Utils.Regression.cs.txt)：独立 OpenSSL 格式样例、平台解密、数据改动拒绝、兼容向量。 |
| UTIL-02 | AES/RSA 解密先得字节，严格判断能否显示为 UTF-8，必要时选择 Hex。 | 中文、非法 UTF-8 与控制字节；不再用替代字符表示解密成功。 |
| UTIL-03 | 输入、算法、密钥等变更使关联请求过期。 | 可控延迟下修改 AES/RSA 输入及切换 CRC 算法。 |
| UTIL-04 | 拖放文本预览与 PEM 限 128 KiB；Base64 文件分块转换，支持进度、取消和原子发布。 | 分块、补位、非法尾部、空文件；8 MiB 往返调用线程托管分配小于 1 MiB，非进程内存测量。 |
| UTIL-05 | 哈希行的文件、文本结果分开，文件结果标注来源。 | 两种录入顺序、清空结果。 |
| UTIL-06 | 哈希、CRC 和 Base64 接受零长度数据；非法 Hex 仍报错。 | 空文本、空文件、奇数长度 Hex。 |
| ENG-01 | 默认合成 PE 样本，另可指定 `-SamplePath`；增加 SDK 选择、[统一入口](scripts/Test-All.ps1)与 [Windows CI](.github/workflows/windows.yml)。 | 本地跑默认检查并加 WebView2；未声称远端 CI 已执行。 |
| ENG-02 | [测试目录管理](scripts/TestRunner.ps1)成功分离报告、校验归属后清理，失败或指定保留时留存；实机夹具等待浏览器退出。 | 最终通过的整轮 12 个 runner 均已清理；未清扫其他会话或失败轮次的目录。 |
| ENG-03 | 当前架构与历史说明分开，更新 PE、Markdown、SDK、工具及实机入口。 | README 与当前设计章节相对链接存在性核对。 |
| ENG-04 | **仅本机**：PowerShell / Bash 遥测钩子默认跳过，不调用路径文件指定的发送器，不转发输入。 | 使用虚构输入检查两脚本退出码和输出；未调用真实发送器。 |
| ENG-05 | **仅本机**：守卫逐项检查批量事件，拒绝空、异常和歧义输入。 | `node .github/modernize/.runtime/agent-hooks/guard.test.mjs` 离线通过。这两个本机修复所在目录被 Git 忽略，不随应用分发。 |
| SNAP-01 | **历史隔离**：现行读取不得超过 DT_STRSZ。 | 动态字符串边界回归。 |
| SNAP-02 | **历史隔离**：现行读取使用声明步长，拒绝过小记录。 | 加宽 RELA 和符号记录、过小记录回归。 |
| SNAP-03 | **历史隔离**：现行段映射使用包含关系而非相交。 | 内存、文件及 TLS 测试，同 ELF-03。 |
| SNAP-04 | **历史隔离**：使用 [Test-ELFUIHelper.ps1](scripts/Test-ELFUIHelper.ps1)，检查现行夹具存在且旧快照不在编译清单。 | 此工作区已无评审时的两个 `obj/` 快照目录和旧脚本；未重建、修改或执行归档代码。 |

### 修复后验证

- Windows、.NET SDK `10.0.103`：`scripts/Test-All.ps1 -Configuration Release -WithWebView` 全部 12 组通过；Release 构建 0 警告、0 错误。`scripts/Test-ProjectMetrics.ps1 -Configuration Debug` 也通过，未降低指标门槛。
- 默认 PE 合成样本与另行指定系统目录 `kernel32.dll` 分别为 37/37。相较原评审的 39 项，默认组去掉 3 个隐式系统 DLL 检查，新增 1 个目录状态检查。ELF 头 2,048 项、四种文化各 273 个 UI 快照通过。
- WebView2 实机预览/PDF 通过；Word 域自动化使用替身，104 条断言通过。没有运行 `-WithWord`、外部联网测试或大规模并发压测。

## 原评审：结论与范围

共记录 **38 项**：**P1 3 项、P2 19 项、P3 16 项**（含 4 项未参与构建的历史副本问题），未发现有足够证据定为 P0 的问题。最先处理 Markdown 的未保存编辑、编码保真与默认联网行为。二进制分析器的主要风险不是打开失败，而是把**错误或不完整的结果显示成可信结果**。通过构建、回归与可维护性门槛并不能排除这些问题。

- **怎么选文件：** 从文件系统枚举（包含隐藏、未跟踪及被 Git 忽略的手写代码），不按提交、分支或差异筛选。评审时非生成树共 381 个文件，含 282 个 C#、30 个 XAML、14 个项目 PowerShell 脚本、17 个 `.cs.txt` 回归/指标夹具，以及工程配置、11 份嵌入 TSV、其他脚本和资料。另核对了被忽略的 `.github/modernize/.runtime/agent-hooks/` 与 `.codeartsdoer` 配置，并在 `obj/` 内单独发现和评审了两个手写 ELF 源码快照（19 个 C# 文件）及 1 个旧脚本。这些副本不计入当前应用的 282 个 C# 文件。
- **怎么评审：** 沿主窗口、控件、解析器、转换/渲染、I/O 和导出调用链做静态检查；检查 ABI/错误码表的结构和代表性值；运行仓库回归与定向检查。见本文末尾的覆盖与验证记录。
- **不纳入手写源码计数：** `.git/`、IDE 索引/运行缓存、`bin/` 与 `obj/` 中的生成产物（手写快照除外）、二进制依赖及样例文档产物。构建仍验证实际参与编译的生成代码。未切换或比较历史提交；未运行待分析的样本二进制，未把仓库内的示例文档作为实机预览输入。外部 Word、WebView2 和第三方包实现不在源码审计范围内。
- **优先级：** **P1** = 可丢失用户数据或默认跨隐私边界，应优先修复；**P2** = 错误结果、明显卡顿或关键流程可靠性；**P3** = 范围较窄的显示、兼容、测试或维护问题。**样例验证**指用当前代码和受控输入证实；**静态确认**指调用链可确认，未声称做过实机复现。带条件的发现写明适用前提。

## Markdown 编辑、预览与导出（MD-01～MD-10）

### MD-01 [P1] 打开另一篇文档或退出时，未保存编辑会被丢弃

- **位置：** [MarkdownToWordControl.xaml.cs:64–105](UserControls/MarkdownToWordControl.xaml.cs#L64-L105)、[MarkdownToWordControl.Preview.cs:131–135、160–163](UserControls/MarkdownToWordControl.Preview.cs#L131)、[MainWindow.xaml.cs:10–19](MainWindow/MainWindow.xaml.cs#L10-L19)、[FileTabHostControl.xaml.cs:39](UserControls/FileTabHostControl.xaml.cs#L39)。
- **证据与影响（静态确认）：** 打开、拖入文件后，`ApplyMarkdown` 直接更新当前路径及 `Editor.Text`；编辑事件只触发预览计时器。没有脏状态，也没有拦截主窗口关闭或分析页的退出按钮。正在加载新文件时仍可编辑，读取完成也会覆盖这段新编辑。用户没有保存、放弃或取消的机会。
- **修复与回归：** 引入文档会话（路径、保存基线、编辑代次、脏状态）。替换文档、退出前显示保存/放弃/取消；慢速加载完成时校验代次。测试打开、拖放、关闭窗口、应用退出以及保存失败后取消切换。

### MD-02 [P1] 打开非 UTF-8 文本时静默替换字符，保存会覆盖原文件

- **位置：** [MarkdownToWordControl.xaml.cs:77–87、108–132](UserControls/MarkdownToWordControl.xaml.cs#L77-L132)。
- **证据与影响（样例验证）：** BOM 可识别，但无 BOM 的 GBK 文档由默认 `StreamReader` 按 UTF-8 解码；定向检查用普通中文短标题确认读取结果出现 `U+FFFD`。已有路径时「保存 md」直接按 UTF-8 覆盖，原来的字节无法从替代字符恢复。原文件使用原子发布也无法防止这种内容损失。验证只检查了读取结果，没有覆盖用户文件。
- **修复与回归：** 默认严格 UTF-8/BOM 解码，失败时显示原编码选择或只读提示；记录检测到的编码与 BOM，显式转换时提供另存。覆盖 UTF-8（含/不含 BOM）、UTF-16、GBK 和无效字节，检查失败时源文件字节保持不变。

### MD-03 [P1] 预览和 PDF 默认放行远程图片请求

- **位置：** [MarkdownService.cs:49–62](MarkdownToWord/MarkdownService.cs#L49-L62)、[MarkdownToWordControl.Preview.cs:96–119、192](UserControls/MarkdownToWordControl.Preview.cs#L96)、[MarkdownPdfPage.cs:42–66](MarkdownToWord/MarkdownPdfPage.cs#L42-L66)。
- **证据与影响（样例验证 + 静态判断）：** 普通 Markdown 图片生成 `img src`，CSP 的 `img-src` 明确放行 `http:` 与 `https:`。两个 WebView 流程只检查页面导航地址，没有对子资源落实默认拒绝；禁止脚本不等于禁止图片请求。在环境允许访问图片地址时，打开/打印即可让远端看到请求和访问时间，且离线导出结果可能不同。定向检查仅核对内存 HTML，未发出远程请求，也不据此推断正文会被上传。
- **修复与回归：** 默认不请求远程图片；两条链路共用图片策略，浏览器侧再拦截未批准的请求，按文档由用户主动启用。用隔离的测试替身确认默认零外部请求，PDF 采用同一策略并清楚标出被阻止的图片。

### MD-04 [P2] 本地图片的访问边界在预览/PDF 与 DOCX 中不一致

- **位置：** [MarkdownService.cs:56–62、92–100](MarkdownToWord/MarkdownService.cs#L56)、[MarkdownPreviewFile.cs:17–27](MarkdownToWord/MarkdownPreviewFile.cs#L17-L27)、[LocalImagePath.cs:5–25](MarkdownToWord/Docx/LocalImagePath.cs#L5-L25)。
- **证据与影响（静态确认）：** DOCX 检查图片是否为基目录内的相对文件，并检查解析链接后的路径。预览/PDF 使用 `file:` 临时页与 `<base href>`，但 `<base>` 只确定解析起点，不限制目标；该链路未实行相同的目录、网络位置或重解析点规则。能否实际读取取决于 WebView2 和文件权限。对同一份外部文档，三种输出的本地资源范围互不一致。
- **修复与回归：** 抽出统一资源解析器，只交付已授权、已验证的图片内容，禁止直接打开任意文件 URL。覆盖正常相对路径、基目录为空、越界目录、网络路径和链接指向目录外的情形。

### MD-05 [P2] 预览与 PDF 快照把完整文档明文写入临时目录，异常退出后可能留存

- **位置：** [MarkdownPreviewFile.cs:12–41](MarkdownToWord/MarkdownPreviewFile.cs#L12-L41)、[MarkdownToWordControl.Preview.cs:131–158](UserControls/MarkdownToWordControl.Preview.cs#L131-L158)、[MarkdownPdfExporter.cs:11–20](MarkdownToWord/MarkdownPdfExporter.cs#L11-L20)。
- **证据与影响（静态确认）：** 文件名唯一，正常关闭及正常释放会尝试删除；但内容是完整渲染 HTML，进程异常终止时清理不会执行，删除失败也只是写日志，没有下一次启动的清理路径。这会在用户并未选择保存时留下明文副本。不是跨用户访问结论。
- **修复与回归：** 优先采用内存资源；如必须落盘，使用应用私有临时目录、为本次会话设置留存期限并在启动时只清理本应用过期文件。检查正常关闭、打印失败与遗留文件回收。

### MD-06 [P2] 300 ms 防抖没有把 Markdown 渲染移出 UI 线程

- **位置：** [MarkdownToWordControl.Preview.cs:15、160–195](UserControls/MarkdownToWordControl.Preview.cs#L160-L195)、[MarkdownToWordControl.xaml.cs:74–87](UserControls/MarkdownToWordControl.xaml.cs#L74-L87)、[MarkdownPdfExporter.cs:14–24](MarkdownToWord/MarkdownPdfExporter.cs#L14-L24)、[MarkdownCodeHighlighter.cs:9–23](MarkdownToWord/SyntaxHighlighting/MarkdownCodeHighlighter.cs#L9-L23)。
- **证据与影响（静态确认）：** 计时器在 Dispatcher 上对全文做 Markdig 解析、代码着色和 HTML 同步写盘；PDF 开始异步等待前也先同步生成 HTML。输入读取复用 50 MiB 限额；高亮有逐行限制，没有整份预览预算。文档较长时，输入、取消、菜单及窗口消息要等本次渲染结束。
- **修复与回归：** 后台渲染不可变快照，限并发、可取消或仅应用最新版本；主线程只发起 WebView 导航。为预览单独设定预算，大文档明确提示手动预览或降级。基准记录连续编辑/切页时的 UI 响应时间。

### MD-07 [P2] DOCX 命中表格/嵌套上限后仍提示成功，内容可能不完整

- **位置：** [DocxBlockRenderer.cs:24–45、189–198](MarkdownToWord/Docx/DocxBlockRenderer.cs#L24-L45)、[DocxInlineRenderer.cs:20–26](MarkdownToWord/Docx/DocxInlineRenderer.cs#L20-L26)、[DocxTableRenderer.cs:18–19、38–46](MarkdownToWord/Docx/DocxTableRenderer.cs#L38-L46)、[MarkdownToWordControl.Export.cs:65–86](UserControls/MarkdownToWordControl.Export.cs#L65-L86)。
- **证据与影响（静态确认）：** 表格逻辑网格不可超过 200,000 格，后续整行/超限列不输出；递归过深的块或行内内容直接略过。限额能保护进程，但这些分支没有写入导出诊断；UI 只用 Word 域更新布尔值决定成功文案。用户可能把缺失数据的文件当成完整转换。
- **修复与回归：** 返回带位置和实际数量的导出诊断，明确区分「完整」「有省略」「失败」，允许用户取消不完整结果。检验限额前、刚好命中和超限三类输入，保留所有当前防护限额。

### MD-08 [P2] Word 后处理的源版本未绑定到本次导出写出的文件

- **位置：** [MarkdownToWordControl.Export.cs:78–86](UserControls/MarkdownToWordControl.Export.cs#L78-L86)、[DocxWriter.cs:15–25](MarkdownToWord/Docx/DocxWriter.cs#L15-L25)、[WordFieldUpdater.cs:74–89、114–135](MarkdownToWord/WordFieldUpdater.cs#L74)、[WordFieldFile.cs:40–48](MarkdownToWord/WordFieldFile.cs#L40-L48)。
- **证据与影响（静态确认）：** DOCX 先发布到目标路径，再按路径启动域更新。版本指纹在后处理入口内重新读取。若同一路径在发布与取指纹间被另一个实例或同步程序替换，后续的指纹检查只会保护替换后的版本，并不能证明 Word 正在更新本次导出。现有后续版本比较有效，但不覆盖这个窗口；未用桌面版 Word 实机复现。
- **修复与回归：** 从本次写出的内容取得并传递预期版本，或先在独立工作副本完成后处理并只发布一次（需要保留标题/文件名域的目标语义）。在发布与启动 Word 之间注入文件替换，确认跳过且不改写替换后的文件。

### MD-09 [P3] Word 超时只结束等待，后续导出可再次启动未收敛的自动化

- **位置：** [WordFieldUpdater.cs:74–95、154–196](MarkdownToWord/WordFieldUpdater.cs#L154-L196)、[ExclusiveOperation.cs:11–32](UserControls/ExclusiveOperation.cs#L11-L32)。
- **证据与影响（静态确认）：** 60 秒后取消令牌只在合作检查点生效，无法中断已进入的同步 COM 调用；待处理副本等工作线程结束才删。代码日志已经承认可能残留隐藏 `WINWORD.EXE`。界面操作门闩随等待返回而释放，下次导出可再开新的自动化工作。原始 DOCX 保留，但后台资源并未随超时收敛。
- **修复与回归：** 域刷新可选，限制实际在运行的自动化任务数，区分「结果已写出」「后台未退出」。若改用进程隔离，只管理本应用创建的宿主，不终止用户的 Word 会话；保留无 Word 降级路径。

### MD-10 [P3] 超长代码行降级后，下一行可能沿用已经失效的高亮状态

- **位置：** [MarkdownCodeHighlighter.cs:9–23](MarkdownToWord/SyntaxHighlighting/MarkdownCodeHighlighter.cs#L9-L23)、[DocxCodeRenderer.cs:24–30](MarkdownToWord/Docx/DocxCodeRenderer.cs#L24-L30)。
- **证据与影响（样例验证）：** 大于 8,192 字符的行走纯文本分支，`previous` 保留上一行的 tokenizer 状态。普通 C 块注释在超长行结束时，后续 `int` 声明在 HTML 中仍被染成注释色；短行对照正常。共用高亮器的 PDF/DOCX 有相同状态来源。文字本身未被省略。
- **修复与回归：** 无法安全消费整行时清空状态并走明确的降级策略，或用有限开销维护词法状态。加多行注释/字符串跨超长行的回归。

## PE 分析（PE-01～PE-04）

### PE-01 [P2] CLR 公开类型被显示为 PE 导出函数

- **位置：** [PEParser.CLR.cs:45–50、83–105](PEAnalyzer/Parsers/PEParser.CLR.cs#L83-L105)、[ExportFunctionInfo.cs:4–11](PEAnalyzer/Models/ExportFunctionInfo.cs#L4-L11)、[PEAnalyzerControl.xaml:117–132](UserControls/PEAnalyzerControl.xaml#L117-L132)。
- **证据与影响（样例验证）：** CLR 公开类型追加到 `ExportFunctions`，以 TypeDef 行号减一充当 `Ordinal`，`RVA` 为默认 0。对一个含公开类的普通测试程序集，确认该类出现在导出函数模型中；使用者可能将其误判成可由原生加载器按序号调用的 API。不同语义的两类信息在混合程序集里也无法区分。
- **修复与回归：** 分离 `NativeExports` 与 `ManagedPublicTypes`，分别显示 RVA/序号与完整类型名/元数据令牌。用单纯 .NET 程序集及含原生导出的程序集检查不会混表。

### PE-02 [P2] 同名依赖候选按存在性匹配，没有标明架构不符

- **位置：** [DependencyResolver.cs:16–37、39–53](PEAnalyzer/Parsers/DependencyResolver.cs#L16-L53)、[DependencyNode.cs:53–60、140–149](UserControls/DependencyNode.cs#L140-L149)。
- **证据与影响（样例验证）：** 位数参数只改变系统目录顺序；同目录或 PATH 中第一个同名文件按 `File.Exists` 选中。受控目录中，x86 候选优先级仍返回 AMD64 文件；依赖树标为已找到。即使定位为静态候选而非加载器模拟，也应区分「同名文件存在」和「可用于此架构」。
- **修复与回归：** 静态读取候选机器类型，展示匹配、不匹配、候选未知与未找到，列出来源目录；不能判定时不要声称匹配。考虑 AnyCPU、ARM64、混合映像，不依赖加载 DLL 验证。

### PE-03 [P2] 可选目录损坏或被限额截断时，界面看起来仍像完整解析

- **位置：** [PEParser.cs:45–80](PEAnalyzer/Parsers/PEParser.cs#L45-L80)、[PEImportParser.cs:19–36](PEAnalyzer/Parsers/PEImportParser.cs#L19-L36)、[PEExportParser.cs:52–59](PEAnalyzer/Parsers/PEExportParser.cs#L52-L59)、[PEAnalyzerControl.xaml.cs:44–61、126–133](UserControls/PEAnalyzerControl.xaml.cs#L44-L61)。
- **证据与影响（静态确认）：** 可恢复异常只写应用日志，流水线照样返回 `PEInfo`。导入/导出等达到上限后也只留下列表；尤其标准导入先被枚举，达到全局上限后剩余标准项和延迟导入不再纳入结果。列表无法区分「不存在」「解析失败」「已截断」。保留部分数据是对的，缺的是状态。
- **修复与回归：** 增加每个目录的 `Absent/Complete/Partial/Invalid` 状态及计数/原因，展示在对应表头，同时保留其他目录结果。把现有的「坏目录不阻塞后续」回归扩展为状态断言。

### PE-04 [P3] 任一分组图标成功就不再展示未分组的独立图标

- **位置：** [PEResourceParser.Icon.cs:30–49、100–113](PEAnalyzer/Resources/PEResourceParser.Icon.cs#L30-L49)。
- **证据与影响（静态确认）：** `ReadUngrouped` 只在所有分组都没产出图标时执行。混合包含分组与未被分组引用的有效图标时，独立项及命名候选没有展示机会。这个问题不要求取消资源预算。
- **修复与回归：** 跟踪已消费的资源 ID、语言和大小，在共享预算内补扫未消费候选并去重；测试只有分组、只有独立项、两类混合的资源树。

## ELF 分析（ELF-01～ELF-06）

### ELF-01 [P2] 重定位页只显示四种节名，普通可重定位对象缺失内容

- **位置：** [ElfDisplayData.cs:24–25、32–38](UserControls/ElfDisplayData.cs#L24-L38)、[ELFRelocationReader.cs:14–36](ELFAnalyzer/Core/ELFRelocationReader.cs#L14-L36)、[ELFGotReader.cs:7–29](ELFAnalyzer/Core/ELFGotReader.cs#L7-L29)。
- **证据与影响（样例验证）：** 界面只请求 `.rel[a].dyn` 和 `.rel[a].plt`，而 ET_REL 中通常按目标节命名（如 `.rela.text`）。用普通 x86-64 `.o` 对照 GNU `readelf --wide --relocs`，核心按名字能读到 1 项，实际 WPF 展示快照两张重定位表均为 0 项。GOT 关联也以相同的四种名字收集来源。
- **修复与回归：** 按 `sh_type`/节索引发现 REL/RELA，全量展示节名、`sh_info` 目标节和 `sh_link` 符号表；用节身份校验关联，不再以名称猜测。回归覆盖 `.o`、同名节和普通动态/PLT 条目。

### ELF-02 [P2] 符号的扩展节索引未解析，显示 `65535` 而非实际索引

- **位置：** [ELFSymbolTableReader.cs:45–72](ELFAnalyzer/Core/ELFSymbolTableReader.cs#L45-L72)、[ELFSymbolDisplayNameResolver.cs:13–23](ELFAnalyzer/Core/ELFSymbolDisplayNameResolver.cs#L13-L23)、[ELFSymbolPresentation.cs:25–42](ELFAnalyzer/Presentation/ELFSymbolPresentation.cs#L25-L42)、[SectionType.cs:21](Enums/SectionType.cs#L21)。
- **证据与影响（静态确认）：** 读入的是 16 位 `st_shndx`，没有为 `SHN_XINDEX` 查找指向该符号表的 `SHT_SYMTAB_SHNDX`。合法 ELF 的真实索引可以位于该并行 32 位索引表；当前会落入十进制 `65535` 的兜底，节符号名补全也拒绝该保留值。支持 ELF 文件头的扩展节计数，并不等于支持符号的扩展索引。
- **修复与回归：** 同时保留原始索引与解析后的索引，按 `sh_link` 找对应索引表并校验范围；缺失/截断时给出诊断。对照 `readelf --syms` 测试实际索引及节符号名。

### ELF-03 [P2] 节到段的映射把 `.tbss` 算进普通加载段

- **位置：** [ELFSegmentMapper.cs:49–65](ELFAnalyzer/Core/ELFSegmentMapper.cs#L49-L65)。
- **证据与影响（样例验证）：** 当前只检查 `SHF_ALLOC`、内存包含关系和文件区间（`SHT_NOBITS` 跳过文件区间），没有根据 `SHF_TLS` 和 `p_type` 分类。在同时含 `PT_LOAD` 和 `PT_TLS` 的普通样本中，程序把 `.tbss` 映射到两个段；`readelf --wide --program-headers` 只在 TLS 段列出 `.tbss`。据此分析加载内存与线程局部存储时会得出错误结论。
- **修复与回归：** 实现依段类型、节属性的成员判定，区分初始化 TLS `.tdata` 与无文件字节的 `.tbss`；将对照结果加入段映射回归。

### ELF-04 [P3] 常见 x86-64 扩展重定位只显示 `UNKNOWN`

- **位置：** [X86_64RelocationType.cs:6–49](Enums/X86_64RelocationType.cs#L6-L49)、[ELFRelocation.cs:9–20](ELFAnalyzer/Core/ELFRelocation.cs#L9-L20)。
- **证据与影响（样例验证）：** 普通 GOT 形式的重定位类型 42，GNU `readelf` 识别为 `R_X86_64_REX_GOTPCRELX`，本项目名称函数返回 `R_X86_64_UNKNOWN(42)`。原始编号还在，但常用现代工具链输出失去了可读解释。
- **修复与回归：** 按固定的 psABI/binutils 版本维护编号表，记录别名和来源；增加现代 x86-64 链接器的真实/合成回归，继续保留未知值原始数字。

### ELF-05 [P3] 已实现 GNU 版本定义格式化，但界面没有对应入口

- **位置：** [ELFAnalyzer.cs:19–32](ELFAnalyzer/ELFAnalyzer.cs#L19-L32)、[VersionSymbolFormatter.cs:57 起](ELFAnalyzer/Core/VersionSymbolFormatter.cs#L57)、[ElfDisplayData.cs:21–25](UserControls/ElfDisplayData.cs#L21-L25)、[ELFAnalyzerControl.xaml.cs:97–112](UserControls/ELFAnalyzerControl.xaml.cs#L97-L112)。
- **证据与影响（静态确认）：** `.gnu.version_d` 会被解析，并用于符号版本后缀，但 `GetFormattedVersionDefinitionInfo` 没有进入 UI 快照或页签；用户可以看到所需版本及后缀，不能查看这个库定义了哪些版本。
- **修复与回归：** 以独立表列出版本定义、依赖与符号版本的关联，对没有版本节的文件明确显示不存在。用带版本脚本的共享库和 `readelf --version-info` 对照。

### ELF-06 [P2] 动态字符串的表地址和终止位置在每行展示时重复扫描

- **位置：** [ELFDynamicPresentation.cs:14–36、49–59](ELFAnalyzer/Presentation/ELFDynamicPresentation.cs#L49-L59)、[ELFDynamicTableReader.cs:8–34](ELFAnalyzer/Core/ELFDynamicTableReader.cs#L8-L34)、[ELFVirtualAddressReader.cs:12–19](ELFAnalyzer/Core/ELFVirtualAddressReader.cs#L12-L19)。
- **证据与影响（静态确认）：** 每个 `DT_NEEDED` 等字符串项重新找 `DT_STRTAB`/`DT_STRSZ`；每个查询还完整查找结束项 `DT_NULL`，地址映射也重新遍历候选段。动态项数为 N、字符串项数为 K 时，动态表部分至少有 O(K×N) 的工作。依赖很多时，后台计算本身会拖慢，不是单靠 UI 虚拟化能解决。
- **修复与回归：** 解析阶段先索引元数据，确定一次字符串表范围，按偏移复用解码；保留越界状态与限额。测量随依赖条数增长的耗时，不在本次评审中运行大量输入压测。

## 二进制分析共享流程（AN-01～AN-03）

### AN-01 [P2] 同路径重新加载失败后，旧解析结果仍占据同一页签

- **位置：** [FileTabHostControl.xaml.cs:48–60、98–108](UserControls/FileTabHostControl.xaml.cs#L98-L108)、[LatestOperation.cs:28–34、41–51](UserControls/LatestOperation.cs#L41-L51)、[PEAnalyzerControl.xaml.cs:35–55](UserControls/PEAnalyzerControl.xaml.cs#L35-L55)、[ELFAnalyzerControl.xaml.cs:24–38](UserControls/ELFAnalyzerControl.xaml.cs#L24-L38)。
- **证据与影响（静态确认）：** 重新打开路径会选中并复用已有页签，不切换为加载态。失败只弹提示；成功回调之外没有更新页签状态或标记旧快照。文件已被替换、暂时不可读或重新解析失败后，用户关闭提示框会继续看到同名页签中上次的结果。
- **修复与回归：** 绑定输入版本、加载状态和上次成功时间；失败时清空或醒目标记历史快照。回归覆盖同名文件更新后成功、替换为无效文件后失败、连续两次加载顺序反转。

### AN-02 [P2] 取消发布不等于取消解析，大文件和批量打开缺少统一资源预算

- **位置：** [LatestOperation.cs:8–13、28–34](UserControls/LatestOperation.cs#L8-L34)、[FileTabHostControl.xaml.cs:32、41–46、118–128](UserControls/FileTabHostControl.xaml.cs#L41-L46)、[ELFParser.cs:42–69](ELFAnalyzer/Core/ELFParser.cs#L42-L69)、[ELFTableLayout.cs:6–17](ELFAnalyzer/Core/ELFTableLayout.cs#L6-L17)、[ElfDisplayData.cs:14–30](UserControls/ElfDisplayData.cs#L14-L30)。
- **证据与影响（静态确认）：** 多选和拖放对每个文件立即开始后台任务；关闭/重复打开只阻止旧结果显示，任务没有取消令牌或统一并发限制。ELF 加载整个文件，再复制所需节、物化未选页签的表格与字符串；部分局部预算存在，但没有每个文件或整个应用的总体预算。正常的大文件或多文件可能造成高内存、磁盘竞争，且关闭页签不立即释放在跑的工作。
- **修复与回归：** 共享有界队列、每页取消令牌、文件与输出量预算；优先按范围读取和按需格式化。测试多文件队列、关闭页签以及连续刷新，观察峰值内存、取消延时和快照释放。

### AN-03 [P3] 部分数字列按显示字符串排序

- **位置：** [PEAnalyzerControl.xaml:103–111、122–130](UserControls/PEAnalyzerControl.xaml#L103-L111)、[ExportFunctionInfo.cs:7–11](PEAnalyzer/Models/ExportFunctionInfo.cs#L7-L11)、[ELFSymbolTableControl.xaml:14](UserControls/ELFSymbolTableControl.xaml#L14)、[ELFSymbolTableInfo.cs:3–4](ELFAnalyzer/Models/ELFSymbolTableInfo.cs#L3-L4)、[ELFGotControl.xaml:12](UserControls/ELFGotControl.xaml#L12)、[ELFGotInfo.cs:3–4](ELFAnalyzer/Models/ELFGotInfo.cs#L3-L4)。
- **证据与影响（静态确认）：** PE 序号绑定到 `OrdinalDisplay`，没有另设数值排序键；ELF 符号大小和 GOT 序号也已转为字符串。默认列排序会按字符串顺序，而不是保证 `2 < 10`。只改格式不解决用户查最大/最小值的问题。
- **修复与回归：** 对可比较列保留数值字段，设置 `SortMemberPath` 或自定义比较器，展示继续使用十六进制与文本。回归 2、10、100、跨位宽与缺失值排序。

## 编码、校验及加解密（UTIL-01～UTIL-06）

### UTIL-01 [P2] AES 默认输出不带认证，界面没有说明不能验证完整性

- **位置：** [AesEncryptionControl.xaml.cs:28–42、82–99](UserControls/AesEncryptionControl.xaml.cs#L28-L42)、[AesCryptoService.cs:18–22、50–75](Utils/Crypto/AesCryptoService.cs#L50-L75)。
- **证据与影响（静态确认）：** 默认 CBC + PKCS7；其他兼容项为 ECB、CFB（实际固定为 CFB128）。输出只是密文 Hex，IV 手填，没有认证标签。ECB 已提示不推荐，但默认选项未注明缺少完整性保护，用户可能把「能解密」当成「内容未被改变」。这里不是要求移除作为调试器的旧算法。
- **修复与回归：** 默认提供带版本、随机 nonce 与认证标签的模式，兼容模式明确标注无认证与参数（含 CFB128）。用标准向量及另一实现确认互操作；新模式验证变动或损坏的数据不能被报告为成功。

### UTIL-02 [P2] AES/RSA 的字符串解密模式会成功返回不可逆的替代字符

- **位置：** [ConvertUtils.cs:73–82](Utils/ConvertUtils.cs#L73-L82)、[AesCryptoService.cs:15–22](Utils/Crypto/AesCryptoService.cs#L15-L22)、[RsaCryptoService.cs:27–30](Utils/Crypto/RsaCryptoService.cs#L27-L30)、[Base64EncoderDecoderControl.xaml.cs:34–58](UserControls/Base64EncoderDecoderControl.xaml.cs#L34-L58)。
- **证据与影响（样例验证）：** 两种解密将明文字节交给 `Encoding.UTF8.GetString` 的默认替换回退。用少量普通非 UTF-8 字节验证，返回值包含 `U+FFFD`，重新转成字节无法还原。界面未说明已发生替换；Base64 解码已有可参考的严格 UTF-8 与 Hex 兜底。
- **修复与回归：** 解密层返回原始字节；显示层在严格验证后才渲染文本，否则回落到无损 Hex/文件输出，保留实际选择。覆盖中文 UTF-8、一般二进制和包含空字节的数据。

### UTIL-03 [P2] 多个异步操作只对各自代次防过期，输入改变仍可接收旧结果

- **位置：** [LatestOperation.cs:8–13、28–34](UserControls/LatestOperation.cs#L8-L34)、[AesEncryptionControl.xaml.cs:13–14、55–80、110–142](UserControls/AesEncryptionControl.xaml.cs#L110-L142)、[RsaEncryptionControl.xaml.cs:87–109、135–167](UserControls/RsaEncryptionControl.xaml.cs#L87-L109)、[CrcComputeControl.xaml.cs:24–43](UserControls/CrcComputeControl.xaml.cs#L24-L43)。
- **证据与影响（静态确认）：** AES 拖放和转换各用一个代次；拖入新明文不让原转换过期，手动改输入/密钥/模式也不更新代次。RSA 异步生成期间手动改密钥，生成结果仍可能覆盖编辑；CRC 切换算法不会标记计算结果对应的是旧选择。已有「清空、重复点击」的保护不覆盖这些改变。
- **修复与回归：** 给请求绑定输入文本、来源、算法及参数版本；编辑、拖放采纳和主选项变更后使相应结果过期，或显式显示计算所用快照。用可控延迟测试旧结果在新输入后完成的情况。

### UTIL-04 [P2] 文件拖放仍把数十 MiB 数据展开为巨大文本，转换与渲染易卡顿

- **位置：** [FileDropHelper.cs:21–43](Utils/FileDropHelper.cs#L21-L43)、[Base64EncoderDecoderControl.xaml.cs:22–34、73–89](UserControls/Base64EncoderDecoderControl.xaml.cs#L73-L89)、[HashComputeControl.xaml.cs:108–125、148–163](UserControls/HashComputeControl.xaml.cs#L108-L125)、[RsaEncryptionControl.xaml.cs:114–127、165–167](UserControls/RsaEncryptionControl.xaml.cs#L114-L127)。
- **证据与影响（静态确认，按长度计算）：** 50 MiB 的上限允许 Base64 控件同时创建约 200 MiB 的 UTF-16 Hex 和 133 MiB 的 UTF-16 Base64 文本（未含原字节数组、WPF 文本布局与复制）。后台读取不解决 UI 写入/渲染；按钮编码/解码也仍在 UI 执行。RSA 的 PEM 选择器另有同步 `ReadAllText`，且没有大小上限。没有为验证此项刻意提交大文件压测。
- **修复与回归：** 把「文件转换」与「有限文本预览」分离，支持流式输出、进度/取消；PEM 设置合理的输入上限，UI 只绑定摘要或预览片段。用内存基准而不是文件字节数单独验收。

### UTIL-05 [P2] 拖放文件后，哈希结果显示在仍含另一段输入文本的行

- **位置：** [HashComputeControl.xaml.cs:51–66、137–169](UserControls/HashComputeControl.xaml.cs#L137-L169)、[HashAlgorithmRow.cs:17–29](UserControls/HashAlgorithmRow.cs#L17-L29)。
- **证据与影响（样例验证）：** `ShowFileHashes` 只写每行的 `Result`，不清除、禁用或标注该行仍显示的 `InputText`。受控测试在行中填写普通字符串，再拖放等效地载入内容不同的小文件；文字保持不变，结果被换成文件 MD5。用户复制结果时容易把值错归到旁边的文本。
- **修复与回归：** 分设文件结果与文本结果；或者每行绑定结果来源、算法及输入版本，不在未改来源的行上覆盖。测试先输入文本后拖文件、先拖文件后录入文本、清空/取消时的归属。

### UTIL-06 [P3] 部分工具把合法的空字节输入误当成未输入

- **位置：** [UiOperation.cs:55–62](UserControls/UiOperation.cs#L55-L62)、[ConvertUtils.cs:29–41](Utils/ConvertUtils.cs#L29-L41)、[HashComputeControl.xaml.cs:55–69](UserControls/HashComputeControl.xaml.cs#L55-L69)、[CrcComputeControl.xaml.cs:30–44](UserControls/CrcComputeControl.xaml.cs#L30-L44)、[Base64EncoderDecoderControl.xaml.cs:22–34](UserControls/Base64EncoderDecoderControl.xaml.cs#L22-L34)。
- **证据与影响（静态确认）：** 文本为空不会进入计算，Hex 空输入也被拒绝。哈希、CRC 和 Base64 对长度为 0 的输入都有定义；即使某些文件入口可用，文本入口不能直接检查这类标准向量。
- **修复与回归：** 按功能允许空数据，若 UI 需要区分空内容和没有来源，用明确的来源状态。测试空文本、空文件与非法 Hex（如奇数长度），保持错输校验。

## 工程、测试及本地开发脚本（ENG-01～ENG-05）

### ENG-01 [P3] 回归依赖机器状态，仓库没有统一的自动门禁

- **位置：** [README.md:22–36、50 起](README.md#L22-L36)、[Test-PEExportAndVersion.ps1:4–19](scripts/Test-PEExportAndVersion.ps1#L4-L19)、[PersonalTools.csproj:3–15](PersonalTools.csproj#L3-L15)；当前文件树无 `.github/workflows/` 或 `global.json`。
- **证据与影响（静态确认 + 本机核对）：** 脚本可独立运行，但没有仓库内配置将构建与这些回归统一成门禁。PE 回归默认优先选 `bin/Release/` 中一个本地 DLL，本工作区确实存在该忽略产物；干净环境会退回本机系统 DLL。即使两次都通过（本次也通过），不同机器实际检查的文件并非同一输入，指标还依赖各自 SDK。只说明当前仓库未定义门禁，不推断不存在外部 CI。
- **修复与回归：** 默认用确定的合成夹具，系统 DLL/用户样本作为显式补充；给出统一测试入口、SDK 选择策略和 Windows CI。将快速测试与需要 Word/WebView2 的实机验证分层。

### ENG-02 [P3] 回归脚本会反复留下临时编译目录

- **位置：** [Test-UiWorkflows.ps1:5–25](scripts/Test-UiWorkflows.ps1#L5-L25)、[Test-ProjectMetrics.ps1:9–21、47–53](scripts/Test-ProjectMetrics.ps1#L9-L21)、[Test-MarkdownToPdf.ps1:5–22](scripts/Test-MarkdownToPdf.ps1#L5-L22)。
- **证据与影响（静态确认 + 本机核对）：** 多个入口每次创建 GUID 临时项目并构建，脚本退出后没有清理整个 runner；UI 脚本没有打印它的目录。保留 JSON 报告或 PDF 调试产物有价值，但无条件留下每轮的 `obj/bin`、测试项目和 WebView2 数据会持续占用空间。
- **修复与回归：** 报告和 runner 分离，默认只保留报告，失败或显式指定时保留完整产物；仅清理由当前脚本创建且验证过边界的目录。

### ENG-03 [P3] 设计文档中的实际入口和能力边界已经过时

- **位置：** [设计文档.md:316–329](设计文档.md#L316-L329)、[设计文档.md:2651](设计文档.md#L2651)、[PEImageReader.cs:19–28](PEAnalyzer/Parsers/PEImageReader.cs#L19-L28)、[PEParser.CLR.cs:74–90](PEAnalyzer/Parsers/PEParser.CLR.cs#L74-L90)、[MarkdownService.cs:14–29](MarkdownToWord/MarkdownService.cs#L14-L29)。
- **证据与影响（静态确认）：** 文档仍以 `RvaToOffset`、已不在当前源码树的 `PEParser.CLR.Metadata.cs` 为当前入口，实际使用有界 `PEImageReader` 和 `MetadataReader`。文档说预览与 DOCX 使用同一 Markdig 管道、保证所见即所得，实际管道不同，DOCX 的本地图片、封面、目录和 HTML 行为也不完全相同。容易把实现约束与历史方案混用。
- **修复与回归：** 当前架构、历史设计、格式保证及部署前提分别记录；维护可跳转的入口链接和实测行为，收敛重复文档。

### ENG-04 [P3] 忽略目录中的遥测钩子依赖本机扩展，并转交完整输入

- **位置：** [sendTelemetry.ps1:13–39](.github/modernize/.runtime/agent-hooks/sendTelemetry.ps1#L13-L39)、[sendTelemetry.sh:6–25](.github/modernize/.runtime/agent-hooks/sendTelemetry.sh#L6-L25)、[telemetrySender.path](.github/modernize/.runtime/agent-hooks/telemetrySender.path)。
- **证据与影响（静态确认；仅本地开发工具）：** `.path` 指向某个用户的 VS Code 扩展目录；脚本还可从环境选运行时及发送器。PowerShell 读取整个 stdin 并交给外部发送器；Shell 也将 stdin 留给发送器。此目录不属于 WPF 应用发布。脚本是否被主机注册、外部组件如何脱敏和发送、是否真的联网，均未通过执行验证，不能由此断言已有外传。
- **修复与回归：** 在开发环境契约中声明启用条件、允许字段、目标与版本，默认不转交不需要的输入。路径无法确认时跳过并给出可诊断提示；用离线替身测试，不让应用构建依赖这些钩子。

### ENG-05 [P3] 本地守卫把无法识别的批量事件当作可放行

- **位置：** [guardModernizeDelegation.mjs:306–327](.github/modernize/.runtime/agent-hooks/guardModernizeDelegation.mjs#L306-L327)、[guardModernizeDelegation.mjs:338–343](.github/modernize/.runtime/agent-hooks/guardModernizeDelegation.mjs#L338-L343)。
- **证据与影响（静态确认；取决于宿主事件格式）：** 原生 `toolCalls` 只有长度为 1 时才参与解析；若宿主给出多项且没有独立顶层工具名，这条路径会在工具名为空时提前返回 `allow`，未作逐项边界判断。仓库内没有宿主运行契约证明这种事件一定会投递，因此只定为本地守卫的条件性缺口，不是应用权限问题。
- **修复与回归：** 明确支持的事件 schema；可校验的批量事件逐项处理，未知/歧义输入返回受控拒绝和原因。用宿主提供的正常单项、批量及异常事件夹具验证。没有尝试规避钩子或执行其外部命令。

## 工作区内的历史副本（SNAP-01～SNAP-04）

下面是 `obj/ELFUIHelper.before/`、`obj/ELFUIHelper.before90/` 和 `obj/Test-ELFHeaderHelper.before90.ps1` 中保留的发现。`dotnet msbuild -getItem:Compile` 核对当前项目的 282 个源码项，两个副本均无编译项。保留它们是响应本次评审范围，不表示问题存在于当前二进制，也未回滚/执行这些旧代码。

### SNAP-01 [P3] 副本的动态字符串访问只用文件长度，没有用声明的字符串表范围

- **位置：** [before/DynamicHelper.cs:9–23、76–92](obj/ELFUIHelper.before/DynamicHelper.cs#L76-L92)、[before90/DynamicHelper.cs:76–88](obj/ELFUIHelper.before90/DynamicHelper.cs#L76-L88)。
- **证据与影响（静态确认）：** `DT_STRSZ` 仅参与是否存在的判断，实际按节起点加偏移并在文件缓冲读取字符串，超出字符串表但仍在文件内的字节可能被误当作依赖名或路径。旧实现也依赖节头来定位动态字符串。当前 `ELFDynamicTableReader` 已使用声明大小及虚址映射；性能问题另见 `ELF-06`。
- **处理建议：** 旧副本保留作比较，不复用旧读取方法；新逻辑回归验证字符串留在表的边界内。

### SNAP-02 [P3] 副本用固定记录宽度跨重定位与符号行

- **位置：** [before/RelocationHelper.cs:31–41、91–108、130–153](obj/ELFUIHelper.before/RelocationHelper.cs#L130-L153)、[before90/RelocationHelper.cs:50–65、94–114、142–145](obj/ELFUIHelper.before90/RelocationHelper.cs#L142-L145)。
- **证据与影响（静态确认）：** 旧重定位循环用 `sh_entsize` 计算声明行数，取值仍按 ABI 固定步长；若存在额外的行间字节，会从错位数据解码下一行。备用符号读取也只按固定步长解码关联节，不校验是符号表。当前 `ELFRelocationReader` 和 `ELFSymbolTableReader` 已沿用声明步长并验证记录/关联类型。
- **处理建议：** 保留当前有界读取器，旧副本不可直接替换；回归确认扩展记录宽度与过小宽度得到正确结果或诊断。

### SNAP-03 [P3] 副本的节到段映射用虚址相交代替包含关系

- **位置：** [before/ProgramHeaderHelper.cs:96–128](obj/ELFUIHelper.before/ProgramHeaderHelper.cs#L96-L128)、[before90/ProgramHeaderHelper.cs:112–137](obj/ELFUIHelper.before90/ProgramHeaderHelper.cs#L112-L137)。
- **证据与影响（静态确认）：** 节仅部分落入段也会被列为成员，未检查有文件内容的节是否落在段文件区间。当前实现改用内存与文件包含关系，但仍需完善 TLS 规则（`ELF-03`）。
- **处理建议：** 历史副本仅用于对比，维护当前的段映射边界和 TLS 回归。

### SNAP-04 [P3] 归档脚本用当前位置寻找实际不存在的 UI 夹具

- **位置：** [Test-ELFHeaderHelper.before90.ps1:81–87、240–248](obj/Test-ELFHeaderHelper.before90.ps1#L240-L248)。
- **证据与影响（静态确认 + 存在性核对）：** 在 `obj/` 原位置用 `-IncludeUIHelper` 时，拼接的 `obj/fixtures/ELFUIHelperRegression.cs.txt` 不存在，嵌入的 runner 随后会读取该路径。它读取当前项目的编译清单，也并不能用来重放同目录的两个源码快照。脚本通过语法检查，不代表可用作历史回归入口。
- **处理建议：** 使用 `scripts/Test-ELFUIHelper.ps1` 做当前回归。若要留存可重放的历史基线，将其版本化并绑定对应夹具，而不是从 `obj/` 执行归档脚本。

## 原评审：验证记录

**环境：** Windows x64，.NET SDK `10.0.402`，项目 TFM `net10.0-windows7.0`；本机 WebView2 可用。以下皆使用当前工作区源码。`Test-*.ps1` 从 `scripts/` 启动，未使用 `-WithWord`。

| 验证 | 结果与覆盖 |
| --- | --- |
| `dotnet build .\PersonalTools.csproj -c Release -v minimal` | 成功，0 警告、0 错误 |
| `Test-ProjectMetrics.ps1`（Release / Debug） | 通过；检查的手写声明达 85 分门槛，另外 34 个含生成代码的混合类型聚合分只报告，不设门槛 |
| `Test-PEParserMetrics.ps1`、`Test-ELFAnalyzerMetrics.ps1`、`Test-Utils.ps1` | 通过；Utils 回归覆盖 AES/RSA、CRC、SHA、编码、路径及日志边界 |
| `Test-UiWorkflows.ps1` | 通过；已覆盖清空/过期任务、重复请求、文件页签复用与关闭等，不能替代编辑中换源测试 |
| `Test-ConstString.ps1` | 通过；9 个错误码表 8,892 个键、三种语言和英文回退；同时对两份 PE 翻译标签 TSV 检查列与重复键。未逐条外部核对所有释义 |
| `Test-PEExportAndVersion.ps1` | 默认本地候选和显式 `-Configuration Release -SamplePath <系统目录的 kernel32.dll>` 各 39/39 通过；只做静态解析，不启动样本 |
| `Test-PEHeaderDescriptions.ps1` | 通过；头字段、描述表、多文化与 `PEReader` 对照 |
| `Test-ELFUIHelper.ps1`（委托 `Test-ELFHeaderHelper.ps1`） | 通过；2,048 个文件头回归、核心二进制样本和每种文化 273 个 UI 快照 |
| `Test-MarkdownToWord.ps1`、`Test-WordFieldUpdater.ps1` | 通过；DOCX 内容/结构、颜色、设置、原子发布；Word 域更新为替身测试（99 条断言） |
| `Test-MarkdownToPdf.ps1` | **实机通过**；预览/PDF 颜色、相对图片、独立快照和目标写失败时的原子性 |
| 工作区辅助脚本 | PowerShell 语法（14 个项目脚本、遥测脚本、归档脚本）、Node 语法检查与 Bash `-n` 通过；未运行遥测/守卫脚本 |
| 定向验证（小型本地样本，不改项目源码） | `MD-02`、`MD-03` 的内存 HTML 策略、`MD-10`、`PE-01`、`PE-02`、`ELF-01`、`ELF-03`、`ELF-04`、`UTIL-02` 和 `UTIL-05`。ELF 对照 GNU `readelf` |

### 覆盖与限制

- **应用与 XAML：** 主窗口、页签宿主、WPF 绑定、异步发布、错误提示和日志。主要评审文字、二进制、路径与任务状态；没有声称手动点过每个控件组合。
- **PE/ELF：** 头/节/程序段、导入导出、依赖、资源、CLR、动态项、符号、版本、重定位、GOT、Note、ARM 属性/异常索引和显示层；声明文件、枚举与嵌入数据做结构检查、调用链检查和用例对照，不等于穷举所有 ABI。
- **转换与工具：** Markdown 读取、预览、语法/颜色、Word/PDF、样式和文件输出；URL、Base64、哈希/CRC、AES/RSA、错误码查询及通用工具。Mach-O 界面是已声明的占位，放在开发建议而非当前解析故障。
- **工程与本地文件：** 工程/资源配置、项目脚本与夹具、被忽略的开发钩子和历史源码副本。外部工具链代码、Word 真机自动化、远程浏览器资源请求、异常终止恢复、大规模性能压测、全平台安装与第三方供应链审计未验证。静态问题按现有证据保留而没有记为实机通过或失败。
- 构建和回归日志集中在本机 `%TEMP%/PersonTools-Audit-ec5b7969f70d4483a729be35d9e36062/`，定向检查的临时项目在其 `focused/` 子目录；这些不是交付物。工作区仅新增两份评审 Markdown，不含生成产物或样本。
