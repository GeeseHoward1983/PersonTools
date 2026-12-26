# 09 · 跨模块性能、资源生命周期与可维护性评审（2026-12-25）

## 范围

面向当前项目的日常大文件、长表、反复切换与编辑操作，沿 WPF 事件、数据绑定、后台处理和文件 I/O 追踪实际工作量与资源持有期。先核对同目录 01–08 已有标题，不重复 ELF-07 等既有结论。仅评审常规使用，按实际后果分级；静态计数与实测分开标示。

## 发现
### PERF-01 [P3] 大文件计算六种摘要时将同一输入完整读取六遍

- **位置**：`Utils/FileDropHelper.cs:21-22`，`UserControls/HashComputeControl.xaml.cs:61-65,129-132,150-165,172-174`，`UserControls/FileHashAlgorithm.cs:19-25`。
- **场景与后果**：拖入移动盘上的 1 GiB 安装镜像核对摘要。虽然没有把文件展开进文本框，用户仍要等六轮扫描全部结束才看到结果，期间流一直打开；慢盘或缓存不足时重复取数尤其明显。
- **静态证据**：超过 128 KiB 后，`ReadLargeFile` 对六行做 `Array.ConvertAll`，每行 `Compute(Stream)` 都先把 `Position` 设为 0 再读到末尾。正常完成时合计 6 GiB 逻辑读取，多出 5 GiB；不等同于六倍物理读盘或墙钟时间。后台执行只把等待移出了界面线程。
- **修复与验证**：把文件读取和各行的计算解耦，复用一个分块缓冲区向各增量计算器分发，保留块间取消并统一释放。用计数流对 1 MiB 普通文件比较改前后读取量（6 MiB → 1 MiB），核对六项结果不变、取消后文件可立即重新打开写入。
### PERF-02 [P2] Markdown 每次输入都为未保存标记提取全文，绕过预览防抖

- **位置**：`UserControls/MarkdownToWordControl.xaml:74-76`，`UserControls/MarkdownToWordControl.Preview.cs:15,161-176`，`UserControls/MarkdownToWordControl.xaml.cs:21-22,120-129`，`MarkdownToWord/MarkdownTextFile.cs:8`。
- **场景与后果**：编辑带日志、代码块的 4 MiB ASCII 文档（读取上限 8 MiB），连续键入时即使右侧预览一次也没刷新，界面线程仍反复分配全文大小的临时对象，造成输入停顿和回收压力。
- **调用链**：`Editor_TextChanged → OnEditorChanged → UpdateDocumentStatus → DocumentLabel → IsDirty` 先读 `Editor.Text`，之后才重启 300 ms 计时器。即使长度不等、`Equals` 可立即返回，也已经取出了全文。
- **最小实测**：独立 .NET 10.0.16 WPF/STA、Release、无窗口；`TextBox` 预置每行 126 个 a 加 CRLF，预热追加 1 字符，再 `AppendText` 单字符 12 次。以 `GC.GetAllocatedBytesForCurrentThread` 取差，事件只计数为 22,272 B；增加与项目一致的 `string.Equals(box.Text,saved,Ordinal)` 后，1 Mi 字符分配 75,532,792 B，4 Mi 字符分配 302,027,360 B（约 288 MiB，后者 75.51 ms，对照 0.28 ms）。这是累计分配和局部耗时，不是峰值或整机按键延迟。
- **修复与验证**：变更先标记待核对，空闲时复用预览快照更新精确状态；离开、保存前仍即时确认。复测连续输入不再逐键提取全文，并验证撤销回原文能消除未保存标记、未到防抖时间退出仍有提示。
### PERF-03 [P3] PE 依赖树不同分支反复解析并保留同一 DLL 的完整结果

- **位置**：`UserControls/PEAnalyzerControl.xaml:81-91`，`UserControls/PEAnalyzerControl.xaml.cs:100-121,134-142`，`UserControls/DependencyNode.cs:29-32,49-55,61-65,70-78,102-109,138-158`，`PEAnalyzer/Parsers/PEParser.cs:14-27,38-41,53-56`。
- **场景与后果**：排查多个插件的导入时，分别展开它们指向同一路径的公共运行库。后面的分支仍需重新等待读盘和解析；收起分支后，各份函数表和资源仍挂在页签的树上。
- **静态证据**：`EnsureLoadedAsync` 仅复用当前节点的 `loadTask`；祖先集合只排除本分支环路。每个父节点分别 `new DependencyNode`，首次展开子节点都调用 `ParsePEFile`，执行导入、延迟导入、导出、版本、证书、CLR、图标七个目录入口，将 `Info` 留在节点中。若 5 个分支展开同一含 2,000 行导出的 DLL，就是 5 次解析、10,000 行导出对象；并非同一节点折叠重开会再读。
- **修复与验证**：在单次根文件加载范围内按规范路径合并在途请求及成功的只读快照，保留每分支独立的祖先、展开和选择状态；重载或关闭时释放缓存，失败允许重试。用 A、B 同时依赖 C 的菱形样例计数，首次分别展开应只解析 C 一次，重载后能取新值。
### PERF-04 [P2] 图文预览切回即重建，图片请求在界面线程同步读完整文件

