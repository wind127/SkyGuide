<p align="center"><img src="docs/assets/logo.png" width="88" height="88" alt="SkyGuide 折纸飞机"></p>

<h1 align="center">SkyGuide</h1>

<p align="center"><strong>See your screen. Guide your every step.</strong></p>

<p align="center">
  <a href="https://github.com/wind127/SkyGuide/releases/latest/download/SkyGuide-win-x64.zip"><strong>下载 Windows x64 便携版</strong></a> ·
  <a href="https://github.com/wind127/SkyGuide/releases">发布记录</a> ·
  <a href="docs/USER_GUIDE.md">使用手册</a> ·
  <a href="docs/EVALUATION.md">评测报告</a> ·
  <a href="README.en.md">English</a>
</p>

SkyGuide 是一款开源的 Windows 屏幕导师。选好一个窗口，说出想做的事。它把箭头、高亮框和解释画在软件上，等你亲自操作后，再看下一步。你也可以随时问它为什么，或者让它一起排查报错。

![SkyGuide 根据画布变化逐步指导导出图片。误选 JPG 后，橙色箭头提示改回 PNG。](docs/assets/practice.gif)

*上图由内置练习的真实界面生成。练习读取可见控件，真实软件使用窗口采集和文字识别。*

## 先试一分钟

1. [下载 ZIP](https://github.com/wind127/SkyGuide/releases/latest/download/SkyGuide-win-x64.zip)，完整解压并打开 `SkyGuide.exe`。无需管理员权限、单独安装 .NET 或提供 API 密钥。
2. 点 **跟着箭头导出一张插画**，再点画布上的「导出」。试着选错一次 JPG，看提示如何纠正。练习不会创建图片文件。
3. 结束练习，选择要学习的窗口。输入 `帮我找到「设置」` 或 `文件 → 导出 → PNG`，点「开始指导」，再切回软件。
4. 按 **Ctrl + Alt + 空格** 说一句话。按 **Ctrl + Alt + G** 暂停或继续。控制面板也提供相同操作。

支持 Windows 10 版本 2004 及以上的 x64 系统，已在 Windows 11 上实测。界面为简体中文，支持中英文目标。社区构建未签名，可在 [发布页](https://github.com/wind127/SkyGuide/releases/latest) 核对 `SHA256SUMS`。

## 如何选择指导方式

| 你想做的事 | 适用方式 |
| --- | --- |
| 熟悉一个工具、寻找有文字的按钮、跟着菜单练习 | **本地指导**。随包提供 PP-OCRv4，结合 Windows 辅助功能控件名称、位置和步骤规则。另有导出、排查连接、切换深色模式三项练习 |
| 追问快捷键、格式区别、保存失败的原因 | 可以先试本地讲解和常见错误诊断。用麦克风或键盘追问，打开朗读或连续对话 |
| 学习复杂工作流、识别无文字图标、围绕画面自由问答 | 在齿轮里接入支持图像的 OpenAI API 或兼容 Chat Completions 的本机或远程模型。可选仅发送识别文字和对话 |
| 提高普通话识别能力 | 在设置中按需下载约 82 MB 的 Paraformer 语音包。识别在本机完成。按轮次对话，可打断朗读 |

**用户始终掌握操作权。** 标注层允许鼠标穿透，不替你点击、打字、提交或运行命令。界面改变时会撤掉旧箭头，过期的模型响应不会覆盖新结果。没有可靠目标时可以只给出文字说明。

**默认本地处理。** 启动时不采集屏幕或打开麦克风。选择显示器、向模型发送内容都需要明确授权。每批最多发送 30 个模型请求，服务商可能收费或留存数据。敏感信息识别有遗漏风险，观察前请移开私人内容。详见 [隐私与安全](SECURITY.md)。

## 实测能做到什么

| 测试 | 结果 |
| --- | --- |
| 真实 Windows 窗口采集 → OCR → 规划 → 标注渲染 | 自建画布的 5 个状态全部通过，含选错格式后的纠正 |
| 中英文合成界面，24 个场景 × 3 种缩放 | 72/72，要求指导类型与位置同时正确 |
| 公开 ScreenSpot-v2 Windows 留出集，纯像素离线定位 | 文字 34/53，图标 3/37。90 条任务中指对 37 条、指错 9 条、未指示 44 条 |
| 中文合成语音，20 句整句匹配 | Windows 语音识别 14/20，增强包 19/20 |

**当前最明显的局限是陌生图标。** 公开测试只给离线引擎截图和英文指令。真实窗口还可利用辅助功能名称，但实际效果因软件而异。单窗口采集可能看不到独立菜单和弹窗。连续语音采用轮流说话的方式。合成语音成绩不能代表真实麦克风环境。

[查看评测、失败样例和复现命令](docs/EVALUATION.md) · [了解采集和标注原理](docs/ARCHITECTURE.md)

## 从源码运行

需要 Windows x64、.NET 10 SDK 和 PowerShell。OCR 脚本下载带固定校验值的模型，跳过它时可使用已安装的 Windows OCR 语言包。

```powershell
git clone https://github.com/wind127/SkyGuide.git
Set-Location SkyGuide
.\tools\Get-Ocr.ps1
.\tools\Verify.ps1
dotnet run --project src/SkyGuide.Desktop -c Release --no-build
```

```powershell
# 在可用的 Windows 桌面上运行完整评测
.\tools\Verify.ps1 -Full

# 输出经过解压自检的便携版和 SHA-256 清单
.\tools\Publish.ps1
```

- [核心逻辑](src/SkyGuide.Core) 包括步骤规划、坐标、会话、变化检测和模型协议。
- [桌面应用](src/SkyGuide.Desktop) 提供 WPF 控制器、捕获、OCR、语音、透明标注与练习。
- [测试与评测](tests) 分开测量软件行为、识别准确度、定位和模型质量。
- [开发计划](docs/PLAN.md) · [贡献指南](CONTRIBUTING.md) · [第三方声明](THIRD_PARTY_NOTICES.md)

## 项目与许可

SkyGuide 的设计灵感来自 [OpenAI Skydive](https://openai.com/index/meet-skydive/)。本项目由社区独立实现，与 OpenAI 无隶属关系。原创代码和界面插画采用 [MIT 许可证](LICENSE)，第三方运行库和模型遵循各自许可。
