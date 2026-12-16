# SkyGuide 如何决定下一步

应用把三件事分开处理。用户授权一个画面来源，识别层提取可见证据，指导层返回一条带可选位置的建议。执行动作始终由人完成。

## 一帧如何变成箭头

1. [MainWindow](../src/SkyGuide.Desktop/Views/MainWindow.xaml.cs) 收集观察范围、目标和数据授权。练习模式创建独立画布。本地窗口模式只保存选定的窗口句柄和进程标识。显示器模式还会检查控制面板能否从采集中排除。
2. [LiveLesson](../src/SkyGuide.Desktop/LiveLesson.cs) 由 WPF Dispatcher 驱动，每 230 毫秒尝试取一次样。上一轮捕获未完成时跳过这一轮。每次确认窗口仍存在、进程一致、未最小化，并检查前台焦点。
3. [WindowStream](../src/SkyGuide.Desktop/Platform/WindowStream.cs) 使用 Windows Graphics Capture 和 D3D11，只保留最近的帧。遇到不支持的窗口时，[兼容路径](../src/SkyGuide.Desktop/Platform/Capture.cs) 在工作线程调用同一窗口的 [PrintWindow](https://learn.microsoft.com/en-us/windows/win32/api/winuser/nf-winuser-printwindow)。用户选择显示器时才通过 GDI 读取指定矩形。进入分析的长边限制在 1920 像素以内。
4. [FrameSignal 和 FrameGate](../src/SkyGuide.Core/FrameSignal.cs) 比较稀疏的 BGR 样本。相邻的采样区域重叠，小开关跨过分界线时仍可识别。第一帧直接分析，此后至少稳定 175 毫秒，分析起点间隔至少 320 毫秒。持续动画最多等 2 秒就尝试新一轮。画面变化会撤掉旧箭头。
5. [LocalReader](../src/SkyGuide.Desktop/Platform/LocalReader.cs) 默认校验并使用 PP-OCRv4。检测器每次重算文字区域，识别器通过 CTC 解码。同一会话仅缓存上一帧的识别输入摘要和文字，输入完全一致时复用文字。失焦、暂停、结束均清空缓存。可选 Windows OCR。只在本地窗口指导时，[ControlReader](../src/SkyGuide.Desktop/Platform/ControlReader.cs) 还会并行读取可见控件名称和边界，帮助定位带辅助功能名称的图标。它不读取输入值或调用控件。OCR 完成后最多再等 180 毫秒，辅助功能服务较慢时直接使用 OCR。常规标题栏另有一个严格的形状匹配器。
6. [CoachRouter](../src/SkyGuide.Core/CoachRouter.cs) 执行隐私检查。[LocalCoach](../src/SkyGuide.Core/LocalCoach.cs) 根据显式目标、菜单路径、当前错误、可见控件和任务的完成证据给出一步。用户启用外部模型时，默认仍会优先处理有明确依据的常用步骤。其余问题由 [VisionCoach](../src/SkyGuide.Core/VisionCoach.cs) 按当前问题和最近对话组织一次请求。
7. [LessonSession](../src/SkyGuide.Core/LessonSession.cs) 给每次观察一个序号和取消令牌。下一帧、追问、暂停、结束都会使旧序号失效。请求返回后还要再次检查当前窗口和序号。即使服务没有响应取消，过期建议也不会替换新结果。
8. [Annotation](../src/SkyGuide.Core/Geometry.cs) 将归一化框映射到屏幕像素，再换算为 WPF 逻辑像素。四个候选位置会避开目标和助手面板。空间太小时只画框。独立的 [透明窗口](../src/SkyGuide.Desktop/Views/Overlay.cs) 使用不激活、分层与鼠标穿透样式，文字与箭头由 [GuideInk](../src/SkyGuide.Desktop/Views/GuideInk.cs) 绘制。

## 本机图标定位

[IconReader](../src/SkyGuide.Desktop/Platform/IconReader.cs) 从中英文请求提取目标，核对可访问名称、可见文字和标题栏，必要时再找轮廓。[IconLocator](../src/SkyGuide.Core/IconLocator.cs) 对比归一化图形与 [IconAtlas](../src/SkyGuide.Desktop/Platform/IconAtlas.cs) 中的 Segoe 和 Lucide 模板。出现多个难以区分的候选时，本地匹配可以放弃指示。

选择图标增强后，[GrounderPack](../src/SkyGuide.Desktop/Platform/GrounderPack.cs) 校验本机模型、投影器和运行库。[LocalGrounder](../src/SkyGuide.Desktop/Platform/LocalGrounder.cs) 按需启动绑定回环地址的推理进程，使用临时凭据和 Windows 作业对象管理生命周期。[PointCoach](../src/SkyGuide.Core/PointCoach.cs) 只发送一张图与当前目标。模型只能回答 0 到 1000 之间的二维位置或空值，结果仍需检查。详见[图标评测](ICON_STUDY.md)。

## 开放式问答模型约定

协议使用 Chat Completions。每个请求只有系统消息和当前问题消息，无工具定义。用户消息含有限的上下文、识别出的标签和可选 JPEG。当前问题放在背景材料之后。启用结构化输出时，控件名称被限制在当前可见文字中，包含空值。

```json
{
  "kind": "step",
  "target": "导出",
  "title": "选择「导出」",
  "detail": "这里可以设置图片格式和保存位置。",
  "box": null
}
```

- `step` 提示下一步，`diagnose` 解释错误，`explain` 回答问题，`wait` 等待更多证据，`review` 请用户核对，`done` 提示已看到完成证据。
- 文字优先通过唯一匹配定位。模型对同名标签无法做唯一定位时不画框。仅在附图模式下，未标文字的图标可以返回 `[x, y, width, height]` 相对坐标，原点在图像左上。坐标仍须通过边界和面积检查。专门的问答请求只要求 `title` 和 `detail`。
- 只保留最近 4 轮问题和简短回答。请求间隔至少 2.8 秒。每批上限 30 次，连续三次因画面变化而中断会暂停。请求超时、不支持的返回结构、连接失败都会给用户明确反馈。
- [GuidancePolicy](../src/SkyGuide.Core/GuidancePolicy.cs) 是启发式检查，存在误判。详见 [数据边界](../SECURITY.md)。

## 语音

[Speech](../src/SkyGuide.Desktop/Platform/Speech.cs) 封装 Windows 桌面语音识别、合成与可选的 [Paraformer](../src/SkyGuide.Desktop/Platform/NeuralSpeech.cs)。增强模式通过 NAudio 读取 16 kHz 单声道 PCM，在内存中判断停顿，最长保留本轮 20 秒。暂停、取消和关闭都会撤销录音。每个异步事件必须匹配当前轮次。

[Dialogue](../src/SkyGuide.Core/Dialogue.cs) 管理关闭、聆听、等待回复、朗读四种状态。只有本轮回答自然朗读完毕，且用户仍处于连续对话时，才重新打开麦克风。它是逐轮语音交互。没有唤醒词，也没有常开监听。

## 可复现性

[单元测试](../tests/SkyGuide.Tests) 直接验证状态机、坐标和模型协议。[评测程序](../tests/SkyGuide.Eval) 复用生产代码，分别测量界面、窗口像素、连续变化、语音和可选模型。模拟画布、合成图和公开数据的成绩分别报告，见 [评测报告](EVALUATION.md)。
