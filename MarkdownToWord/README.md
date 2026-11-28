# Markdown 转 Word：复查方法

在仓库根目录使用 Windows 和 .NET 10 SDK 执行：

```powershell
.\scripts\Test-MarkdownToWord.ps1 -Configuration Release
```

脚本构建主项目，使用 Roslyn `CodeAnalysisMetricData` 计算 `MarkdownToWord` 下的方法（含构造函数）、属性和事件的可维护性指数（MI）。任一被测成员低于 **85**，脚本即失败。运行结束会打印逐成员 `metrics.json` 的路径；该阈值不应用于整个程序集或命名空间的聚合分数。

同一脚本还运行不依赖 Office 的回归测试，包括 Open XML 结构验证，以及对导出文本、代码制表符、本地图片与题注、合并单元格、目录和正文分节、设置迁移、写入失败保留原文件的断言。

如已安装桌面版 Microsoft Word，可额外运行：

```powershell
.\scripts\Test-WordFieldUpdater.ps1 -Configuration Release -WithWord
```

这会验证 Word 自动化更新域、长路径、只读文件和并发替换。Open XML 结构验证不等同于在不同 Word 版本中验证每一种排版。导出也不是预览的逐像素复制：例如原始 HTML 不写入 DOCX，远程或不可读的图片显示为占位文字。
