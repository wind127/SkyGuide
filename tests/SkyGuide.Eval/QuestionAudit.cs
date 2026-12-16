using System.Diagnostics;
using System.Net.Http;
using SkyGuide.Core;
using SkyGuide.Desktop.Platform;

namespace SkyGuide.Eval;

/// <summary>Real local inference on synthetic application screens. Keyword checks are deliberately narrow.</summary>
internal static class QuestionAudit
{
    private sealed record Question(string Scene, string FollowUp, string[] Expected);
    private static readonly Question[] Questions =
    [
        new("format", "图片背景需要透明，PNG 和 JPG 有什么区别？", ["png", "透明"]),
        new("format", "为什么 JPG 压缩后画面可能会变模糊？", ["有损"]),
        new("file-menu", "Windows 软件里撤销上一步常用的快捷键是什么？", ["ctrlz"]),
        new("settings", "深色模式有什么作用？", ["深色"]),
        new("connection", "解释一下这个报错，重试之前应该检查什么？", ["网络"]),
        new("disk-full", "为什么保存不成功？结合画面解释一下。", ["空间"]),
        new("en-export", "What does PDF stand for?", ["portabledocumentformat"]),
        new("en-quote", "What is the difference between Crop and Resize?", ["crop", "resize"]),
        new("en-menu", "What keyboard shortcut usually saves a file on Windows?", ["ctrls"]),
        new("en-retry", "What does this error mean and what should I check first?", ["connect"])
    ];

    public static async Task Run(Report report, string? url, string? name, bool ocrOnly)
    {
        var config = new VisionOptions(url ?? throw new ArgumentException("Use --model-url with a loopback Chat Completions service."),
            name ?? "local", Environment.GetEnvironmentVariable("SKYGUIDE_EVAL_KEY") ?? "", !ocrOnly);
        if (!config.Endpoint.IsLoopback) throw new ArgumentException("Only loopback models are allowed for this test.");
        report.Environment["Model"] = config.Model + (ocrOnly ? " (OCR only)" : " (image + OCR)");
        var reader = new LocalReader(null);
        using var http = new HttpClient(new HttpClientHandler { AllowAutoRedirect = false, UseCookies = false })
            { Timeout = TimeSpan.FromSeconds(45) };
        var coach = new VisionCoach(http, config);
        var router = new CoachRouter();
        foreach (var test in Questions)
        {
            var screen = ScreenAudit.Cases.Single(c => c.Id == test.Scene);
            var pixels = ScreenAudit.Render(screen, 1);
            var labels = await Task.Run(() => reader.ReadAsync(pixels, default));
            var scene = new Scene(labels, ocrOnly ? null : pixels.Jpeg());
            var initial = new Lesson(screen.Goal);
            var previous = await new LocalCoach().AdviseAsync(initial, scene, default);
            var lesson = initial with { Question = test.FollowUp, Previous = previous, History = [new(initial.Goal, previous.Spoken)] };
            var time = Stopwatch.StartNew();
            string expected = string.Join(" + ", test.Expected);
            try
            {
                var local = await router.TryLocalAsync(lesson, scene, true, true, default);
                var response = local ?? await coach.AdviseAsync(lesson, scene, default);
                var answer = GuidancePolicy.Fold(response.Spoken);
                bool ok = local == null && response.Kind == GuideKind.Explain && response.Target == null && test.Expected.All(answer.Contains);
                report.Record("Model Q&A", test.FollowUp, expected, response.Kind.ToString(), ok, time.Elapsed.TotalMilliseconds,
                    response.Spoken);
            }
            catch (Exception ex) when (ex is CoachException or HttpRequestException or OperationCanceledException)
            {
                report.Record("Model Q&A", test.FollowUp, expected, ex.GetType().Name, false, time.Elapsed.TotalMilliseconds);
            }
        }
        report.Note("Ten scripted follow-ups use the actual configured model. A pass requires an explanation without a pointer and all predeclared substrings. This checks key terms, not factual accuracy or tutoring quality. Full replies are included for review.");
    }
}
