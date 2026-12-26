# 工具与本地化评审（2026-12-25）

范围：当前工作区全量静态评审，不按 Git 历史筛选。检查 Utils/、ConstString/、Hash、CRC、URL、Base64、AES、RSA、ErrorCode 控件及相关枚举和工具夹具。关注普通功能、UI 输入输出、互操作、错误处理及可维护性；加密仅看正常使用、API 调用和兼容性。


### TOOL-01 [P3] SHA3 文件提示在修改输入后仍指向原文件

- 位置：`UserControls/HashComputeControl.xaml.cs:35-45,55-59,102-118,188-210`，`UserControls/HashComputeControl.xaml:95-102`。
- 复现：拖入内容为 `abc` 的小文件，等六行文件结果出现；点 SHA3「清空」，再点「计算SHA3」。也可在不支持 SHA3 的平台拖入同一文件。
- 实际与原因（静态）：清空后输入已空，计算读取当前框而非文件，底部却仍写「已加载文件: …，可在上方选择 SHA3 类型并计算」。`ShowFileHint` 只在发布文件时写入，`NormalMessage` 只按文件大小选择，连整组禁用时也会邀请操作。六行文件结果本身仍有来源，SHA3 旧值也已清除；问题仅是操作提示与当前数据源/能力不符。
- 预期与建议：区分六行文件结果和 SHA3 当前输入。仅在支持且仍显示文件预览时给出该提示，编辑或清空后改为「SHA3 按当前输入计算」。用小文件→清空→手输及模拟不支持状态断言提示与按钮、输入一致。

### TOOL-02 [P2] 哈希框粘贴多行 Hex 后只计算第一行

- 位置：`UserControls/HashComputeControl.xaml:30,71`，`UserControls/HashComputeControl.xaml.cs:77-83,85-98,213-216`，`Utils/ConvertUtils.cs:20-24,74-79`。
- 复现：在六行摘要任一输入或 SHA3 输入选 Hex，粘贴两行 `61 62`、`63 64`，点击计算。
- 实测与原因：在 .NET 10 WPF STA 中对实际模板首行和 SHA3 框分别以 `DataObject` 调用 WPF `_DoPaste`，两次都返回成功，但框中均仅有 `61 62`。两个单行框在解析前截断换行后内容；转换器本可去除换行，实际只会收到 `ab` 对应的字节，给出看似有效的摘要，而非 `abcd` 的摘要。
- 预期与建议：完整接收多行 Hex；设 `AcceptsReturn="True"` 并提供滚动，或在粘贴阶段完整归并 Hex 空白。普通文本应保留换行或明确拒绝多行。用实际粘贴路径覆盖 CRLF、LF，并与 `61626364` 的结果比较，不要只直接赋值 `Text`。

### TOOL-03 [P2] RSA 公私钥框直接粘贴 PEM 只保留头行

- 位置：`UserControls/RsaEncryptionControl.xaml:27-33`，`UserControls/RsaEncryptionControl.xaml.cs:45-61,92-93,116-123,198-202`，`Utils/Crypto/RsaCryptoService.cs:129-133,171-172`。
- 复现：将生成的多行 PEM 公钥复制到另一公钥框，输入短文本点加密；私钥框粘贴再签名同理。
- 实测与原因：用临时生成的 2048 位公钥，在真实公钥框通过 WPF `_DoPaste` 粘贴，425 个字符只留下 30 个字符的 `-----BEGIN RSA PUBLIC KEY-----`。公私钥框均为单行，非空检查通过，`ImportFromPem` 得不到完整块。文件导入和生成直接给 `Text` 赋值，不受该粘贴问题影响。
- 预期与建议：允许多行 PEM 原样粘贴，限制显示高度并支持滚动；以导出→粘贴→短消息加解密、签名验签验证两种框，覆盖 LF/CRLF 和文件导入对照。

### TOOL-04 [P3] 窄窗口下 SHA3-512 结果末尾被裁切

