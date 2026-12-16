# 参与 SkyGuide

优先把遇到的问题变成可以公开复现的小例子。比如两个同名按钮、弹窗盖住目标、错误提示出现、语音识别后用户改变主意。请用人造内容，不要附上工作屏幕、密钥、录音或私人对话。

## 本地开发

Windows x64，.NET 10 SDK，PowerShell 5.1 或更高版本。请在仓库根目录执行。

```powershell
.\tools\Get-Ocr.ps1
.\tools\Verify.ps1
dotnet run --project src/SkyGuide.Desktop -c Release --no-build
```

`Get-Ocr.ps1` 通过 Windows 自带的 `curl.exe` 获取两个固定版本的模型并校验 SHA-256。无需额外的 Python 环境即可构建和运行应用。若只运行规则和状态机测试，可以在具有 .NET 10 SDK 的环境中执行 `dotnet test tests/SkyGuide.Tests -c Release`。

## 改动应该附带什么

- 修复定位时，补充正确目标和容易混淆的干扰项。没有足够信息时允许拒绝指示，需要验证它没有画出错误的箭头。
- 修改观察流程时，覆盖暂停、切到其他窗口、目标窗口关闭和过期回复。不要在窗口采集失败时自动改用更大的观察范围。
- 加入模型服务时，说明实际发送的数据、是否含图、请求次数和取消行为。保留用户显式授权，禁止给模型提供自动操作电脑的执行接口。
- 修改语音逻辑时，检查权限失败、取消、重复按键、低置信度和结束后的回调。自动测试使用内存中的音频。
- 不要将第三方评测图像、模型权重、真实日志或本机凭据提交到 Git。外部数据集的测试部分用于报告，开发和调试使用开发部分，避免加入只针对某个样本编号或固定坐标的规则。
- 依赖版本变化时更新对应 `packages.lock.json` 和 [第三方声明](THIRD_PARTY_NOTICES.md)。单文件发布使用独立的临时锁文件。

## 交付前检查

```powershell
.\tools\Verify.ps1 -Full
.\tools\Publish.ps1
```

完整评测需要一个可以渲染普通窗口的 Windows 桌面。测试会短暂显示不抢焦点的测试窗口，只读取测试程序自己的窗口。它不会控制其他程序、录制麦克风或通过扬声器播放声音。请阅读 [评测方法](docs/EVALUATION.md) 了解可选的语音、模型和外部基准测试。

改动图标定位时，请对照[图标评测协议](docs/ICON_STUDY.md)区分开发样本和报告样本。改动便携安装脚本时可以单独运行 `.\tools\Test-Install.ps1`。网页演示的 11 帧从内置练习生成。修改主页后，在安装了 Edge 和 Node.js 的 Windows 环境检查窄屏、键盘、故意选错和复制提示词。

```powershell
npm install --prefix .tools/site --ignore-scripts --no-audit --no-fund --save-exact playwright-core@1.56.1
$env:NODE_PATH = (Resolve-Path .tools/site/node_modules).Path
node tools/check-site.cjs artifacts/site
```

提交 PR 时简述用户可见的变化、测试环境、通过与未通过的检查。涉及 UI 时可附内置练习的截图。贡献代码采用本项目的 [MIT 许可](LICENSE)。敏感问题按 [安全说明](SECURITY.md) 报告。
