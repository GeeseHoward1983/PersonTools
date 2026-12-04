# PersonalTools

## 全工程可维护性与逻辑回归

在 Windows 上使用 .NET 10 SDK，从仓库根目录运行：

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File scripts/Test-ProjectMetrics.ps1
powershell -NoProfile -ExecutionPolicy Bypass -File scripts/Test-ProjectMetrics.ps1 -Configuration Debug
powershell -NoProfile -ExecutionPolicy Bypass -File scripts/Test-UiWorkflows.ps1
```

全工程脚本构建 `PersonalTools.csproj`，用项目引用的 Roslyn/.NET Code Metrics 检查源代码中的接口、类型及成员，包括所有访问级别的字段、构造函数、方法、属性、索引器、事件和显式访问器。指标缺失或低于 85 均会使脚本失败。JSON 报告记录文件、行号、访问级别、可维护性、圈复杂度和有效行数；可用 `-ReportPath` 指定写入位置。

统计以应用源码中的显式声明为准，不将测试夹具、编译器合成成员和纯生成代码当作手写成员。WPF 自动生成的分部代码仍参与语义编译；含自动生成成员的类型聚合原分保留在报告中（`Enforced: false`），其手写成员仍逐项执行 85 分门槛。该聚合分不能与仅含手写成员的类型分数直接比较。

UI 回归覆盖异步结果过期、重复请求、文件页签复用与关闭、Base64 文本/二进制判断及预览文件隔离。`scripts/` 另有错误码、PE/ELF、Markdown 转 Word 和 Word 域更新检查。Word 自动化默认为替身测试；安装桌面版 Word 后可运行 `scripts/Test-WordFieldUpdater.ps1 -WithWord` 补充实机验证。WebView2 的完整交互仍需启动应用验证；Mach-O 页签当前是占位功能。可维护性达标不等于逻辑正确性的证明。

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
```

指标脚本检查 `PEAnalyzer/` 中所有显式声明的类型及成员（含各访问级别的字段、方法、属性和访问器）；默认阈值是 85，缺失指标或未达到阈值时会失败，并打印逐项 JSON 报告的路径。回归测试使用实际 DLL 和合成样本，对照 `PEReader`、`FileVersionInfo` 和反射，并验证目录边界及部分 WPF 显示行为。

解析器分析 PE 文件的静态结构，不模拟 Windows 加载器，也不验证 Authenticode 签名或信任链。通过这些测试不表示支持全部 PE 变体或覆盖所有畸形输入。
