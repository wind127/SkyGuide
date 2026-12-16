<p align="center"><img src="docs/assets/logo.png" width="80" height="80" alt="SkyGuide paper plane"></p>

# SkyGuide

**See your screen. Guide your every step.**

[Download for Windows x64](https://github.com/wind127/SkyGuide/releases/latest/download/SkyGuide-win-x64.zip) · [Releases](https://github.com/wind127/SkyGuide/releases) · [中文](README.md) · [Evaluation](docs/EVALUATION.md)

SkyGuide is an open-source desktop tutor. Choose a window, ask how to do something and follow an arrow drawn over the application. As you work, the tutor checks the changed screen and updates the next step. You perform every action yourself.

![A practice lesson in which the user picks JPG and SkyGuide points back to PNG](docs/assets/practice.gif)

This animation uses the built-in practice canvas. The real window pipeline captures pixels and recognizes text. The practice canvas exposes its visible labels directly.

## Try it

Extract the whole ZIP and open `SkyGuide.exe`. The self-contained, unsigned build targets Windows 10 version 2004 or later on x64. Compare the ZIP against `SHA256SUMS` on the release page. The interface is in Simplified Chinese. You can ask questions in English.

| Control | Purpose |
| --- | --- |
| 跟着箭头导出一张插画 | Try the export exercise locally. Choose 导出, then PNG, then 导出为 PNG. Try JPG first to see a correction |
| 观察范围 → 窗口 | Choose a specific window. Use 显示器 only if you want to include a whole monitor and its notifications |
| 你的目标 | Enter `Find “Crop”`, `File → Export → PNG`, `Export as PDF` or `Turn on dark mode` |
| 开始指导 | Start and switch to the chosen window |
| 为什么？ / 重新观察 | Ask why or check the screen again |
| 朗读 / 连续对话 | Read one hint aloud or enable turn-by-turn voice conversation |
| 暂停 / 继续 / 结束 | Pause, resume or end the lesson |

**Ctrl + Alt + G** pauses or resumes. **Ctrl + Alt + Space** starts or cancels a voice question. Speech depends on installed Windows voices, recognition languages and audio devices. An optional Mandarin Paraformer pack runs locally.

## Guidance modes and privacy

Local mode uses bundled PP-OCRv4, optional Windows OCR, read-only accessibility names and a small planner for visible labels, common tasks and troubleshooting. Try quotes for exact labels, or use arrows to supply your own menu path.

For open questions and complex UI tasks, choose the gear icon, then OpenAI or a compatible Chat Completions server. Supply the full endpoint, model name and any required credential. Only loopback endpoints accept HTTP. For example, a local server can expose `http://127.0.0.1:8080/v1/chat/completions`. Use an image-capable model for icons. Clearing 向模型附加画面 keeps JPEGs out of requests. Recognized text and positions, the goal and recent dialogue are still included. A model may retain data or charge per request.

Screen and microphone access start only when requested. The application does not simulate keystrokes or clicks. It cancels stale observations and requires renewed authorization after 30 model requests. Keep private information out of the selected area. Sensitive-text detection can miss secrets. See [data boundaries](SECURITY.md).

## What has been tested

The Windows capture, OCR, local planning and annotation pipeline passed five state transitions in a controlled window, including recovery from an incorrect selection. Local guidance passed 72/72 generated screen checks. On a held-out set of 90 public ScreenSpot-v2 Windows instructions, the pixel-only local engine hit 34/53 text targets and 3/37 icon targets. It drew 9 incorrect pointers and abstained 44 times. Unlabeled icons are a significant limitation. Full measurements and reproduction commands are in the [evaluation report](docs/EVALUATION.md).

## Build and test

Install the .NET 10 SDK on Windows x64. From the repository root run the following in PowerShell.

```powershell
.\tools\Get-Ocr.ps1
.\tools\Verify.ps1 -Full
dotnet run --project src/SkyGuide.Desktop -c Release --no-build
.\tools\Publish.ps1
```

The full check uses generated images and the evaluator's own WPF windows, with no live microphone or cloud model. To run the platform-independent tests alone, use `dotnet test tests/SkyGuide.Tests -c Release`.

Original code and artwork are [MIT licensed](LICENSE). See [third-party notices](THIRD_PARTY_NOTICES.md) for model and runtime licenses. SkyGuide is an independent project inspired by [OpenAI Skydive](https://openai.com/index/meet-skydive/).
