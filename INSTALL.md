# 安装 SkyGuide

需要 Windows 10 版本 2004 或更高版本，含 Windows 11，x64 架构。**普通用户只需一个 ZIP**。无需管理员权限、Python、单独安装 .NET、注册账号或填写密钥。

## 让 AI 一键部署

复制这句话，交给能在这台 Windows 电脑上下载文件和启动应用的 AI 助手。

```text
从 https://github.com/wind127/SkyGuide 下载最新版，校验 SHA-256 后解压启动。
```

[打开带复制按钮的主页](https://wind127.github.io/SkyGuide/#install)

## 自己安装

1. [下载 Windows 便携版](https://github.com/wind127/SkyGuide/releases/latest/download/SkyGuide-win-x64.zip)。社区构建未签名，建议按下方说明核对校验值。
2. 右键 ZIP，选 **全部解压**。保留 `models` 和 `licenses` 文件夹。
3. 双击 **`SkyGuide.exe`**。看到「开始指导」和三个练习就可以用了。先试「切换深色模式」，按蓝色箭头找齿轮。

[使用自己的窗口](docs/USER_GUIDE.md) · [直接体验网页练习](https://wind127.github.io/SkyGuide/#demo)

<details>
<summary>安装时如何核对 SHA-256</summary>

在下载目录打开 PowerShell，运行下面一行。

```powershell
Get-FileHash -LiteralPath .\SkyGuide-win-x64.zip -Algorithm SHA256
```

将结果与[同一版本发布页](https://github.com/wind127/SkyGuide/releases/latest)的 `SHA256SUMS` 中整串 64 位字符比较，忽略大小写。不一致时请停止安装。校验用于发现下载损坏和拿错文件，不能替代发布者签名。遇到系统拦截时请核对来源和本机策略，无需关闭安全功能。

</details>

<details>
<summary>给使用 PowerShell 的用户和部署助手</summary>

请使用 `wind127/SkyGuide` 最新稳定版的 `SkyGuide-win-x64.zip` 和 `SHA256SUMS`，两个附件来自同一个版本。请勿使用 GitHub 自动生成的 Source code 压缩包作为安装包。

如果已有此仓库的源码，在仓库根目录阅读 [tools/Install.ps1](tools/Install.ps1) 后可以用一个命令下载、校验、解压并打开。

```powershell
.\tools\Install.ps1
```

可选 `-NoStart` 只安装并输出可执行文件路径。脚本默认使用当前用户的 `%LOCALAPPDATA%\Programs\SkyGuide`，每个包放入单独目录。重复运行时校验已有文件。若原目录已有其他内容，请使用 `-Destination` 指定新目录。

离线电脑可先从其他设备复制两个发布附件，在已有源码的目录运行以下命令。

```powershell
.\tools\Install.ps1 -Archive .\SkyGuide-win-x64.zip -ChecksumFile .\SHA256SUMS -NoStart
```

到启动首页为止。无需改执行策略、替用户授权捕获、打开麦克风、填写密钥或下载可选模型。脚本不会创建开机启动项。构建源码和测试的命令见[贡献指南](CONTRIBUTING.md)。

</details>

## 需要时再加装

| 想做的事 | 去哪里开 |
| --- | --- |
| 找文字按钮、识别常见无字图标、做练习 | 默认已可用 |
| 让本机视觉模型找陌生图标 | 首页齿轮 → 图标增强 · 本机模型 → 选 GUI-Owl 或 Qwen3-VL → 下载图标增强包 → 应用设置。每种约 1.58 GB，可选 Vulkan 加速 |
| 增强普通话转写 | 首页齿轮 → 下载增强语音包，约 82 MB |
| 开放式软件教学 | [配置可用的视觉服务](docs/USER_GUIDE.md#配置一个模型)，按需授权，服务商可能收费 |

## 更新或卸载

**更新**时先退出旧版，在新文件夹解压新版，再打开新目录里的 `SkyGuide.exe`。两个版本可以分开放置。

**卸载**时退出程序，移除自己解压的文件夹。使用脚本安装时，安装目录和下载缓存位于 `%LOCALAPPDATA%\Programs\SkyGuide`。可选模型位于 `%LOCALAPPDATA%\SkyGuide\models`。只在不再使用这些模型时移除相应文件。
