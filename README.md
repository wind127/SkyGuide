# SkyGuide

<p align="center">
  <strong>English</strong> ·
  <a href="README.zh-CN.md">简体中文</a> ·
  <a href="https://wind127.github.io/SkyGuide/#demo"><strong>Try it in your browser</strong></a> ·
  <a href="#install"><strong>Download and verify for Windows</strong></a> ·
  <a href="docs/EVALUATION.md">Benchmarks</a>
</p>

**Teaching someone to export a PNG?** If they pick JPG, this Windows screen tutor points an arrow at the setting to change. The learner keeps control of the mouse and follows the next step on screen.

[![The built-in export lesson across five states. Choosing JPG triggers an orange correction arrow back to PNG.](docs/assets/practice.gif)](https://wind127.github.io/SkyGuide/?demo=export#demo)

*Captured from the desktop app's built-in practice canvas. The browser walkthrough replays those frames without viewing your screen or creating files.*

<a id="install"></a>
<a id="get-started"></a>

## Quick start

**Windows 10 (version 2004+) or Windows 11, x64.** The v0.2.1 ZIP uses Simplified Chinese. Current source builds use the Windows display language for the main panel (Chinese or English). Set `$env:SKYGUIDE_LANGUAGE = "en"` or `"zh-CN"` in PowerShell before launching to override it. Choose **Window** or **Display**, check the destination and data types before consenting, then use **Start guidance**, **Pause**, **Resume** and **Stop**. Settings and the practice canvas still use Chinese. Both languages work for requests. The built-in lesson needs no admin rights, separate .NET installation, screen sharing or API key. Paste this into a coding assistant on Windows.

```text
Follow the Quick start at https://github.com/wind127/SkyGuide on Windows, verify the unsigned ZIP against SHA256SUMS from the same release, stop on any mismatch, then extract it into a new folder, open SkyGuide.exe and verify that the built-in export lesson opens without sharing my screen.
```

**1. Download both files.** Community builds are unsigned. Save [SkyGuide-win-x64.zip](https://github.com/wind127/SkyGuide/releases/download/v0.2.1/SkyGuide-win-x64.zip) and [SHA256SUMS](https://github.com/wind127/SkyGuide/releases/download/v0.2.1/SHA256SUMS) from [v0.2.1](https://github.com/wind127/SkyGuide/releases/tag/v0.2.1) in the same empty folder.

**2. Verify before extracting.** Open PowerShell in that folder and run the whole block. Stop if you see an error or the result is missing.

```powershell
& {
    $zip = 'SkyGuide-win-x64.zip'
    $line = (Get-Content -LiteralPath .\SHA256SUMS -Raw -ErrorAction Stop).Trim()
    if ($line -notmatch '^([0-9a-f]{64})\s+\*?SkyGuide-win-x64\.zip$') { throw 'Check SHA256SUMS' }
    $expected = $Matches[1]
    if ((Get-FileHash -LiteralPath $zip -Algorithm SHA256 -ErrorAction Stop).Hash -ne $expected) { throw 'SHA-256 mismatch' }
    'SHA-256 OK'
}
```

**3. Only after `SHA-256 OK`**, extract all files to a new folder and open **`SkyGuide.exe`**. Choose **跟着箭头导出一张插画** (practice export) → **导出** (export) → **JPG**. Look for **请把 JPG 改为 PNG** (change JPG to PNG) and an orange arrow. Choose **PNG** → **导出为 PNG** to finish the exercise.

[Browser walkthrough](https://wind127.github.io/SkyGuide/?demo=export#demo) · [Latest release](https://github.com/wind127/SkyGuide/releases/latest) · [Installation, update and uninstall](INSTALL.md)

<p align="center">
  <a href="#what-runs-on-your-pc"><img src="https://img.shields.io/badge/privacy-local--first-007f72?style=flat-square" alt="Local-first"></a>
  <a href="#install"><img src="https://img.shields.io/badge/platform-Windows%20x64-3265bc?style=flat-square" alt="Windows x64"></a>
  <a href="https://github.com/wind127/SkyGuide/releases/latest"><img src="https://img.shields.io/badge/release-v0.2.1-2b7a4b?style=flat-square" alt="Release v0.2.1"></a>
  <a href="LICENSE"><img src="https://img.shields.io/badge/license-MIT-536579?style=flat-square" alt="MIT license"></a>
</p>

## When it helps

| Situation | How SkyGuide helps | Try in browser |
| --- | --- | --- |
| **Learning an unfamiliar app** with outdated screenshots and unlabeled icons | Ask “Where is Settings?” and follow the arrow to the gear, then switch to dark mode | [Find the icon](https://wind127.github.io/SkyGuide/?demo=theme#demo) |
| **Coaching a teammate or family member** who keeps picking the wrong option | Let them click directly. Picking JPG by mistake moves the arrow to switch back to PNG | [Try a wrong choice](https://wind127.github.io/SkyGuide/?demo=export#demo) |
| **Blocked by an unexpected error** and unsure what to inspect first | Explains visible errors, points out connection checks and leaves the retry decision to you | [Handle a connection error](https://wind127.github.io/SkyGuide/?demo=network#demo) |

## Try a task in your own app

1. Open the app you want to learn and choose its window in SkyGuide. Type `Find "Crop"`, `Where is the undo button?` or `File → Export → PNG`.
2. Click **开始指导** (Start coaching) and switch back to your app. The overlay is click-through: as you act, SkyGuide clears outdated arrows and waits for the UI to settle before pointing next.
3. Press **Ctrl + Alt + Space** for voice input and **Ctrl + Alt + G** to pause or resume. You can also type, enable spoken guidance or use turn-based continuous conversation.

## What runs on your PC

| Coaching mode | Best for | Setup |
| --- | --- | --- |
| Default local coach | Finding labels, common icons, menu paths and common errors | Bundled OCR plus Windows accessibility names and icon shape matching |
| Local icon boost | Unresolved icon lookups via local **GUI-Owl** or **Qwen3-VL** | Settings → Icon Boost → download either model (~1.58 GB). Compatible GPUs use Vulkan; CPU inference may take tens of seconds |
| Open Q&A | Deeper explanations of domain workflows and errors | Configure an OpenAI or compatible vision endpoint (requires approval; may incur charges) |
| Mandarin speech pack | Improved Mandarin speech recognition | Optional ~82 MB local speech pack |

**Every click stays yours.** The overlay is click-through; SkyGuide has no interface for clicking, typing, submitting or executing commands for you. Everything stays local by default. Hide private information before approving any external vision call, and hover to check tooltips before clicking dense toolbars.

[User guide](docs/USER_GUIDE.md) · [Privacy & security](SECURITY.md) · [Report an issue](https://github.com/wind127/SkyGuide/issues)

## Benchmarks on real Windows screenshots

[Icon comparison study](docs/ICON_STUDY.md) · [Full benchmarks, failures and reproduction](docs/EVALUATION.md)

On 37 ScreenSpot-v2 Windows icon requests, enabling local **GUI-Owl** hit **28 of 37** targets, compared to **6 of 37** with the default unzipped coach.

| Coaching mode | Hits | Wrong pointers | Abstentions |
| --- | ---: | ---: | ---: |
| v0.1 local | 3/37 | 6 | 28 |
| v0.2 default local | 6/37 | 6 | 25 |
| v0.2 local + Qwen3-VL | 24/37 | 12 | 1 |
| **v0.2 local + GUI-Owl** | **28/37** | **8** | **1** |

**Small icons in dense professional apps remain hard.** On 64 separate ScreenSpot-Pro Windows screenshots, the GUI-Owl hybrid hit 2 targets with English instructions and 1 with Chinese instructions. Static screenshot tests only provide pixels and text, whereas live windows may also expose accessibility names. Always verify tooltips before acting.

## Development and license

[Source build and tests](CONTRIBUTING.md) · [Architecture](docs/ARCHITECTURE.md) · [Plan](docs/PLAN.md) · [Third-party notices](THIRD_PARTY_NOTICES.md)

Inspired by [OpenAI Skydive](https://openai.com/index/meet-skydive/). SkyGuide is an independent open-source project, unaffiliated with OpenAI. Original code and artwork are under the [MIT license](LICENSE); third-party software and models retain their own licenses.
