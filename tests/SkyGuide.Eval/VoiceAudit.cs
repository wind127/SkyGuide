using System.Diagnostics;
using System.IO;
using NAudio.Wave;
using SkyGuide.Core;
using SkyGuide.Desktop.Platform;

namespace SkyGuide.Eval;

internal static class VoiceAudit
{
    private static readonly string[] Chinese =
    [
        "打开设置", "打开文件", "怎么打开深色模式", "下一步", "为什么", "怎么导出图片", "检查网络连接",
        "暂停指导", "再说一次", "停止指导", "帮我找到图片格式", "怎么更改保存位置",
        "教我把背景颜色换成蓝色", "这个错误是什么意思", "怎么把图片保存到桌面", "为什么无法连接服务器",
        "怎样放大这个窗口", "如何在文档里面插入表格", "我想调整照片的亮度", "请告诉我如何修改字体大小"
    ];

    public static async Task Download(Report report)
    {
        var watch = Stopwatch.StartNew();
        var progress = new Progress<int>(n => { if (n % 10 == 0) Console.WriteLine($"Downloading {n}%"); });
        await NeuralSpeech.DownloadAsync(report.Folder, progress, default);
        using var recognizer = new NeuralSpeech();
        _ = recognizer.Transcribe(new float[Utterance.Rate], Utterance.Rate, report.Folder);
        report.Record("Voice package", "Paraformer", "valid hashes + native inference", "verified", true, watch.Elapsed.TotalMilliseconds);
    }

    public static void Run(Report report, string? folder)
    {
        var installed = Speech.Installed().Where(r => r.Culture.TwoLetterISOLanguageName is "zh" or "en").ToList();
        if (installed.Count == 0) { report.Note("No supported Windows speech recognizer installed. Speech tests skipped."); return; }
        using var neural = new NeuralSpeech();
        foreach (var info in installed)
        {
            bool en = info.Culture.TwoLetterISOLanguageName == "en";
            var phrases = en ? new[] { "Open settings", "Open file", "Turn on dark mode", "Check connection", "Export image",
                "Repeat", "Next step", "Why", "Pause guidance", "Stop guidance", "How do I change the font size?" } : Chinese;
            using var speaker = Speech.MakeSpeaker(en);
            using var listener = Speech.MakeRecognizer(info);
            report.Environment["Speech " + info.Culture.Name] = speaker.Voice.Name + " → " + info.Description;
            for (int i = 0; i < phrases.Length; i++)
            {
                string phrase = phrases[i];
                string group = i < 10 ? "commands" : "free questions";
                using var stream = new MemoryStream();
                speaker.SetOutputToWaveStream(stream);
                var clock = Stopwatch.StartNew();
                speaker.Speak(phrase);
                speaker.SetOutputToNull();
                report.Record("Windows TTS", phrase, "PCM", stream.Length.ToString() + " bytes", stream.Length > 4000,
                    clock.Elapsed.TotalMilliseconds);
                stream.Position = 0;
                clock.Restart();
                listener.SetInputToWaveStream(stream);
                var result = listener.Recognize(TimeSpan.FromSeconds(4));
                listener.SetInputToNull();
                report.Record("Windows ASR " + info.Culture.Name + " " + group, phrase, phrase,
                    result?.Text ?? "(none)", GuidancePolicy.Fold(result?.Text ?? "") == GuidancePolicy.Fold(phrase),
                    clock.Elapsed.TotalMilliseconds, $"confidence {result?.Confidence:F3}");
                if (en || folder == null) continue;
                stream.Position = 0;
                using var reader = new WaveFileReader(stream);
                var audio = reader.ToSampleProvider();
                var samples = new float[reader.SampleCount];
                int count = audio.Read(samples, 0, samples.Length);
                clock.Restart();
                string decoded = neural.Transcribe(samples[..count], audio.WaveFormat.SampleRate, folder);
                report.Record("Paraformer " + group, phrase, phrase, decoded,
                    GuidancePolicy.Fold(decoded) == GuidancePolicy.Fold(phrase), clock.Elapsed.TotalMilliseconds);
            }
        }
        report.Note("Synthetic speech only. TTS checks in-memory WAV output. ASR counts whole-utterance matches after removing punctuation, spaces and case. No microphone or speakers used. Commands are in the Windows grammar, free questions are held out.");
    }
}
