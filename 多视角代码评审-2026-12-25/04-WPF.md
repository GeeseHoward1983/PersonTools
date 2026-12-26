# WPF 生命周期与跨模块交互评审 · 2026-12-25

范围：当前工作区全量代码，不按 Git 历史筛选。覆盖 App、MainWindow、UserControls 全部控件与公共基础类、关联 XAML、Utils/BackgroundWork、AnalysisBudget 及 STA 测试。重点检查生命周期、交互、异步竞态、取消与跨控件一致性；不独立评价解析器和业务内核，不涉及攻防、漏洞挖掘或密码分析。

## 发现

### UI-01 [P2] Base64 取消只拦截回显，旧任务仍可在新任务之后覆盖目标

- 位置：`UserControls/Base64EncoderDecoderControl.xaml.cs:71-81,96-114,120-144`、`UserControls/LatestOperation.cs:26-35,87-93`、`Utils/Base64FileTransfer.cs:15-19`、`MarkdownToWord/AtomicOutput.cs:37-41,54`。
- 触发：将 A 转换到 T；在最后一块已处理、输出流还在关闭或刷盘时取消，或另选 B 再次输出到 T。让 A 的关闭慢于 B 的提交（慢盘可放大窗口）。
- 证据及后果：最后一次取消检查在 `Run` 内，早于两层 `using` 退出；随后 `AtomicOutput` 无条件 `File.Move(..., overwrite: true)`。替换请求只取消令牌、抑制旧回调，不等待旧任务退出。即便界面已报告 B 完成，仍可能得到 A 的内容。单次原子替换不保证多次提交的顺序。
- 判定：静态时序分析；窗口限于最后一次检查之后，不是说块间取消无效。
- 修复与验证：给文件任务单独的提交协议，串行化“作废/确认当前任务并提交”，或取消后等旧任务完全退出才准启动下一次；已提交时如实显示完成。用屏障让 A 停在关流后、移动前，分别取消及换 B，验证旧任务不再替换 T、最终字节与 UI 一致且无临时文件残留。

### UI-02 [P2] 主窗口关闭未协调正在写文件的后台任务

- 位置：`MainWindow/MainWindow.xaml.cs:17-26`、`App.xaml:1-6`、`App.xaml.cs:17-21`、`UserControls/MarkdownToWordControl.Export.cs:18-22,48-60`、`UserControls/MarkdownToWordControl.Pdf.cs:22-44`、`UserControls/Base64EncoderDecoderControl.xaml.cs:71-81,120-127`、`MarkdownToWord/AtomicOutput.cs:16-26,29-55`。
- 触发：用已保存的 Markdown 启动较慢的 Word/PDF 导出，或开始大文件 Base64 转换；在临时文件已创建、尚未发布时关闭唯一窗口（也可切到分析器选“退出”）。
- 证据及后果：关闭只检查编辑器脏标记，`exports.IsRunning` 只防重复导出，文件转换也未向窗口登记。退出仅注销异常事件；后台写入没有等待期，PDF 还依赖宿主窗口。进程先退出时目标未更新，临时文件清理也没有保证。不是已提交目标必然损坏。
- 判定：静态生命周期分析，未实际中断进程。
- 修复与验证：窗口统一登记写任务；首次关闭先取消本次关闭，询问等待或请求取消，异步等到提交或清理完再关闭，避免同步阻塞 Dispatcher。分三类任务在写入中途请求关闭，检查关闭顺序、旧目标、新目标及临时文件，覆盖脏文档取消退出。

### UI-03 [P2] Markdown 异步打开期间导出可把新文档写到旧文档的默认目标

- 位置：`UserControls/MarkdownToWordControl.xaml.cs:77-105,146-150`、`UserControls/MarkdownToWordControl.Export.cs:20-35,48-51`、`UserControls/MarkdownToWordControl.Pdf.cs:15-22,39-40`、`UserControls/UiOperation.cs:81-84`。
- 触发：当前为 A，打开读取较慢的 B，趁 A 仍显示点击导出 Word；在保存对话框停留，待 B 的 Dispatcher 回调执行后确认默认的 A.docx。PDF 同理。
- 证据及后果：导出对话框按 A 生成目录和文件名，模态对话框仍允许 Dispatcher 处理完成回调。导出既不像保存那样作废 `loads`，也不检查文档版本；确认后才读取 `Editor.Text` 和 `BaseDirectory`，此时正文及相对图片目录均可来自 B。`exports` 仅互斥两种导出。
- 判定：静态时序分析，未操作系统对话框。
- 修复与验证：打开期间禁用导出，或在弹框前一次性捕获文档版本、目录、正文和设置，确认后检测版本变化并提示重选。STA 用可控文件选择回调，在选址中间完成 B，断言不存在 A 默认路径配 B 内容的请求。

### UI-04 [P2] 队列暂满会把 PE 依赖节点永久标成解析失败

