# Third-party notices

SkyGuide's original source and artwork are provided under the [MIT license](LICENSE). The following components retain their own copyright and license terms.

## Windows distribution

| Component | Purpose | License and notices |
| --- | --- | --- |
| [.NET and WPF](https://github.com/dotnet/runtime), [Windows Desktop](https://github.com/dotnet/wpf), [System.Speech](https://www.nuget.org/packages/System.Speech), System.Numerics.Tensors | Self-contained runtime, desktop and speech APIs | Microsoft and contributors, [MIT](licenses/DotNet.txt), [Windows Desktop](licenses/WindowsDesktop.txt), [runtime notices](licenses/DotNet-Notices.txt), [speech notices](licenses/Speech-Notices.txt) |
| [C#/WinRT](https://github.com/microsoft/CsWinRT) and Windows SDK projections | Windows interoperability | Microsoft, [MIT](licenses/WinRT.txt) |
| [NAudio.Core and NAudio.WinMM](https://github.com/naudio/NAudio) 2.2.1 | Optional microphone input | Mark Heath and contributors, [MIT](licenses/NAudio.txt) |
| [sherpa-onnx](https://github.com/k2-fsa/sherpa-onnx) 2.0.4 | C# bindings and native Windows x64 speech runtime | k2-fsa and contributors, [Apache-2.0](licenses/sherpa-onnx.txt) |
| [ONNX Runtime](https://github.com/microsoft/onnxruntime) | Local neural inference. Managed package 1.28.0, native library supplied by the Windows sherpa-onnx package | Microsoft and contributors, [MIT](licenses/ONNX-Runtime.txt) and [third-party notices](licenses/ONNX-Runtime-Notices.txt) |

The exact direct and transitive NuGet versions are listed in the project lock files and [the desktop project](src/SkyGuide.Desktop/SkyGuide.Desktop.csproj).

## OCR models

The portable archive contains the Chinese mobile PP-OCRv4 text detector and recognizer in ONNX format. They were converted from [PaddleOCR](https://github.com/PaddlePaddle/PaddleOCR) by [RapidOCR](https://github.com/RapidAI/RapidOCR) and distributed by [RapidAI](https://www.modelscope.cn/models/RapidAI/RapidOCR). The upstream weights are copyright Baidu and/or the applicable PaddleOCR rights holders. RapidOCR conversion and packaging components are copyright the RapidOCR Authors. The models use [Apache-2.0](licenses/Apache-2.0.txt). See the [original model license and attribution notice](licenses/RapidOCR-Models.md).

SkyGuide copies the following files without changing their bytes. Only the local filenames change. The text recognition alphabet is read from the model metadata. The [download script](tools/Get-Ocr.ps1) uses the v3.10.0 distribution and checks SHA-256.

| Upstream file | Installed name | SHA-256 |
| --- | --- | --- |
| ch_PP-OCRv4_det_mobile.onnx | models/ocr/det.onnx | `d2a7720d45a54257208b1e13e36a8479894cb74155a5efe29462512d42f49da9` |
| ch_PP-OCRv4_rec_mobile.onnx | models/ocr/rec.onnx | `48fc40f24f6d2a207a2b1091d3437eb3cc3eb6b676dc3ef9c37384005483683b` |

## Optional downloads and evaluation

- The [Paraformer Chinese small model](https://huggingface.co/csukuangfj/sherpa-onnx-paraformer-zh-small-2024-03-09) is fetched separately when the user requests it. Its [model documentation](https://k2-fsa.github.io/sherpa/onnx/pretrained_models/offline-paraformer/paraformer-models.html) and upstream terms apply.
- The Windows release excludes the .NET SDK, test runner, generative model weights, llama.cpp server, API keys and third-party services. Evaluation results include generated replies from the models specified in the evaluation notes. The test suite uses xUnit and Microsoft.NET.Test.Sdk.
- Windows, Microsoft, OpenAI and other product names belong to their respective owners. SkyGuide is an independent project.