- **位置**：`MainWindow/MainWindow.xaml:17,73-78`，`UserControls/MarkdownToWordControl.xaml:11,82`，`UserControls/MarkdownToWordControl.Preview.cs:23-35,62-65,116-127,185-209`，`MarkdownToWord/MarkdownWebHost.cs:56-64,70-79`，`MarkdownToWord/MarkdownPreviewPage.cs:16-22,26-31,36-39,49-65`。
- **场景与后果**：编辑含本地截图的说明书，切去其他工具，再切回已初始化的预览。内容未变也要重新等图片加载，慢盘上的同步读取会阻塞同一窗口的输入与切换。该开销与逐键提取正文无关。
- **静态证据**：`Unloaded` 停任务但保留预览；再次 `Loaded → OpenPreview → RefreshPreview` 无版本判断，后台生成新 GUID 地址并重新导航。响应为 `no-store`，WPF WebView2 的 `WebResourceRequested → Request → Resolve → OpenRead → ReadExactly` 在回调内同步完成，没有把图片读取移交后台。按每轮请求 10 张各 2 MiB 的不同图片计，每轮分配并读入 20 MiB；原页加三次完整切回共 80 MiB 逻辑读取，未计解码，不推断物理读盘量。
- **修复与验证**：对已成功显示且正文、基目录及资源版本未变的页面跳过重复导航，提供显式刷新；图片采用请求延迟完成机制，在有界后台读取后回界面线程提交，换页或关闭也要结束旧请求。记录导航数、图片打开数及线程，验证无改动切回不重读、改图刷新有效、旧页结果不串页。
### PERF-05 [P2] ELF 长符号表点击大小列时在界面线程同步重排全表

- **位置**：`ELFAnalyzer/Presentation/ELFSymbolPresentation.cs:11-15,25-26`，`UserControls/ElfDisplayData.cs:20-21,35`，`UserControls/ELFSymbolTableControl.xaml.cs:16-19`，`UserControls/ELFSymbolTableControl.xaml:10-14`，`ELFAnalyzer/Models/ELFSymbolTableInfo.cs:3-7`。
- **场景与后果**：打开带完整符号的较大构建产物，点击“大小”找大函数，再反向排序。后台解析已经结束，但每次排序仍占住界面线程，期间窗口不能及时响应滚动、换页。这里排序键是正确的数值，问题不是 ELF-05 的排序语义或 ELF-07 的名称解码。
- **原因与最小实测**：全部行以 `List` 直接交给只读 `DataGrid`，没有接管 `Sorting`；`SortMemberPath="NumericSize"` 走同步集合视图排序，行容器虚拟化不能减少参与排序的记录数。独立 .NET 10.0.16 WPF/STA Release，无窗口，使用含序号和 `ulong NumericSize` 的简化记录、`Random(42)` 生成大小；1,000 行预热后，计时 `grid.Items.SortDescriptions.Add` 添加升序键，测当前线程分配差。2 万行 62.63 ms / 22,261,800 B，10 万行 457.29 ms / 124,539,008 B。单次局部测量，不含解析、控件绘制或真实文件打开时间。
- **修复与验证**：大表接管列排序，对只读快照在后台用强类型键排序，按请求版本一次替换结果，保留选中项及方向。用同规模列表验证排序期间 Dispatcher 能处理输入，连续正反切换及重载后只显示最新顺序，并核对大小相等和数值边界的顺序。
## 覆盖与验证边界

- 横跨主窗口、文件页签、PE 依赖与表格、ELF 展示、Markdown 编辑及 WebView2 预览、文件摘要、CRC、Base64、共享后台队列与取消。按热点调用链评审，不是逐文件业务复审。对照同目录已有标题并复核 07、08 新增项；未将已报告的取消竞态、解析预算或展示错误另列。
- PERF-02、05 在仓库外独立临时目录测量最小 WPF 路径；其余为静态调用链与条件计数。未实测整机峰值、物理磁盘吞吐、真实 WebView2 导航或完整依赖树；未把仍可达的页签数据推断为永久泄漏。未确认 P1。
- 未改业务及测试，未操作 Git，未跑整套回归或压力测试；不涉及漏洞、攻防及密码分析。
