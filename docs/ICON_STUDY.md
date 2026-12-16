# 图标定位实测 · v0.2.0

[逐题结果](benchmarks/v0.2.0/) · [全部测试](EVALUATION.md) · [复现实验](#reproduce)

**同一组 37 个 Windows 图标，旧版命中 3 个，新版默认命中 6 个，加装 GUI-Owl 后命中 28 个。** GUI-Owl 也指错了 8 次。换到高分辨率专业软件，英文指令只命中 2/64，指错 61 次。请用鼠标悬停核实工具提示，尤其是专业软件的小图标。

## 先复跑原来的 37 题

重新构建 [v0.1.0](https://github.com/wind127/SkyGuide/tree/adfc8c4945b7e2c159da42cb375addb7f1062d40)，159 条 Windows 指令的判定与历史记录一致。开发和报告沿用原分组。表中每行都包含同一组 37 题，包括没有给出位置的题。指示精度是给出位置后指对的比例。

| 方案 | 命中 | 命中率 | 指错 | 未指示 | 指示精度 | 中位 / P95 秒 |
| --- | ---: | ---: | ---: | ---: | ---: | ---: |
| [v0.1 本地](benchmarks/windows-test.json) | 3/37 | 8.1% | 6 | 28 | 33.3% | 未逐题计时 |
| [v0.2 默认本地](benchmarks/v0.2.0/owl-test-vk-live.json) | 6/37 | 16.2% | 6 | 25 | 50.0% | 0.85 / 2.81 |
| [Qwen3-VL 单模型](benchmarks/v0.2.0/qwen-test.json) | 23/37 | 62.2% | 14 | 0 | 62.2% | 3.17 / 6.06 |
| [本地 + Qwen3-VL](benchmarks/v0.2.0/qwen-test.json) | 24/37 | 64.9% | 12 | 1 | 66.7% | 2.80 / 6.06，估计 |
| [GUI-Owl 单模型](benchmarks/v0.2.0/owl-test.json) | 27/37 | 73.0% | 10 | 0 | 73.0% | 2.79 / 8.65 |
| [本地 + GUI-Owl](benchmarks/v0.2.0/owl-test.json) | 28/37 | 75.7% | 8 | 1 | 77.8% | 2.28 / 5.40，估计 |
| [本地 + GUI-Owl，独立按需调用](benchmarks/v0.2.0/owl-test-vk-live.json) | **28/37** | **75.7%** | **8** | **1** | **77.8%** | **2.34 / 5.32** |

- 旧版答对的 3 题仍然答对。GUI-Owl 融合后另有 25 题从未命中变成命中，总命中率提高 **67.6 个百分点**。与单用 GUI-Owl 相比，本地判断多救回 1 题，同时在 1 题上取消错误指示。
- 两款模型融合后共同答对 23 题，只有 GUI-Owl 答对 5 题，只有 Qwen3-VL 答对 1 题，共同未命中 8 题。样本少，不能据此断言任何软件上都由同一款模型领先。
- 正式按需运行没有复用配对实验的答案。6 次本地决策中 5 次指对、1 次放弃，其余 **31 次实际调用模型**。与配对评测的 37 个位置或空值逐一相同。首个请求含进程启动约 40.82 秒，模型请求中位为 1.63 秒。首个慢请求计入全组时间，P95 不代表最慢一次。

延迟从解码后开始，包含隐私检查所需的 OCR、本地判断和必要的 JPEG 编码、推理，不含屏幕采集、去抖、绘制与人的反应。配对实验预先启动模型，同一题只推理一次，融合耗时由路由时间加必要的模型耗时估算。默认本地耗时取自独立按需实验同批本地结果。Windows 11，Ryzen 5 4600H，16 GB 内存，GTX 1650 Ti 4 GB，.NET 10.0.16，PP-OCRv4。其他程序也在运行。

## 密集专业软件仍然困难

下表三列按 **命中 / 指错 / 未指示** 计数。英文和中文各自对同一组图提问，分母不能相加。这里额外测试 GUI-Owl，未在这些题上比较 Qwen3-VL。

| 样本 | 默认本地 | GUI-Owl 单模型 | 本地 + GUI-Owl | 融合中位 / P95 秒，估计 |
| --- | ---: | ---: | ---: | ---: |
| [ScreenSpot-Pro 英文，64 题](benchmarks/v0.2.0/owl-pro.json) | 1 / 5 / 58 | 1 / 62 / 1 | **2 / 61 / 1** | 1.83 / 2.99 |
| [ScreenSpot-Pro 中文，64 题](benchmarks/v0.2.0/owl-pro-zh.json) | 1 / 1 / 62 | 0 / 64 / 0 | **1 / 60 / 3** | 1.77 / 2.86 |
| [三个网页应用中文，28 题](benchmarks/v0.2.0/owl-apps.json) | 5 / 0 / 23 | 15 / 11 / 2 | **16 / 10 / 2** | 1.22 / 3.29 |

**专业软件。** 16 组各 4 张。英文融合仅 Quartus 和 Stata 各命中 1 题，包含 AutoCAD、Blender、Photoshop 在内的其余 14 组均为 0/4。中文融合只在 Stata 命中 1 题。复核了 64 张原图的尺寸、SHA-256 和原始左右上下边界。原图长边中位数 2720 像素，按应用上限缩放后，64 个目标中 40 个的短边不超过 16 像素。即使仅为诊断把标注框向四周各放宽 16 个原图像素，也只会命中 3/64。正式评分没有扩框。此类界面建议优先查找可访问名称和文字，无法核实时不要按箭头操作。

**网页应用。** Quill 融合命中 4/12，指错 7 次。TOAST UI Editor 命中 8/12，指错 3 次。PhotoSwipe 命中 4/4。两款编辑器里各有 1 次未指示。多道请求共享一张画面，按钮数量少的图片浏览器更容易，整体 16/28 不能外推到其他布局。[题目与按钮位置](benchmarks/v0.2.0/apps-index.json)

## 方案冻结与限制

先用开发集选择视觉预算，再[冻结定位逻辑与协议](https://github.com/wind127/SkyGuide/commit/49ee2dbb7db3619e65c6b5a379dbb935a0336252)。CPU 上的首次加载和逐题推理较慢，正式对照统一切换到 [Vulkan 运行库](https://github.com/wind127/SkyGuide/commit/9368225b008cd87212a49abacd5bb7b04045c399)，保留提示词、视觉预算、阈值和评分方式。未完成的 CPU 测试不计入正式数据。开发集 CPU 结果单列，不能直接由不同数据集的延迟计算加速倍数。

按文件名划分的 ScreenSpot-v2 Windows 共 131 个图像文件，逐字节去重有 130 张。`pc-042` 与 `pc-045` 跨组同图，均是文字题，沿用旧版分母并披露此重叠。37 道图标题没有这类跨组重复。ScreenSpot-Pro 的 64 张图哈希各异，与这 130 张无相同文件。

## 数据划分

- 复跑 `v0.1.0`（`adfc8c4`）的 [ScreenSpot-v2](https://huggingface.co/datasets/OS-Copilot/ScreenSpot-v2/tree/5efbb1f1b5463a575f2eb7bc30fe29e49c15f93c) Windows 159 条，核对每一条原始结果。
- 开发集沿用文件名 `pc_0` 到 `pc_5` 的 54 张截图。26 个图标、43 个文字任务可用于调节规则、提示词、输入分辨率和阈值。
- 回归集沿用 `pc_6` 到 `pc_f` 的 77 张截图。固定 37 个图标、53 个文字任务。旧版本已经在这组上评测过，报告保留原分母和失败项。
- 额外使用 [ScreenSpot-Pro](https://huggingface.co/datasets/likaixin/ScreenSpot-Pro/tree/210e78d3844251110bff86c95835ebd37a6930fa) 的 Windows 专业软件图标。在每个 `annotations/*_windows.json` 文件里按原始 `id` 的 UTF-8 SHA-256 从小到大，取最多四个不同截图的图标题。采用原始英文指令，不依赖注释框大小、名称或模型表现做选择。仅在冻结方案后运行，独立统计。额外中文评测使用同一批图的原始中文指令。独立指项目没有用这些题调优，无法保证第三方模型的训练集与测试集没有交集。
- 模型和本地定位器均只能收到当前指令与截图衍生的信息。评测器负责选题和判分，标注、文件名、数据集类别、样本编号和上一题的内容不进入推理。静态截图不使用 UI Automation。原图、OCR 文本、原始模型回答及密钥不入库。
- 补充实验使用本地运行的 Quill 2.0.3、TOAST UI Editor 3.2.2 和 PhotoSwipe 5.4.4。三张 1200 × 720 的 Edge 画面，分别覆盖 12、12、4 个按钮，中文请求。文档和插画由项目提供，图标和布局由软件自身绘制。浏览器只在生成测试数据时读取按钮边界，推理时不运行浏览器。选择的工具类型和图标词汇有交集，不能当作随机应用样本。
- 合成开发测试使用独立的 Tabler 线稿，在 100%、150%、200% 缩放下分别测试浅色主题配英文请求、深色主题配中文请求。每组 72 种图标，同时测量目标在场、缺失、重复。测试参与调优，不能代替真实软件留出集。

## 对照和判分

1. 旧版与新版的本地指导，全程离线。指令同时覆盖文字和图标。
2. 通过本机回环接口调用 Qwen3-VL-2B-Instruct 与 GUI-Owl-1.5-2B-Instruct，对同一批图标请求位置。两者均使用 Q4_K_M 主模型和 Q8_0 视觉投影器。保留审核、不可用、超时和格式错误。
3. 把本地定位和视觉模型结合，逐题记录使用的来源。若复用相同输入的模型结果，明确区分重放估计和实时调用。不得用标注选择当题的最佳答案。
4. 主对照固定为 GUI-Owl 和 Qwen3-VL 的标准档。模型输入允许 128 到 384 个视觉 token，应用与评测端都把画面长边限制为 1920 像素。两者使用相同的 point-2 协议、0 温度、种子 42、同版 llama.cpp b13361 Vulkan 运行库。同类结果做配对比较。另在 Windows 37 题上运行按需加载 GUI-Owl 的单独融合测试，包含第一次模型启动时间。

以预测中心点落在原图标注框内为命中。所有任务按命中、指错、未指示三种互斥结果计数。正确率为命中数除以全部任务数，另报告给出指示时的精度与延迟。评测只衡量定位，不代表工作流完成率或语音体验。风险审核和隐私暂停也计入未指示。

## 为什么选择标准档

本机 CPU 上使用同一版早期离线定位器与两款模型，在 26 道开发题上比较。三档的本地结果都是 19 次正确，0 次错误，7 次未指示。融合仅复用本题已获取的模型答案。表中时间为单模型路线全部 26 题的中位数，含本地 OCR 和 1 道审核题，不含服务启动。机器同时承担其他开发工作，延时会浮动。

| 模型和视觉 token 范围 | 单模型命中 | 融合命中 | 融合指错 | 融合未指示 | 单模型路线中位耗时 |
| --- | --- | --- | --- | --- | --- |
| GUI-Owl 128–256 | 15/26 | 23/26 | 2 | 1 | 17.2 秒 |
| GUI-Owl 128–384 | 17/26 | 24/26 | 1 | 1 | 25.5 秒 |
| GUI-Owl 256–640 | 17/26 | 23/26 | 2 | 1 | 37.9 秒 |
| Qwen3-VL 128–384 | 22/26 | 24/26 | 1 | 1 | 34.0 秒 |

[开发阶段汇总](benchmarks/v0.2.0/development.json)显示，两款模型在标准档的融合结果相同，GUI-Owl 耗时较短。随后增加了图标形状、组合笔画、容器检查、部分裁切标题栏和状态文字匹配。最终的离线开发成绩是 21/26，0 次指错，5 次未指示。[最终开发集明细](benchmarks/v0.2.0/v2-dev.json)与上面的回归成绩分开报告。


<a id="reproduce"></a>

## 复现实验

使用 Windows x64、.NET 10 SDK、PowerShell 和 Python 3.10 或以上版本。在仓库根目录执行。公开数据和权重只保存在本机。首次下载两款模型共约 3.1 GB，需要另外预留评测图像、运行库和构建空间。

```powershell
.\tools\Get-Ocr.ps1
.\tools\Verify.ps1
python -I -B -X utf8 tools/fetch_screenspot.py
python -I -B -X utf8 tools/fetch_pro.py
python -I -B -X utf8 tools/fetch_grounder.py --model owl --vulkan
python -I -B -X utf8 tools/fetch_grounder.py --model qwen --vulkan
$runner = 'tests/SkyGuide.Eval'
dotnet run --project $runner -c Release --no-build -- --suite screenspot --split dev --out artifacts/v2-dev
dotnet run --project $runner -c Release --no-build -- --suite screenspot --split test --out artifacts/v2-test
dotnet run --project $runner -c Release --no-build -- --suite icons --provider owl --vulkan --split test --out artifacts/owl-test
dotnet run --project $runner -c Release --no-build -- --suite icons --provider qwen --vulkan --split test --out artifacts/qwen-test
dotnet run --project $runner -c Release --no-build -- --suite icons --provider owl --vulkan --split test --hybrid-only --out artifacts/owl-live
dotnet run --project $runner -c Release --no-build -- --suite icons --provider owl --vulkan --split pro --out artifacts/owl-pro
dotnet run --project $runner -c Release --no-build -- --suite icons --provider owl --vulkan --split pro-zh --out artifacts/owl-pro-zh
```

没有兼容 GPU 时，在下载和评测命令中都去掉 `--vulkan`，这会选用 CPU 运行库。首次运行要用新输出目录。意外中断后，用原参数和原输出目录追加 `--resume`。评测器在报告中标明复用数量。计时时使用全新目录。在 `--split dev` 下才能加 `--inspect`。不要提交这些调试数据。

网页应用样本另需 Edge 和 Node.js。下载器固定依赖版本，在本机用项目自带内容绘制页面。浏览器版本、字体与渲染可能改变图像摘要，对比时请保留生成的 `.local/editors/frames/apps.json`。

```powershell
npm install --prefix .tools/site --ignore-scripts --no-audit --no-fund --save-exact playwright-core@1.56.1
$env:NODE_PATH = (Resolve-Path .tools/site/node_modules).Path
python -I -B -X utf8 tools/fetch_editors.py
dotnet run --project $runner -c Release --no-build -- --suite web-demo --strict --out artifacts/site-demo
node tools/capture-editors.cjs artifacts/site-demo/landscape.png
dotnet run --project $runner -c Release --no-build -- --suite icons --provider owl --vulkan --split apps --out artifacts/owl-apps
```

### 只复核分数

用前面的两个公开数据下载器取得标注后，可直接复核仓库中的结果，无需模型或 .NET。`check_icons.py` 独立检查题号集合、遗漏和重复、每个像素预测点、汇总分数，并核对融合模式是否使用了对应来源的结果。对已发布网页应用结果使用同目录下的按钮位置清单。

```powershell
$d = 'docs/benchmarks/v0.2.0'
python -I -B -X utf8 tools/check_icons.py "$d/v2-dev.json" "$d/v2-test.json" "$d/owl-test.json" "$d/qwen-test.json" "$d/owl-test-vk-live.json" "$d/owl-pro.json" "$d/owl-pro-zh.json" "$d/owl-apps.json"
```
