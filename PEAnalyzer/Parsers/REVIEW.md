# PE 解析器审查与验证

> 本文记录早期 Parsers 子目录审查；当前全目录、全方法与属性门禁见 [PEAnalyzer 审查](../REVIEW.md)。

## .NET 可维护性指标

用项目的源文件、项目引用和实际编译常量，通过 Roslyn `CodeAnalysisMetricData` 计算 MI（Maintainability Index）。门槛适用于 `Parsers` 中可从其他类型调用的 `public` / `internal` 方法、属性和构造器，也覆盖 `PEParser` 主流程及其嵌套类型中的方法（含私有方法）。Debug 和 Release 均为 **33/33 个可调用接口、12/12 个主流程方法达标，最低 85**。其他私有实现和类型汇总仍写入 JSON，但不参与门槛检查。

| 入口 | 重构后的 MI |
| --- | ---: |
| `PEParser.ParsePEFile` | 85 |
| `DependencyResolver.Resolve` | 89 |
| `PEExportParser.ParseExportTable` | 89 |
| `PEImportParser.ParseImportTable` | 91 |
| `PEParserCLR.ParseCLRHeaderInfo` | 91 |
| `PEHeaderParser.ParseHeaders` | 91 |

重构前 104 个方法中有 64 个低于 85。`PEParser.ParseImage` 从 72 提升到 90：只负责把头部解析结果交给目录解析流程。`ParseDirectory` 从 79 提升到 85：目录调用与异常处理策略分开，已知文件和格式错误记录后跳过，非预期异常保留原始堆栈重新抛出。`PEParser` 类型汇总由 79 提升到 87。其他解析器仍可能有低于 85 的私有方法或类型汇总。

## 逻辑审查

- **PE 头与 RVA：** 先验证可选头范围、魔数和 PE32/PE32+ 最小长度；数据目录不跨声明的头尾，节表从声明的可选头末尾开始。导入、导出和 CLR 使用统一映射，只读头部或节内实际存在的文件字节，不把文件尾部附加数据当成节内容。
- **导入：** 修复延迟导入描述符的读循环及 IAT/INT 字段错位。标准导入保留名称 Hint 和序号；没有 ILT 的未绑定映像才回退到 IAT。延迟导入按描述符标志区分 RVA 和旧式 VA。描述符受数据目录限制；thunk 按 PE32/PE32+ 宽度分批读取，且受节边界和条目上限限制。
- **导出：** 同一序号的多个名称分别保留，跳过空 EAT 槽；转发字符串必须在声明的导出目录和文件范围内终止。
- **CLR：** 不再手工计算 TypeDef 行偏移。按 CLR 头声明的元数据范围调用 `MetadataReader`；检查嵌套类型的外层可见性，并保留 `外层+内层` 完整名称。元数据损坏时仍可以显示已读取的 CLR 头。
- **依赖查找：** 只接受裸文件名；查找候选文件但不加载 DLL。结果是本机目录查找提示，不等同于 Windows 加载器的实际结果（例如 API Set、SxS 和进程已加载模块）。

这是静态查看器，不是 PE/CLR 格式合规验证器。损坏、不被支持或超过上限的数据可被跳过；当前上限包括 64 MiB CLR 元数据、1024 字节导入/导出名称和 500,000 条导入函数。测试提供覆盖范围内的证据，不证明对所有 PE 样本都完全正确。资源和证书解析器不在这次代码审查范围内，但纳入了回归验证。

## 复测

在 Windows 上运行（需要仓库使用的 .NET 10 SDK）；回归脚本包含 WPF 自动检查。

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File scripts/Test-PEParserMetrics.ps1 -Configuration Release
powershell -NoProfile -ExecutionPolicy Bypass -File scripts/Test-PEExportAndVersion.ps1 -Configuration Release
```

指标脚本输出接口分数及完整 JSON 路径。回归脚本默认使用本地样本，未找到时用系统 `kernel32.dll`；也可通过 `-SamplePath` 指定样本。测试还用合成 PE 验证 PE32/PE32+、延迟导入、别名和边界，用 `PEReader` 和程序集反射对照实际文件。主流程回归还检查了可选目录失败后继续执行，以及非预期异常原样传播。
