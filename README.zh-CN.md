<p align="center">
  <a href="https://wind127.github.io/SkyGuide/"><img src="docs/assets/skyguide.png" width="100%" alt="SkyGuide · 下一步点哪里？让 AI 指给你看。画面里，蓝色箭头标出了切换深色模式要用的设置齿轮。"></a>
</p>

<p align="center">
  <a href="README.md">English</a> ·
  <strong>简体中文</strong> ·
  <a href="https://wind127.github.io/SkyGuide/#demo"><strong>在线试一遍</strong></a> ·
  <a href="https://github.com/wind127/SkyGuide/releases/latest/download/SkyGuide-win-x64.zip"><strong>下载 Windows 版</strong></a> ·
  <a href="#install">一键部署</a> ·
  <a href="docs/EVALUATION.md">实测表现</a>
</p>

<p align="center">
  <a href="#在自己的软件里开始"><img src="https://img.shields.io/badge/privacy-local--first-007f72?style=flat-square" alt="本地优先"></a>
  <a href="#install"><img src="https://img.shields.io/badge/platform-Windows%20x64-3265bc?style=flat-square" alt="Windows x64"></a>
  <a href="https://github.com/wind127/SkyGuide/releases/latest"><img src="https://img.shields.io/badge/release-v0.2.0-2b7a4b?style=flat-square" alt="Release v0.2.0"></a>
  <a href="LICENSE"><img src="https://img.shields.io/badge/license-MIT-536579?style=flat-square" alt="MIT 许可证"></a>
</p>

# SkyGuide 让软件教程跟着你的屏幕走

**「教程说点设置，可我这里根本没有这两个字。」** 把要学的窗口选给 SkyGuide，说出目标。它会在当前画面上标出齿轮，等你点开，再指出下一步。你握着鼠标，随时可以问「为什么」。

*See your screen. Guide your every step.*

<a id="install"></a>

## 下载，解压，打开

[**下载 SkyGuide-win-x64.zip**](https://github.com/wind127/SkyGuide/releases/latest/download/SkyGuide-win-x64.zip) → 全部解压 → 双击 **`SkyGuide.exe`**。第一次打开就能练习，**无需管理员权限、.NET 安装或 API 密钥**。

### 一键部署提示词

把这一句交给能在 Windows 上执行任务的 AI 助手。

```text
从 https://github.com/wind127/SkyGuide 下载最新版，校验 SHA-256 后解压启动。
```

[网页一键复制](https://wind127.github.io/SkyGuide/#install) · [校验值与发布记录](https://github.com/wind127/SkyGuide/releases/latest) · [安装、更新与卸载](INSTALL.md)

适用 Windows 10 版本 2004 及以上或 Windows 11，x64。社区构建未签名。界面为简体中文，支持中英文提问。

## 什么时候用得上

| 你遇到的事 | SkyGuide 怎么帮忙 | 在浏览器里试 |
| --- | --- | --- |
| **刚学一款软件**，教程截图过时，满屏图标认不出 | 说「设置在哪」，看箭头找到齿轮。打开后跟着提示切换主题 | [找图标](https://wind127.github.io/SkyGuide/?demo=theme#demo) |
| **带新人或教家人**，说了三遍「往右一点」还是选错了 | 让对方亲手操作。误选 JPG 时，提示会指回 PNG | [故意选错一次](https://wind127.github.io/SkyGuide/?demo=export#demo) |
| **工作突然被报错打断**，不知道该先查什么 | 根据可见报错解释可能原因，提示先检查连接，由你决定是否重试 | [处理连接失败](https://wind127.github.io/SkyGuide/?demo=network#demo) |

[![内置导出练习的五个真实状态。选择 JPG 后出现橙色纠错箭头，改选 PNG 后再确认。](docs/assets/practice.gif)](https://wind127.github.io/SkyGuide/?demo=export#demo)

*上图来自桌面版内置练习。网页回放同一套练习画面，不采集你的屏幕。练习里的导出不会写入文件。*

## 在自己的软件里开始

1. 打开要学的软件，在 SkyGuide 选择它的窗口。输入 `撤销在哪里`、`帮我找到「插入表格」` 或 `文件 → 导出 → PNG`。
2. 点 **开始指导**，切回软件。箭头允许鼠标穿过。你操作后，SkyGuide 会撤掉过期提示，等界面稳定再继续。
3. 按 **Ctrl + Alt + 空格** 说一句话，按 **Ctrl + Alt + G** 暂停或继续。也能打字、让助手朗读，或用轮流说话的连续对话。

| 指导方式 | 可解决的问题 | 需要准备 |
| --- | --- | --- |
| 默认本地指导 | 找文字、常见图标、跟菜单走、解释常见报错 | ZIP 已带 OCR，配合控件名称和图标轮廓 |
| 本机图标增强 | 默认定位找不到时，用 GUI-Owl 或 Qwen3-VL 看图找位置 | 设置 → 图标增强 → 任选一个模型下载约 1.58 GB。兼容显卡可开启 Vulkan 加速，CPU 推理可能需数十秒 |
| 开放式问答 | 围绕业务软件询问原理、步骤和故障原因 | 另接支持视觉的 OpenAI API 或兼容服务，可能收费 |
| 普通话语音增强 | 改善中文语音转写 | 可选约 82 MB 的本地语音包 |

**每一步由你来点。** SkyGuide 不代为点击、键入、提交或执行命令。默认留在本机。只有你选择并授权外部服务后才会向它发送所选内容。敏感信息检查会有遗漏，使用前请隐藏私人内容。模型箭头可能指错，先悬停看工具提示。

[图文使用手册](docs/USER_GUIDE.md) · [隐私与安全](SECURITY.md) · [提交反馈](https://github.com/wind127/SkyGuide/issues)

## 真实软件里能指对多少

[查看图标对照实验](docs/ICON_STUDY.md) · [所有评测、失败项和复现命令](docs/EVALUATION.md)

在 ScreenSpot-v2 的同一组 Windows 截图上，开启 GUI-Owl 后，37 个图标里能指对 **28 个**。只解压 ZIP 时，默认模式能指对 **6 个**。

| 指导方式 | 指对 | 指错 | 未指示 |
| --- | ---: | ---: | ---: |
| v0.1 本地 | 3/37 | 6 | 28 |
| v0.2 默认本地 | 6/37 | 6 | 25 |
| v0.2 本地 + Qwen3-VL | 24/37 | 12 | 1 |
| **v0.2 本地 + GUI-Owl** | **28/37** | **8** | **1** |

**专业软件的小图标仍容易指错。** 另测 ScreenSpot-Pro 的 64 张 Windows 专业软件截图，GUI-Owl 融合模式用英文指令命中 2 个，换中文命中 1 个。截图测试只提供像素和指令，实际窗口还可能提供辅助功能名称。请先悬停核对按钮，再决定是否操作。

## 开发与许可

[源码运行与测试](CONTRIBUTING.md) · [架构](docs/ARCHITECTURE.md) · [开发计划](docs/PLAN.md) · [第三方声明](THIRD_PARTY_NOTICES.md)

灵感来自 [OpenAI Skydive](https://openai.com/index/meet-skydive/)。SkyGuide 由社区独立开发，与 OpenAI 无隶属关系。原创代码和界面插画采用 [MIT 许可证](LICENSE)，第三方依赖与模型遵循各自许可。
