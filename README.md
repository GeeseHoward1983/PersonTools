# PersonalTools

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
