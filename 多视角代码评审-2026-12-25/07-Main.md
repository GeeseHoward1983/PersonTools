# 主评审 · 跨模块契约、验证与复核

范围：工作区 `e234d8a`，跨模块 UI 状态、可维护性与实际行为，对照回归与正常用户输入。下文按发现顺序记录主评审独立发现；子评审原文另存。
## 独立发现

### MAIN-01 [P2] 正文缩进接受无法保存的数值，导致整份样式设置不再持久化

- 位置：`UserControls/MarkdownToWordControl.xaml:46-57`、`UserControls/MarkdownToWordControl.xaml.cs:258-261`、`MarkdownToWord/Models/ContentStyleRow.cs:57-63`、`MarkdownToWord/Models/DocxStyleSettingsStore.cs:40-46,64-87,91-100`、`MarkdownToWord/Docx/OoxmlStyleHelper.cs:34-40`。
- 复现：在正文首行缩进输入 `1e999` 或 `NaN`，提交后改变字体或目录选项，再启动应用。界面没有验证提示，但此次以及后续选项不能保存，直到改正该值。普通的 `128` 也会显示、保存为 128，实际只导出 99 字。
- 证据（主评审 STA 探针）：复用真实 `StyleGrid` 最后一列的 `Binding` 绑定到默认 Body 行，在临时目录调用原序列化函数和 OOXML 生成函数；`2` → `firstLineChars=200`，`-1` → 无缩进，`128` → `9900`。`1e999`、`NaN` 的绑定均无错误，模型分别得到正无穷和非数，生成缩进为空，序列化整份设置抛 `ArgumentException`。存储层捕获后只日志记录，后续保存仍会带上这个值；未更改用户配置。
- 建议与验证：在提交编辑时约束为有限且在 0–99 内的数，越界时明确提示并保留上一个有效值；读取旧配置也统一归一化。覆盖负数、小数、上限、超大指数、NaN 和保存后重开，核对界面、JSON 与 DOCX 三方一致。

### MAIN-02 [P3] 批量打开时失败占位消耗全部名额，后续有效文件被跳过且不补位

- 位置：`UserControls/FileTabHostControl.xaml.cs:42-75,89-96,109-118,133-153`、`UserControls/AnalysisView.cs:12-22,43-47`。
- 触发与影响：还剩一个槽位时，同时选中普通文本及有效程序集，文本先进入队列且随后失败。有效文件被当成超限跳过，失败占位却很快撤回；用户须自行识别哪些有效项需要再开。与 UI-07 的路径不存在不同，这里所有文件均存在，且会提示跳过的数量。
- STA 实测：对空宿主使用真实 `OpenBatch.Visit` 依序放入 8 个普通文本和项目 DLL；暂不分派回调时 `tabs=8, skipped=1`，随后分派到任务结束为 `tabs=0, failures=8`。唯一有效的第九项单独打开为一页且显示加载成功。为避免弹框，探针不调用批末的 `ReportSkipped`；该函数只提示，不会补位。
- 建议与验证：区分正在解析和成功占用的槽位，有限排队；有首次失败时按原顺序补位。若产品明确限定每批只尝试前八条，则应列出被跳过的具体路径并提供重试。覆盖 7 页 + 失败项 + 成功项、全成功 9 项及已打开路径重载，仍保持每种分析器最多 8 页。

## 独立复核记录（不另计数）

- MD-01：调用真实 Markdown 控件的 `ReadMarkdown`、`SaveMarkdown`，临时文件初值 `v1`、外部同长度更新为 `v2`。本地有编辑时磁盘变为 `v3`；更严重的是本地**未编辑**直接保存也会把磁盘改回 `v1`。两次返回 `true`，`IsDirty` 均为 `false`。确认 P1，不能仅靠保存前检查编辑器是否脏来解决版本冲突。
- MD-03：通过 `Editor.Text` 设置 `A` + U+0085 + `B`，普通保存成功，磁盘为 `41 C2 85 42`。结合子评审的重新打开失败实测，已覆盖界面输入至文件读回。
- PE-05 与 UI-06：给控件的 `ShowFunctions` 传不可加载依赖产生的空结果，`ExportTab.Header` 和 `ManagedTab.Header` 均变为空。按同一原因合并，保留两份不同的优先级意见。
- UI-07：对已有八条失败说明的宿主提交不存在的 `removed.txt`，实测仍是零页签，失败栏长度从非零变为 0，没有该路径。
- ENG-01：运行 `powershell -NoProfile -ExecutionPolicy Bypass -File scripts/Test-PEExportAndVersion.ps1 -Configuration Release -SamplePath bin/Release/net10.0-windows7.0/PersonalTools.dll`，返回 1，**35/37**。导出名称/RVA 及 WPF 展示两个用例都报 `Unmapped RVA 0`，版本字符串用例通过。与默认样本 37/37 的结果不矛盾，失败点在预期值计算，而不是两个独立应用缺陷。

