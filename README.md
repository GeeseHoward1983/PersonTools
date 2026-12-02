# PersonalTools

## Utils 可维护性与回归检查

在 Windows 上使用 .NET 10 SDK，从仓库根目录运行：

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File scripts/Test-Utils.ps1
```

脚本用项目引用的 Roslyn/.NET Code Metrics 实现生成逐项 JSON 报告，并在 `Utils/` 中的类型、字段、方法（不限访问级别）、属性或访问器低于 85 分时失败。报告路径打印在输出中。默认检查 Release 并运行回归测试，可传入 `-Configuration Debug` 或 `-MetricsOnly`。

回归测试覆盖 AES 标准向量、RSA 互操作和并行调用、CRC 与 SHA 校验值，以及编码、文件名、语言和日志边界。代码指标不衡量逻辑正确性；脚本也不自动操作 WPF 拖放或模态对话框。
