# Markdown 文档保真度、编辑保存与导出可靠性审查

日期：2026-12-25。范围：当前工作区全量（不以 Git 差异为限），覆盖 MarkdownToWord/ 全部、Docx、Word 域更新、WebView2、UserControls/Markdown* 和相关测试。关注正常工作流的功能正确性，不做安全攻防或密码分析。

## 发现

### MD-01 [P1] 普通保存会静默覆盖打开后由其他编辑器写入的版本

- 位置：`UserControls/MarkdownToWordControl.xaml.cs:97-100,143-155,167-168,187-196`，`MarkdownToWord/MarkdownTextFile.cs:21-29,60-70`，`MarkdownToWord/AtomicOutput.cs:37-41,54`。
- 触发与实际/预期：在本页打开 A.md，另一编辑器或同步工具将 A 更新为 B 并释放文件，本页基于 A 编辑成 C，点「保存」或退出时选择保存。B 被 C 无提示替换，页面清除未保存标志；应提示磁盘版本已变，允许取消、另存或明确覆盖。
- 静态证据与影响：载入只接收路径、编码及编辑文本基线；普通保存仅校验扩展名、大小，直接走 `File.Move(..., overwrite: true)`。原子替换能防止写到一半，不能防止丢失另一份已成功保存的修改；此处不经过另存对话框。
- 修复与验证：载入及成功保存时记录实际字节版本，直接覆盖前检查目标是否变化或消失，冲突时保留脏态并阻止退出。用临时文件分别验证同长度外部修改、删除、正常连续保存及取消冲突对话框，检查磁盘内容与脏态。

### MD-02 [P2] 单独一行 HTML 标签会连带吞掉后续 DOCX 正文

- 位置：`MarkdownToWord/MarkdownService.cs:15-25,40-52`，`MarkdownToWord/Docx/DocxBlockRenderer.cs:44-53,72-81`。
- 触发与实际/预期：以 `A\n\n<br>\n下面的正文\n\nB` 为输入（`\n` 表示换行），预览保留「下面的正文」，Word 导出成功但只剩 A、B。即使不渲染 HTML，也不应丢失用户在标签后单独写的文本。
- 实测证据与影响：隔离调用当前 `MarkdownService.Parse` 得到 `ParagraphBlock, HtmlBlock, ParagraphBlock`，写包后读回段落确为 A、B；`<div>重要内容</div>\n正文\n\n结尾` 也只剩「结尾」。预览禁用 HTML 解析，DOCX 却将标签及至下一空行的文本合并为块，分派时整块舍弃。问题是遗漏文字，并非要求执行 HTML。
- 修复与验证：让 DOCX 采用相同的普通 HTML 字面化策略并保留颜色专用解析器，或至少对该块做可见文本回退。对上述两例及颜色标签夹普通段落同时断言预览文本和 DOCX `w:t`。

### MD-03 [P2] 保存允许写入本编辑器随后拒绝打开的控制字符

- 位置：`MarkdownToWord/MarkdownTextFile.cs:45-51,60-79`，`UserControls/MarkdownToWordControl.xaml.cs:167-168,187-196`。
- 触发与实际/预期：从旧系统文本粘贴含 U+0085（NEL，下一行）的片段后保存。现有文件被替换、状态变为已保存，再打开却按非文本拒绝；应在覆盖前拒绝并保留未保存状态，或明确定义允许的换行并保证可读回。
- 实测证据与影响：在临时目录用默认编码保存 `A\u0085B` 成功，随后对同一路径调用 `MarkdownTextFile.Read(path, false)` 得到「检测到非文本内容，无法作为 Markdown 编辑。」读路径调用 `RequireText`，写路径只检查扩展名和字节数。与已覆盖的非法文件读取拦截不同，这是由应用自身写出的不可回读文件。
- 修复与验证：读写共用文本约束，在 `AtomicOutput.Write` 前校验；增加含 NEL、垂直制表符及合法制表换行的保存/重开用例，拒绝时断言原字节不变。

### MD-04 [P2] 预览中的页内目录和脚注链接被解析到图片目录

- 位置：`MarkdownToWord/MarkdownPreviewPage.cs:12-25`，`MarkdownToWord/MarkdownService.cs:65-72,101-102`，`MarkdownToWord/MarkdownWebHost.cs:64-66`。
- 触发与实际/预期：输入 `[text](#x)\n\n# x` 点击预览链接，目标被导航过滤器取消；预期在当前页面跳至标题。Markdig 生成的脚注引用和返回链接也使用片段地址。
- 实测证据与原因：临时程序取得实际快照，正文中存在 `href="#x"` 和 `id="x"`，按 HTML 的 `base` 合成后却是 `/assets/#x`，调用 `CanNavigate` 返回 false，正文实际在 `/index.html`。为图片设置的全局基址也改变了锚点指向；此处验证的是快照与路由，不是浏览器实点。
- 修复与验证：仅对相对图片补资源前缀，或将本页片段链接绑定到当前页面地址；保持跨页面限制。用长文在 WebView2 实点标题及脚注往返，同时确认相对图片仍可见。