- 位置：`Utils/BackgroundWork.cs:9-17`、`UserControls/LatestOperation.cs:87-93,99-102`、`UserControls/DependencyNode.cs:48-59,70-99,116-119`、`UserControls/PEAnalyzerControl.xaml.cs:116-137`。
- 触发：多个耗时依赖展开占满 32 个在途名额后，展开另一个有效节点；等队列空闲再双击该节点。
- 证据及后果：调度拒绝产生“请稍后重试”的 `IOException`，未读文件即走 `LoadFailed`，错误仅写日志，界面却标成解析失败、清空子项并置 `IsLoaded`。`loadTask ??=` 永久复用已完成的失败任务，双击也不能重试，只能重载整个文件重建树。
- 判定：静态，包含队列满时同步完成的路径。
- 修复与验证：区分调度拒绝与内容错误，保留可重试入口，仅缓存成功或在途任务，注意同步完成时的赋值顺序。用屏障占住 4 个工作线程并排队 28 项，确认第 33 项提示繁忙，释放后同一节点可重试成功，连续展开仍合并请求。

### UI-05 [P2] 哈希切换同名文件时旧摘要仍像本次结果，取消后也不标记

- 位置：`UserControls/HashComputeControl.xaml.cs:123-130,148,155-158,177-210`、`UserControls/HashComputeControl.xaml:47-52,95-102`。
- 触发：先拖入甲目录的 `data.bin` 等待完成，再拖入乙目录同名但内容不同的大文件；计算中查看结果，然后点“取消文件计算”。
- 证据及后果：开始时只作废 SHA3 结果，六行 `FileResult` 和 `FileDropHint` 仅成功才替换；取消只作废 `drops`。路径又被缩成文件名，前后均显示“已加载文件: data.bin”和甲的摘要，无法分辨乙仍在算、已取消还是完成，容易拿错摘要。不是旧请求越过令牌检查回写。
- 判定：静态。修复与验证：记录完整路径与当前请求状态，开始即隐藏旧文件结果或明确标作上一次成功，取消/失败显示对应状态，保留独立文本结果。STA 阻塞乙的读入，分别验证等待、取消、失败和成功的提示与六行来源。

### UI-06 [P3] 双击无法加载的 PE 依赖会清空两个功能页签的标题

- 位置：`UserControls/PEAnalyzerControl.xaml:81,125,140`、`UserControls/PEAnalyzerControl.xaml.cs:123-148,160,174-184`、`UserControls/DependencyNode.cs:29,49,126-135`。
- 触发：在“依赖和函数”中双击标为“未找到”或“循环依赖”的节点。
- 证据及后果：终端节点不读取文件，`EnsureLoadedAsync` 直接完成，`Info` 为 null。`ShowFunctions(null)` 清空行时也把 `ExportTab.Header`、`ManagedTab.Header` 设为 null，取代 XAML 的“原生导出”和“CLR 公开类型”；导入区却有默认标题。直至重新双击有效节点，两个空白标签无法区分。
- 判定：静态。修复与验证：为空值保留两个默认标题，另示不可加载原因。STA 依次选择正常、缺失、循环、正常节点，断言标题始终可辨，空态无旧行且可恢复。

### UI-07 [P3] 分析器首次打开不可达路径时静默跳过且清掉历史提示

- 位置：`UserControls/FileTabHostControl.xaml.cs:34-47,65-87,108-118`、`UserControls/FileTabHostControl.xaml:45-47`。
- 触发：批量拖入一个有效文件和一个在拖动期间被移走的文件，后者此前没有页签，且页签未满。
- 证据及后果：批次先清空失败栏；新路径若 `File.Exists` 为假不会建页，也不会进入初次失败回调或跳过计数。用户无法知道缺了哪项。该检查还在 Dispatcher 上同步访问路径。
- 判定：静态。修复与验证：让后台打开结果统一进入初次失败流程，或显式记录无法访问的路径。STA 混合有效、已删除路径并断言成功页及失败栏各一项，同时验证重载失败仍隐藏旧结果。

## 边界与测试

- 复核入口、页签与拖放、PE 依赖树、ELF 各展示子控件、错误码、哈希/CRC、Base64/URL、AES/RSA 界面交互、Markdown 编辑/预览/导出及共享调度和预算。Mach-O 明示待实现，不当作回归。未将普通换页等同退出，也未将令牌失效等同于停止所有同步工作。
- 静态审阅 `scripts/fixtures/UiWorkflowRegression.cs.txt:14-30,34-136,156-253,255-349,351-506`。已有过期回调、互斥、页签关闭、依赖深度、队列和预算、转换及显示等检查；取消回调断言不覆盖真实文件提交顺序，节点深度断言不覆盖双击后的标题。建议优先补 UI-01 至 UI-03 的受控时序用例。
- 本次只读代码及测试脚本，未运行 STA、构建或全套验证；各条验证步骤为建议，非实测结果。未改源码、测试或操作 Git 状态。
