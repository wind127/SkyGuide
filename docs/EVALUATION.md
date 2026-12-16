# SkyGuide v0.2.0 评测

[图标实验与复现命令](ICON_STUDY.md) · [全部逐题结果](benchmarks/v0.2.0/) · [v0.1.0 原始报告](EVALUATION-v0.1.0.md)

在相同的 37 道 Windows 图标题上，**旧版本地 3/37，新版本地 6/37，启用 GUI-Owl 后 28/37**。增强模式的 36 次指示中有 8 次指错。实际操作前请悬停确认，特别是工具栏里挨得很近的按钮。

## 真实截图

输入为截图和指令。评分检查预测中心能否落进原始标注框。图标增强是自选项，每次只运行其中一个模型。所有任务都计入分母，包括无位置、风险复核和未识别项。

| ScreenSpot-v2 Windows | 指对 | 指错 | 未指示 | 逐题记录 |
| --- | ---: | ---: | ---: | --- |
| v0.1 本地，文字 | 34/53 | 3 | 16 | [旧版](benchmarks/windows-test.json) |
| v0.2 本地，文字 | 35/53 | 3 | 15 | [新版](benchmarks/v0.2.0/v2-test.json) |
| v0.1 本地，图标 | 3/37 | 6 | 28 | [旧版](benchmarks/windows-test.json) |
| v0.2 本地，图标 | 6/37 | 6 | 25 | [新版](benchmarks/v0.2.0/v2-test.json) |
| v0.2 本地 + Qwen3-VL，图标 | 24/37 | 12 | 1 | [配对](benchmarks/v0.2.0/qwen-test.json) |
| v0.2 本地 + GUI-Owl，图标 | 28/37 | 8 | 1 | [配对](benchmarks/v0.2.0/owl-test.json) · [按需运行](benchmarks/v0.2.0/owl-test-vk-live.json) |

默认本地两类合计从 37/90 提升至 41/90，都有 9 次指错。未在这 53 道文字题上运行视觉模型，因此不能将文字和增强图标拼成一种配置的总分。[独立专业软件、网页应用和错误分析](ICON_STUDY.md)单列。

## 桌面与声音

2026 年 12 月 16 日，Windows 11 x64 22631，Ryzen 5 4600H，12 逻辑处理器，16 GB 内存，GTX 1650 Ti 4 GB，.NET 10.0.16。使用 PP-OCRv4 和简体中文 Windows 组件。时间为本机各次运行的实测值，系统存在并行负载。延迟列按升序第 `ceil(q × n)` 项取值。

| 测试内容 | 结果 | 如何理解 |
| --- | ---: | --- |
| 单元测试 | 158/158 | Release 构建，含隐私检查、候选筛选、模型协议和过期响应 |
| 桌面检查和内置练习 | 5/5、11/11 | 运行 WPF 事件循环，覆盖误选、纠正和完成 |
| 可访问控件、图形捕获、原生捕获、像素齿轮 | 2/2、1/1、1/1、1/1 | 仅采集评测程序自己的窗口 |
| 实时窗口到标注 | 5/5 | 中位 1.47 秒，P95 为 1.69 秒。含采样、稳定等待、OCR、规划与位图绘制，不含人反应时间 |
| 生成画面 OCR 与本地指导 | 72/72 | 24 个场景 × 三档缩放。正例要求中心命中且预测框至少 60% 落在目标内 |
| 本地优先、密集布局 | 24/24、32/32 | 4 张密集画面各查 8 次，未请求外部模型 |
| 图标存在 | 394/432 | Tabler 合成工具栏。38 次放弃，0 次指错 |
| 图标缺失、重复 | 各 432/432 | 正确行为是不给位置。只检验本地形状匹配 |
| 变化检测、时序回放 | 4/4、2/2 | 覆盖光标闪烁、等亮度颜色变化和处理过期提示 |
| Windows 朗读 | 20/20 | 内存中生成 PCM 音频 |
| Windows 中文识别 | 14/20 | 指令 9/10，自由问题 5/10 |
| 可选 Paraformer 中文识别 | 19/20 | 指令 9/10，自由问题 10/10 |

[桌面逐项记录](benchmarks/v0.2.0/release.json)包含未命中的样本。语音识别按忽略空格、标点和大小写后的整句匹配，使用合成语音，未采集麦克风或播放扬声器。识别率和公开数据集分数是诊断指标，严格检查通过仍可能出现识别错误。此版没有重测外部开放式问答，相关历史实验见 [v0.1 报告](EVALUATION-v0.1.0.md)。

## 分发与安装

- [模型进程 4/4](benchmarks/v0.2.0/pack.json)。敏感画面不启动，加载中取消，成功启动并退出，清理临时运行库。
- [断点续传 3/3](benchmarks/v0.2.0/download.json)。在本地已有大部分数据时，从指定来源续传 CPU 运行库、GUI-Owl 权重及视觉投影器的最后两段，检查每个完整文件的 SHA-256。
- [网页演示 11/11](benchmarks/v0.2.0/site.json)。桌面练习生成 11 个状态。另在 320、360、390、768、820、1024、1280、1440 像素宽度检查网页，覆盖键盘导航、复制失败回退、主动选错及恢复。
- Windows 便携包解压后运行内置自检，验证 OCR 和可选语音包。另用 Windows PowerShell 5.1 在带中文和空格的路径中，按同版本校验清单验证并安装本地 ZIP。

## 复现

在有交互桌面的 Windows x64 和 .NET 10 SDK 环境中，从仓库根目录执行。普通用户直接[安装便携版](../INSTALL.md)即可。

```powershell
.\tools\Verify.ps1 -Full
.\tools\Publish.ps1
```

若已安装普通话语音包，给第一条命令增加 `-VoicePath '语音包目录'`。如需单项评测，在完成构建后使用下列命令。最后两项要求事先取得 CPU 版 GUI-Owl 包，`pack-ranges` 还会联网下载部分文件。

```powershell
$runner = 'tests/SkyGuide.Eval'
dotnet run --project $runner -c Release --no-build -- --suite icon-lab --strict --out artifacts/icon-lab
dotnet run --project $runner -c Release --no-build -- --suite web-demo --strict --out artifacts/site-demo
python -I -B -X utf8 tools/fetch_grounder.py --model owl
dotnet run --project $runner -c Release --no-build -- --suite pack-check --strict --out artifacts/pack
dotnet run --project $runner -c Release --no-build -- --suite pack-ranges --strict --out artifacts/ranges
```

[复跑两个模型和独立数据](ICON_STUDY.md) · [网页与安装测试](../CONTRIBUTING.md) · [隐私边界](../SECURITY.md)