### MD-05 [P2] 带查询串或片段的本地图片预览可读但 DOCX 不嵌入

- 位置：`MarkdownToWord/MarkdownPreviewPage.cs:26-31`，`MarkdownToWord/Docx/DocxImageEmbedder.cs:28-30,48-55,80-83`，`MarkdownToWord/Docx/LocalImagePath.cs:9-18`。
- 触发与实际/预期：现有 `p.png` 使用 `![图](p.png?v=2)` 或 `![图](p.png#chart)` 引用。预览能取图，DOCX 却输出「图片未嵌入」；应解析到同一文件。
- 实测证据与原因：隔离目录放置 1×1 PNG，三个快照资源请求（含无后缀对照）均返回 `image/png`，读回 DOCX 的 `ImageParts` 数分别为 0、0、1。预览取 URI 的 `AbsolutePath`，Word 端直接将整个 URL 解码后当作文件名。
- 修复与验证：在路径解码前分离原始查询串和片段，共用本地资源解析规则；覆盖以上三例以及文件名含转义 `%23` 的对照，比较嵌入字节。

### MD-06 [P3] 图题注把行内公式替换为内部类型占位符

- 位置：`MarkdownToWord/Docx/DocxBlockRenderer.cs:143-146,157-159,175`，`MarkdownToWord/Docx/DocxImageEmbedder.cs:69-78`，`MarkdownToWord/Docx/DocxInlineRenderer.cs:60-73,79-90`。
- 触发与实际/预期：用 `![x $a+b$](p.png)` 导出存在的本地图。图嵌入成功，但自动图题丢失公式，预期像正文一样保留 `$a+b$`，无需转换原生公式。
- 实测证据与原因：隔离读包确认 `ImageParts=1`，题注文字为 `x [未支持的行内内容：MathInline]`。图题的纯文本提取绕过正文 `RenderLeaf` 中的公式处理，走 `PlainText` 默认分支。
- 修复与验证：复用公式源码提取逻辑，对图片 alt 与显式 FigureCaption 都断言编号、分隔符、公式内容存在且没有类型占位符。

### MD-07 [P2] 正文下划线会覆盖标题和表格的独立关闭选项

- 位置：`UserControls/MarkdownToWordControl.xaml:40-45`，`MarkdownToWord/Docx/DocxStyleBuilder.cs:20-40`，`MarkdownToWord/Docx/OoxmlStyleHelper.cs:24-29`，`MarkdownToWord/Docx/DocxInlineRenderer.cs:186-188`，`MarkdownToWord/Docx/DocxTableRenderer.cs:108-116`。
- 触发与实际/预期：仅勾选正文「下划线」，保持标题、表格未勾选，导出包含标题和表格的文档。这些类型仍继承正文下划线，预期各行设置相互独立。
- 静态证据与影响：正文格式同时写入 `docDefaults` 与默认 `Normal`；标题 `basedOn=Normal`，单元格段落也未指定独立样式。未勾选时样式和 run 均省略 `w:u`，表示继承而非 `w:val="none"`，导致未勾选的类别没有任何一层取消下划线。此项与首行缩进修复无关。
- 修复与验证：将正文装饰限定在正文，或在非正文有效样式中显式关闭继承的下划线，保留超链接和插入标记的强调。按正文开/关与标题、表格反向组合验证有效格式，不只判断 run 上是否缺少 `w:u`。

## 覆盖与验证边界

共 7 项：P1 1 项、P2 5 项、P3 1 项。优先保护普通保存的磁盘版本，再处理读写对称与导出内容缺失。

- **编辑与保存**：核对 `UserControls/Markdown*` 的 XAML、打开/拖入、异步失效、脏态、关窗确认、编码与大小、另存、样式和导出快照，追踪到 `MarkdownTextFile`、`AtomicOutput` 与主窗关闭入口。
- **转换与显示**：覆盖 `MarkdownToWord/` 根目录、`Models/`、`SyntaxHighlighting/`、`Docx/`；检查两套解析管道、颜色与代码、标题/封面/目录/分节、列表和脚注、表格合并、图片和题注、链接、样式继承与设置持久化。核对 WebView2 初始化、切页、防抖、资源路由、独立 PDF 页面、导航完成、打印和发布。
- **Word 域与回归**：静态追踪 `WordFieldUpdater.cs`、`WordFieldFile.cs` 的版本核验、STA、故事范围、目录与分页、超时清理、结果提交。对照 `README.md`、`修复验收-2026-12-25.md`、`scripts/MarkdownToWord.Checks/Regression.cs.txt`、`scripts/fixtures/{UiWorkflowRegression,MarkdownPdfRegression}.cs.txt`、Word 域更新替身断言及三个专项脚本入口。已有的失败保原件、离开确认、过期读取、切页刷新、标题编号与正文缩进等修复未重复计入。
- **边界**：仅在系统临时目录以独立 .NET 10 小程序引用当前源码，验证部分输入的 HTML、资源解析、文本回读和 DOCX 包结构。没有启动 Word、驱动 WebView2 窗口或实际打印 PDF；不把静态格式推导当作 Word 实机结果。未执行完整回归，未改业务代码或测试。
