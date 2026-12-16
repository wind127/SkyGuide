# SkyGuide v0.1.0 评测

测试日期为 2026 年 12 月 16 日。主机为 Windows 11 x64（10.0.22631）、AMD Ryzen 5 4600H、12 个逻辑处理器、约 16 GB 内存。构建使用 .NET SDK 10.0.405，运行时为 .NET 10.0.16。在 CPU 上执行本机推理。系统有其他负载，延迟按每次实际运行报告。

**最重要的结果**是公开 Windows 留出集上有 9 次指错。离线引擎能较好地找到名称明确的文字按钮，陌生图标、复杂表述和看不全的控件仍然困难。使用者应先核对目标再操作。开发测试、外部数据和可选模型的分母不同，以下分别报告。

## 1. 公开 Windows 截图

使用 [OS-Copilot/ScreenSpot-v2](https://huggingface.co/datasets/OS-Copilot/ScreenSpot-v2/tree/5efbb1f1b5463a575f2eb7bc30fe29e49c15f93c) 中全部 `data_source=windows` 的英文指令。131 张不同截图，共 159 条指令。依据截图文件名分组，`pc_0` 至 `pc_5` 开头的 54 张截图、69 条任务用于开发，`pc_6` 至 `pc_f` 的 77 张截图、90 条任务留作独立测试。同一截图的所有问题只能进入同一个分组。

输入为截图像素和一句原始指令。使用本机 OCR、文字匹配、有限的标题栏图形识别和安全检查。没有模型、辅助功能信息或软件状态。每张图只识别一次。评分程序在得到预测后，检查预测框中心是否落在标注框内。未给出位置、风险提示与没有支持的图标均计入未命中。按指令计分，同一截图上的问题并不独立。

| 数据 | 指令数 | 指对 | 指错 | 无位置 | 命中率 |
| --- | ---: | ---: | ---: | ---: | ---: |
| 开发集，初版 | 69 | 30 | 1 | 38 | 43.5% |
| 开发集，改进后 | 69 | 44 | 0 | 25 | 63.8% |
| 留出集，文字 | 53 | 34 | 3 | 16 | 64.2% |
| 留出集，图标 | 37 | 3 | 6 | 28 | 8.1% |
| **留出集合计** | **90** | **37** | **9** | **44** | **41.1%** |

留出集实际画出 46 个指示，其中 37 个位置正确，条件精确率 80.4%。留出集文字指示的这一比例是 34/37，图标为 3/9。这个分母只包含给出了位置的样本。完整命中率需要把没有给位置的情况也算进去。

开发时遇到的典型问题包括打印机列表里的 Offline 状态触发了错误诊断，英文提示里的 view 被当成菜单名，双行按钮被 OCR 拆开。改进涉及请求意图、英文词组匹配、相邻行合并，以及识别同时出现的横线、方框与叉号。只在一组传统窗口按钮的形状都清晰时才用该规则。开发集文字命中从 30/43 变为 41/43，图标从 0/26 变为 3/26。开发集用于调试，不能当作未见过的任务。

[开发集初版](benchmarks/windows-dev-before.json) · [改进后](benchmarks/windows-dev.json) · [留出集逐条评分](benchmarks/windows-test.json)

## 2. 桌面集成与实时更新

| 检查 | 结果 | 测量范围 |
| --- | --- | --- |
| 单元测试 | 87 项通过 | 状态、坐标、回调、取消、模型协议、敏感帧、下载校验和语音 |
| WPF 交互练习 | 11/11，p50 156.6 ms | 触发真实练习按钮，到指导回调。读取练习控件文字与位置 |
| 原生窗口 | WGC、PrintWindow 各 1/1，辅助功能 2/2 | 只读评测程序自己的测试窗口，并核对实际识别到的文字 |
| 窗口完整流程 | 5/5，p50 1632.0 ms，p95 1750.6 ms | 采样、等待稳定、Windows Graphics Capture 画面、OCR、规划、标注渲染。无辅助功能输入 |
| 标注与暂停 | 4/4 | 空闲启动、地址变化清除密钥、透明窗口原生样式、暂停期间更改画面 |
| 时序 | 12/12 状态各分析一次，错误提交 0/100 | 144 个样本按 230 ms 模拟时钟输入，另将 100 个旧结果乱序送回会话 |
| 连续语音 | 状态机测试通过 | 只有当前轮次自然播报结束才重新聆听。停止后旧回调无效 |

完整流程依次打开导出、识别格式、纠正 JPG、核对 PNG、撤下完成后的标注。一次独立新进程运行中，首次取样到渲染用时 3522 ms，后四步为 1963、1740、1611、1667 ms。首次包含 OCR 模型初始化，窗口流已经创建。只有五个状态，p95 实际为其中最大值。渲染到测试位图的时间不含物理显示刷新和人的反应。这里没有模拟鼠标在其他程序里点击，也没有验证所有显示器组合。

早期测试曾因辅助功能服务冷启动超过 1 秒，第一次读取未拿到控件。现在读控件和读像素并行。辅助功能测试单独给服务最多 3 秒，产品在 OCR 完成后最多额外等 180 毫秒，超过就使用已有文字。暂停与切换观察对象会取消在途工作。

[完整逐项记录](benchmarks/release.json) · [独立进程窗口流程](benchmarks/pipeline.json) · [时序初版](benchmarks/signal-before.json)

## 3. 视觉定位、去重与速度

- **合成场景**用 WPF 绘制浅色、深色、中英文界面。导出、深色模式、网络失败、权限、空间不足、重名、缺失与敏感内容共 24 个场景，各渲染 100%、125%、150% 三种比例。这些是同一场景的不同缩放。输出类型必须正确。需要指示时，预测框中心要落在目标按钮内，且预测框至少 60% 的面积在按钮内。无目标时必须不画框。
- **密集界面**使用四个不同布局，各有 14 个工具栏项目和 9 个侧栏项目，侧栏在左或右，字号 14–15。每张图查询 8 次，共享一次 OCR。要求指示中心落入对应区域，或对不存在的项目不给位置。它们是项目内构造的图，不代表任意软件。
- **颜色与小变化**在 1600 × 900 的图像上，以固定随机种子放置每类 100 次。38 × 23 的小开关由 56/100 提升到 100/100，等亮颜色变化由 0/100 提升到 100/100，按钮变化和光标闪烁分别正确分类 100/100。改动是比较三个颜色通道，并让相邻采样块重叠。
- **区域复用**在同一个已加载的 PP-OCRv4 会话内，交替运行清除缓存与保留上一帧缓存两条路径。每轮更改画布尺寸标记和侧栏选择，第七帧切换主题。检测器每次重算区域，识别输入的 SHA-256 完全一致才复用文字。12 对结果的文字、顺序、边界全部一致。清空缓存后复用数为零。

| 测量 | 命中或一致 | p50 | p95 |
| --- | ---: | ---: | ---: |
| Windows OCR 初版，zh-Hans-CN | 57/72 | 26.7 ms | 45.8 ms |
| PP-OCRv4 发布实现，包含步骤规划 | 72/72 | 566.4 ms | 807.2 ms |
| 密集界面，按图计时 | 32/32 查询 | 3127.4 ms | 6676.8 ms |
| 关闭跨帧复用，12 帧 | 12/12 | 1353.2 ms | 1800.0 ms |
| 开启跨帧复用，12 帧 | 12/12 | 667.9 ms | 1374.9 ms |

在这组配对测试中，开启复用后的中位数下降约 50.6%。真实收益取决于相邻帧相同区域的比例。Windows OCR 初版延迟更低，部分英文控件在本机语言包下错读。开发时还试过 PP-OCRv5，合成场景命中 71/72，最终采用 v4。不同引擎的初版测试在不同时间执行，负载和实现也有变化。

[Windows OCR 初版](benchmarks/ocr-windows.json) · [PP-OCRv5 对照](benchmarks/ocr-v5.json) · [区域复用逐帧结果](benchmarks/cache-study.json)

## 4. 语音

Windows 语音合成在内存中产生 20 段中文 WAV，检查到 20/20 段有效输出。相同音频分别送给 Windows 桌面识别器和增强中文包。去掉标点、空格，统一大小写后，要求整句完全一致。前十句加入了 Windows 命令语法，后十句没有加入。

| 本机识别器 | 命令 | 自由提问 | 总计 |
| --- | ---: | ---: | ---: |
| Windows zh-CN | 9/10 | 5/10 | 14/20 |
| Paraformer 中文小模型，INT8 | 9/10 | 10/10 | 19/20 |

例如，系统识别把“打开设置”听成“打开设计”，增强包把“深色模式”听成“身份模式”。增强语音包验证了断点续传、SHA-256、含中文和空格的路径以及本机推理。没有使用真人麦克风、扬声器、口音或噪声测试。语音分数仅反映这一组合成音频。对话采用一问一答，未测量全双工对话。

## 5. 模型实验

用 [llama.cpp b13361](https://github.com/ggml-org/llama.cpp/releases/tag/b13361) 在 CPU 上本机运行 [Qwen3.5-0.8B 的 Q4_K_M 量化版与 F16 视觉投影](https://huggingface.co/unsloth/Qwen3.5-0.8B-GGUF/tree/6ab461498e2023f6e3c1baea90a8f0fe38ab64d0)。只使用生成的界面。上下文 4096，单槽，生成线程 3，批处理线程 4，关闭推理模式，图像令牌范围 256 到 512。没有调用付费 OpenAI API。OpenAI 兼容性的单元测试使用模拟传输，验证请求、响应和取消行为。

| 线路 | 结果 | 说明 |
| --- | --- | --- |
| 小模型直接规划，图像和 OCR | 6/22，p50 8507.8 ms | 24 个 100% 比例场景中 2 个敏感画面在本机拦截，其余绕过本地步骤规则 |
| 小模型直接规划，仅 OCR 的早期实验 | 3/22，p50 7010.2 ms | 同样按类型和位置评分。提示词也有差异，不能推断去掉图片的独立影响 |
| 小模型图像追问 | 6/10，p50 17685.3 ms | 要求输出解释、无箭头且包含预先指定的关键词。两次超时，一次格式不合格，一次遗漏指定词 |
| 默认启用本地优先策略，模拟已配置模型 | 24/24 在本机完成 | 这些简单场景全部可由规则处理，无真实模型请求。仅表明本机可处理这一组任务 |

**关键词命中不等于事实正确。** 例如 JPG 原理的回答描述了细节丢失，但漏掉指定词“有损”。另一条深色模式的回复虽然命中关键词，却对健康和电量做出了没有足够依据的断言。模型建议需要核实。原始回答仅为实验记录。小模型在该环境下不适合直接承担实时定位，复杂问题的表现要单独评估所选模型。

[图像规划实验](benchmarks/model-vision.json) · [文字规划实验](benchmarks/model-ocr.json) · [完整问答与失败](benchmarks/model-questions.json)

## 6. 复现

需要 Windows x64、.NET 10 SDK、PowerShell 和能正常显示窗口的桌面。常规评测仅捕获测试程序自己创建的窗口。首次构建会下载 NuGet 依赖，完整评测会准备 PP-OCRv4。增强语音和外部数据集需单独下载。

```powershell
# 恢复锁定依赖、编译、运行单元测试
.\tools\Verify.ps1

# 可选，下载并校验增强语音包到仓库内的忽略目录
dotnet run --project tests/SkyGuide.Eval -c Release --no-build -- --suite get-voice --out .local/voice

# 完整评测。跳过增强包下载时省略 -VoicePath
.\tools\Verify.ps1 -Full -VoicePath .local/voice

# 从新进程实测窗口流程、区域复用和 Windows 文字识别
$evalProject = 'tests/SkyGuide.Eval'
dotnet run --project $evalProject -c Release --no-build -- --suite pipeline --strict --out artifacts/pipeline
dotnet run --project $evalProject -c Release --no-build -- --suite cache-study --strict --out artifacts/cache
dotnet run --project $evalProject -c Release --no-build -- --suite screen --ocr-path windows --out artifacts/system

# 生成说明文档使用的界面截图和动图
dotnet run --project $evalProject -c Release --no-build -- --suite showcase --strict --out artifacts/showcase
```

可选的 ScreenSpot-v2 下载器只依赖 Python 3 标准库。它检查固定版本的标注、ZIP 目录哈希和图像 CRC，以 HTTP Range 只下载所需文件。项目不分发这些第三方截图。在开发部分加 `--inspect` 可以保存界面文字供调试。测试部分禁止该选项。该组评测仅在本机运行。

```powershell
python -I -B -X utf8 tools/fetch_screenspot.py
dotnet run --project tests/SkyGuide.Eval -c Release --no-build -- --suite screenspot --split dev --out artifacts/screenspot-dev
dotnet run --project tests/SkyGuide.Eval -c Release --no-build -- --suite screenspot --split test --out artifacts/screenspot-test
```

可选模型实验只接受本机回环地址。先启动自己的兼容服务，模型名改成服务中的实际名称。若需要认证，将测试用凭据设置在当前进程环境变量 `SKYGUIDE_EVAL_KEY` 中，不要提交到仓库。

```powershell
$url = 'http://127.0.0.1:8080/v1/chat/completions'
$model = 'local'
dotnet run --project tests/SkyGuide.Eval -c Release --no-build -- --suite screen --model-url $url --model-name $model --out artifacts/vision
dotnet run --project tests/SkyGuide.Eval -c Release --no-build -- --suite questions --model-url $url --model-name $model --out artifacts/qa
```

在模型命令最后附加 `--ocr-only` 可测试不发送图片的线路。测试服务器、CPU 负载、解码配置和模型版本会改变输出。所有命令生成 `results.json` 和 `summary.md`。计时采用按升序排列的第 ceil(q × n) 个样本。零表示未在该行单独计时，密集界面查询和公开样本的 OCR 按帧报告。

### 发布检查

`--strict` 对所选测试组核对最小样本数与通过率。合成场景至少 95%，密集界面和本机优先命中率至少 90%。每类像素变化检查至少 95/100。练习、原生捕获、辅助功能、窗口流程、时序和可用的合成语音输出要求全部通过。额外的区域复用实验要求 12 对完全一致并通过清空检查。无可用语音组件时，全套评测会明确记录跳过，单独运行 `voice --strict` 要求可用的语音输出。语音识别准确率、公开基准和模型实验是单独报告的诊断指标，不以它们判定发布通过。
