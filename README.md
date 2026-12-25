# PersonalTools

Windows 上的 .NET 10 WPF 工具集。实际入口与限制见[设计文档](设计文档.md)。Mach-O 页签当前为占位。

## 构建与统一回归

在仓库根目录使用 Windows PowerShell 或 PowerShell 7。SDK 策略见 [global.json](global.json)：最低版本以文件中的 `sdk.version` 为准，`latestFeature` 在 10.0 内选择符合要求的已安装正式版。首次还原需要访问 NuGet 或已备好依赖缓存。

```powershell
# 默认 Release，构建后运行指标、解析器、WPF、工具、文档及 Word 替身测试
powershell -NoProfile -ExecutionPolicy Bypass -File scripts/Test-All.ps1
# 以下为可选实机项，也可同时指定 -WithWebView 和 -WithWord
powershell -NoProfile -ExecutionPolicy Bypass -File scripts/Test-All.ps1 -WithWebView
powershell -NoProfile -ExecutionPolicy Bypass -File scripts/Test-All.ps1 -WithWord
```

[Windows CI](.github/workflows/windows.yml) 在 push 和 pull request 时跑默认组。`-Configuration Debug` 切换配置。脚本在系统临时目录中创建独立测试项目，成功后将指标 JSON 留在临时目录并清理本次项目；失败或加 `-KeepArtifacts` 时保留项目，路径见日志。单独运行脚本也可设置 `PERSONTOOLS_KEEP_RUNNERS=1`。不需要从 `obj/` 执行脚本。

## Markdown 预览与导出

在「Markdown 转 Word / PDF」页打开或拖入 `.md`，也可直接编辑左侧内容。右侧实时预览；点击「导出 PDF」将当前内容保存为 A4 PDF，无需安装 Word。预览与 PDF 共用渲染样式，文字、背景和高亮颜色均保留。相对图片路径以已打开或已保存的 Markdown 文件所在目录为准。Word 的样式与目录选项只影响 Word 导出。

- 打开、拖入替换或退出前会询问如何处理未保存编辑。默认严格读取 UTF-8 或带 BOM 的 Unicode 文件；旧中文文档可勾选「按 GB18030 打开无 BOM 文件」后重试。普通保存沿用打开时的编码及 BOM；「另存为 UTF-8」明确转换为无 BOM 的 UTF-8。读取/保存上限为 8 MiB。含二进制控制字符的文件会被拒绝；其他扩展名的文本请另存为 `.md` 或 `.markdown`，不会直接覆盖原文件。
- 预览和 PDF 需要 WebView2，限制为 200 万字符。两者不请求远程图片；请把图片放在文档目录或子目录内，以相对路径引用。拒绝绝对路径、网络路径、越界和经过重解析点的路径。预览和 PDF 只提供单张不超过 8 MiB 的 PNG、JPEG、GIF、BMP。
- DOCX 使用独立的排版与图片处理规则，不保证和预览逐页相同。表格网格或嵌套超限会中止导出，保留已有目标。默认保留标题原文。「去除手写章节编号」只处理 Word 自动编号的标题，不改封面、四位年份或源文档。首行缩进仅正文可调。默认不调用 Word；如需自动刷新域，可在安装桌面版 Word 后勾选。未刷新时可在 Word 中按 Ctrl+A、F9。

围栏代码块可在开头标注语言（例如 `python`、`c`、`asm`、`csharp`、`js`、`bash`、`json`）。预览、PDF 和 DOCX 使用相同的离线语法规则和配色；Python 的 `add(...)` 等函数调用也会着色。未标注或无法识别的语言按纯代码显示，不猜测语言。

Markdown 没有标准颜色语法，本页支持以下行内写法；普通 HTML 和自定义脚本不会执行。DOCX 也保留这些标记的常用文字色和背景色（如命名色、十六进制、RGB 和 HSL）。Word 的颜色字段使用 RGB；透明色按背景进行近似合成，不支持的 CSS 颜色不会写入 Word。

```markdown
<span style="color: #2153a5; background-color: rgb(255, 238, 170)">带颜色的 **Markdown**</span>
<font color="red">红色文字</font>，<mark>高亮文字</mark>
```

