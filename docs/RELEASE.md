# SkyGuide v0.1.0

**See your screen. Guide your every step.**

面向 Windows x64 的首个公开版本。打开「跟着箭头导出一张插画」试用，在练习画布故意选一次 JPG，就能看到助手如何纠正步骤。你也可以选择自己的软件窗口，让助手在界面上直接标出下一步。

## 安装和试用

1. 下载下面的 **SkyGuide-win-x64.zip**，完整解压，保留 `models` 目录。
2. 双击 `SkyGuide.exe`。适用于 Windows 10 版本 2004 及以上，包含 .NET 运行时和中英文 PP-OCRv4 模型。
3. 点击首页练习，或选择窗口、输入目标、点击「开始指导」并切回目标软件。用 **Ctrl + Alt + G** 暂停和继续，**Ctrl + Alt + 空格** 语音提问。

此版本未经代码签名。请核对下载地址和 `SHA256SUMS`。可在下载目录的 PowerShell 里执行 `Get-FileHash .\SkyGuide-win-x64.zip -Algorithm SHA256`。

## 能力和限制

- 本地文字定位、菜单路径、常见错误诊断、鼠标穿透标注和三项交互练习。
- Windows 本机语音输入与朗读，可选下载约 82 MB 的增强中文语音包。连续对话按轮次进行。
- 可选 OpenAI 或兼容 Chat Completions 的服务。仅在明确授权后发送内容。优先在本机处理常用步骤。
- 陌生图标是主要短板。公开 Windows 留出集离线定位命中文字 34/53、图标 3/37。单个窗口可能看不到独立弹窗。请核对建议后亲自操作。

[使用手册](https://github.com/wind127/SkyGuide/blob/v0.1.0/docs/USER_GUIDE.md) · [完整评测](https://github.com/wind127/SkyGuide/blob/v0.1.0/docs/EVALUATION.md) · [隐私说明](https://github.com/wind127/SkyGuide/blob/v0.1.0/SECURITY.md)

**English** · Extract the whole ZIP and open `SkyGuide.exe`. This unsigned x64 build includes the runtime and local OCR. It has a Simplified Chinese UI and accepts English goals. [Read the English quick start](https://github.com/wind127/SkyGuide/blob/v0.1.0/README.en.md).