- 位置：`UserControls/HashComputeControl.xaml:9,82-90`，`UserControls/HashComputeControl.xaml.cs:53,120,215`，`MainWindow/MainWindow.xaml:9`。
- 复现：将哈希控件可用宽度调整为 800 DIP，在支持 SHA3 的平台计算 SHA3-512。
- 实测与原因：以主窗口的 SimSun 字体为实际控件执行 WPF 布局，向 SHA3 结果填入`abc` 的 SHA3-512 样本（128 个十六进制字符）。内部 `TextBlock` 实宽 768 DIP，裁剪矩形仅 654 DIP。`Label` 没有换行、选择复制或水平滚动入口；结果字符串完整，但用户无法在该宽度读完。
- 预期与建议：改用可选择、自动折行的只读文本框，或提供水平滚动及完整值复制。用 800/1440 DIP 下的 128 字符结果检查可见性及复制值，同时检查采用同类 Label 的 SHA512 行。

### TOOL-05 [P2] AES 粘贴分行 Hex 密钥会静默采用另一合法长度

- 位置：`UserControls/AesEncryptionControl.xaml:27-30`，`UserControls/AesEncryptionControl.xaml.cs:141-146`，`Utils/ConvertUtils.cs:20-24`。
- 复现：选择密钥 Hex，粘贴第一行 32 个 `1`、第二行 32 个 `2` 的两行测试值，使用默认模式加密短文本。
- 实测与原因：真实密钥框通过 WPF `_DoPaste` 接收 CRLF 分行输入后只剩 32 字符；调用控件 `ReadKey` 返回 16 字节而非完整的 32 字节。单行粘贴发生在 Hex 去空白和长度验证之前，首行恰好满足长度要求，不会报错。与使用完整参数的另一端不互通；不是长度提示缺失。
- 预期与建议：在粘贴阶段按 Hex 规则完整读取，或明确拒绝分行输入并保留旧值。对比单行与两行的解析字节，用完整 32 字节参数做正常往返，补测分行 IV。

### TOOL-06 [P3] 错误码查询的结果标签与失败提示未随目录语言切换

- 位置：`UserControls/ErrorCodeQueryItem.xaml.cs:61-80`，`UserControls/ErrorCodeQueryItem.xaml:17,20`，`ConstString/LocalizedCodeCatalog.cs:24-29`，`scripts/fixtures/ConstStringChecks.cs.txt:152-167`。
- 复现：以英文或繁体中文 UI 文化启动，HTTP 页查询 `100`，再输入 `abc` 或不存在的编号。
- 实际与原因（静态）：只有命中描述按语言选列；相邻的「错误码」「错误信息」与整条「输入的不是有效的数字」「未找到错误码…」均硬编码简体。繁体夹具同时要求「繼續」与其他查询中的简体「错误信息:」，使混排也能通过。英文环境查询失败时甚至没有英文说明。
- 预期与建议：将查询结果模板、未命中和格式提示与目录使用同一语言来源，并同步按钮及分组标题。用独立进程覆盖三种 UI 文化的命中、空值、非法数字和未命中，检查整条文本而不只检查描述子串。

## 覆盖与边界

- 共 6 条：P1 0、P2 3、P3 3。TOOL-02、03、05 同属单行粘贴，但分别是摘要输入截短、PEM 导入失败和参数长度误接受，可共用粘贴回归入口，按字段语义处理换行。
- 静态覆盖：Utils 中转换、文件读取和 Base64 流、摘要与 CRC 调用、加解密输入输出及 API 参数、后台调度、异常与提示、日志及路径辅助；七类控件的 XAML 与事件、Hash 行模型、错误码目录加载、LanguageType、Windows/Oracle 别名及 ODBC 字符串键。对照 `scripts/Utils.Regression.cs.txt`、`scripts/fixtures/UiWorkflowRegression.cs.txt`、`scripts/fixtures/ConstStringChecks.cs.txt` 与现有修复验收。扫描 9 份 TSV 共 8,892 行数据的列数和跨语言差异，未逐项核对厂商原文。
- 局部实测：独立临时目录引用现有 Release 程序集，在 .NET 10 STA 内实例化 WPF 控件，用内存数据对象走粘贴处理及离屏布局；未改系统剪贴板，不等同于端到端键鼠操作。未跑整套、未修改源码或测试、未操作 Git。未做跨 OS、真实文件拖放、模态框或外部程序联调；未做密码分析、漏洞挖掘或攻防。