在已安装 WebView2 运行时的 Windows 桌面上，可运行实机回归，检查预览颜色和 PDF 渲染结果：

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File scripts/Test-MarkdownToPdf.ps1
```

## 二进制分析与字节工具

- PE、ELF 按路径复用页签，每种最多 8 个，单文件上限 128 MiB。首次解析失败会撤回该页并显示路径和原因，重新加载失败会隐藏旧快照。PE 目录标注完整性；名称导入显示 Hint，序号导入显示 Ordinal，原生导出与 CLR 公开类型分列。依赖仅是静态候选，不能视作系统实际加载结果。
- 展开到文本框的文件和导入的 PEM 限制为 128 KiB；超过限制时 AES/RSA 不载入，不截取前缀计算。大文件的 Base64 编解码请用文件转换按钮，可取消，输出文件须与源文件不同。哈希区分别展示文本与文件结果。大文件按流计算六种摘要，不展开为 SHA3 输入，可点击「取消文件计算」。CRC 拖放后直接按所选算法计算完整文件，修改输入、清空或再拖入可取消旧任务。
- AES 默认 **GCM v1**，Hex 内容依次为 `01 | 随机 nonce (12 字节) | 密文 | 标签 (16 字节)`，版本字节也参与认证。旧密文请明确选择原有 CBC、ECB 或 CFB128 和对应参数；这些兼容模式**不验证完整性**。AES/RSA 解密遇到非 UTF-8 或不可见控制字节会显示 Hex。
- RSA 生成选项为 2048（默认）、3072 和 4096 位。导入时请区分公钥与私钥。OAEP-SHA256 单次明文上限为实际密钥模数字节数减 66，例如 2048 位密钥可加密 190 字节。文本按 UTF-8 编码计数，Hex 按解析后的字节计数。

## 全工程可维护性与逻辑回归

在 Windows 上使用 .NET 10 SDK，从仓库根目录运行：

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File scripts/Test-ProjectMetrics.ps1
powershell -NoProfile -ExecutionPolicy Bypass -File scripts/Test-ProjectMetrics.ps1 -Configuration Debug
powershell -NoProfile -ExecutionPolicy Bypass -File scripts/Test-UiWorkflows.ps1
```

全工程脚本构建 `PersonalTools.csproj`，用项目引用的 Roslyn/.NET Code Metrics 检查源代码中的接口、类型及成员，包括所有访问级别的字段、构造函数、方法、属性、索引器、事件和显式访问器。指标缺失或低于 85 均会使脚本失败。JSON 报告记录文件、行号、访问级别、可维护性、圈复杂度和有效行数；可用 `-ReportPath` 指定写入位置。

统计以应用源码中的显式声明为准，不将测试夹具、编译器合成成员和纯生成代码当作手写成员。WPF 自动生成的分部代码仍参与语义编译；含自动生成成员的类型聚合原分保留在报告中（`Enforced: false`），其手写成员仍逐项执行 85 分门槛。该聚合分不能与仅含手写成员的类型分数直接比较。

UI 回归覆盖异步结果过期、重复请求、文件页签复用与关闭、Base64 文本/二进制判断及内存预览隔离、编辑中换源、队列上限与数字排序。`scripts/` 另有错误码、PE/ELF、Markdown 转 Word 和 Word 域更新检查。Word 自动化默认为替身测试；安装桌面版 Word 后可运行 `scripts/Test-WordFieldUpdater.ps1 -WithWord` 补充实机验证。Markdown 的预览和 PDF 颜色有单独实机回归。可维护性达标不等于逻辑正确性的证明。

## Utils 可维护性与回归检查

在 Windows 上使用 .NET 10 SDK，从仓库根目录运行：

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File scripts/Test-Utils.ps1
```

脚本用项目引用的 Roslyn/.NET Code Metrics 实现生成逐项 JSON 报告，并在 `Utils/` 中的类型、字段、方法（不限访问级别）、属性或访问器低于 85 分时失败。报告路径打印在输出中。默认检查 Release 并运行回归测试，可传入 `-Configuration Debug` 或 `-MetricsOnly`。

回归测试覆盖 AES 标准向量、RSA 互操作和并行调用、CRC 与 SHA 校验值，以及编码、文件名、语言和日志边界。代码指标不衡量逻辑正确性；脚本也不自动操作 WPF 拖放或模态对话框。

## PEAnalyzer 可维护性与回归检查

在 Windows 上使用 .NET 10 SDK，从仓库根目录运行：

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File scripts/Test-PEParserMetrics.ps1
powershell -NoProfile -ExecutionPolicy Bypass -File scripts/Test-PEExportAndVersion.ps1 -Configuration Release
powershell -NoProfile -ExecutionPolicy Bypass -File scripts/Test-PEHeaderDescriptions.ps1
powershell -NoProfile -ExecutionPolicy Bypass -File scripts/Test-ELFUIHelper.ps1 -Configuration Release
```

指标脚本检查 `PEAnalyzer/` 中所有显式声明的类型及成员（含各访问级别的字段、方法、属性和访问器）；默认阈值是 85，缺失指标或未达到阈值时会失败，并打印逐项 JSON 报告的路径。回归测试默认使用合成样本与本次构建的程序集，指定 `-SamplePath <文件路径>` 可补测本机 DLL，对照 `PEReader`、`FileVersionInfo` 和反射，并验证目录边界及部分 WPF 显示行为。

解析器分析 PE 文件的静态结构，不模拟 Windows 加载器，也不验证 Authenticode 签名或信任链。通过这些测试不表示支持全部 PE 变体或覆盖所有畸形输入。
