# PEAnalyzer 代码指标与逻辑审查

## 可维护性门禁

基于项目编译输入、引用和当前配置的编译常量，使用 Roslyn `CodeAnalysisMetricData` 测量 `PEAnalyzer` 整个目录。门禁从编译声明枚举成员并与指标结果比对；存在应测却未测的成员或分数低于门槛时，脚本退出失败。

Debug 和 Release 的测量结果一致：

| 成员 | 达标 / 总数 | 最低可维护性指数（MI） |
| --- | ---: | ---: |
| 方法（含私有方法、构造器和嵌套类型成员） | 567 / 567 | 85 |
| 属性（包括计算属性） | 119 / 119 | 89 |
| 属性访问器 | 186 / 186 | 89 |

字段、类型汇总也会写入 JSON，单独观察；不参与方法/属性门禁。编译器隐式生成而不对应源码声明的符号不计入。

## 逻辑审查

- **资源偏移：** 目录、名称字符串和数据描述符相对资源根寻址，并受声明目录长度、节内可读字节和文件长度约束；实际资源数据从描述符中的 RVA 单独映射。资源查找按类型、名称、语言三层执行，条目和读取字节有上限。
- **版本：** 在 `wLength` 和父块范围内读取 UTF-16 键和值，区分文本字符数和二进制字节数；不让格式错误的兄弟节点覆盖已解析版本。返回一个资源叶子的版本信息，不混合不同叶子的字段。没有 `FileVersion` 时仍保留有效的其他字段。
- **图标：** 组图标按资源 ID、声明字节数匹配，优先同语言，其次中性语言，再取可匹配的其他语言。无可用组图标时回退到独立资源。多图 ICO 每条生成独立的一帧；预检 DIB / PNG 尺寸，WPF 负责实际解码。命名资源仍只做启发式识别，不解析 CLR 托管 `.resources`。
- **证书：** 按文件偏移而不是 RVA 定位证书表，校验条目长度、8 字节对齐和表尾。界面标注「未验签」；存在证书条目不表示 Authenticode 签名有效或受信任。
- **CLR 和其他解析：** CLR 架构显示区分 I386 混合模式与 IL-only，并结合 `Machine` 和 COR 标志；导入、导出、节表和依赖查找继续用合成 PE 和实际文件回归。早期审查见 [Parsers/REVIEW.md](Parsers/REVIEW.md)。

测试验证的是覆盖范围内的行为，不能证明对所有 PE 文件都完全正确。文件查看器会跳过部分不支持、格式不完整或超过上限的数据；依赖定位不是 Windows 加载器模拟，证书显示不做信任验证。

## 复测

Debug 和 Release 均通过 35 项自动回归，项目构建均为 0 警告、0 错误。PE 头描述专项测试也已通过（Release）。

Windows 环境，使用仓库的 .NET 10 SDK。对同一配置串行执行，避免 WPF 编译任务同时写入 `obj`。

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File scripts/Test-PEParserMetrics.ps1 -Configuration Release
powershell -NoProfile -ExecutionPolicy Bypass -File scripts/Test-PEExportAndVersion.ps1 -Configuration Release
powershell -NoProfile -ExecutionPolicy Bypass -File scripts/Test-PEHeaderDescriptions.ps1 -Configuration Release
```

将 `Release` 替换为 `Debug` 可复测 Debug 配置。指标脚本输出完整 JSON 路径；回归脚本用 `PEReader`、`FileVersionInfo`、程序集反射及 WPF 对照，并使用独立合成样本覆盖资源、证书及目录边界。
