using System.Globalization;
using System.Text;
using System.Windows;
using SkyGuide.Desktop.Platform;

namespace SkyGuide.Eval;

internal static class Program
{
    [STAThread]
    public static int Main(string[] args)
    {
        CultureInfo.DefaultThreadCurrentCulture = CultureInfo.InvariantCulture;
        Console.OutputEncoding = Encoding.UTF8;
        var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
        app.Startup += async (_, _) =>
        {
            int code = 0;
            try { code = await Evaluate(args); }
            catch (Exception ex)
            {
                Console.Error.WriteLine(ex);
                code = 1;
            }
            finally { app.Shutdown(code); }
        };
        return app.Run();
    }

    private static async Task<int> Evaluate(string[] args)
    {
        string? Option(string key) => Array.IndexOf(args, key) is var i && i >= 0 && i + 1 < args.Length ? args[i + 1] : null;
        string suite = Option("--suite") ?? "all";
        var report = new Report(Option("--out") ?? "artifacts/eval");
        report.Environment["Platform"] = $"Windows {Environment.OSVersion.Version} · .NET {Environment.Version} · {Environment.ProcessorCount} logical processors";
        report.Environment["Windows OCR"] = string.Join(", ", ScreenReader.Languages);
        report.Environment["Local reader"] = LocalReader.Installed ? LocalReader.EnhancedName : "Windows OCR";
        Application.Current.Resources = new ResourceDictionary
        {
            Source = new Uri("/SkyGuide;component/Views/Theme.xaml", UriKind.Relative)
        };
        if (suite is "voice" or "all") VoiceAudit.Run(report, Option("--voice-path"));
        if (suite == "get-voice")
        {
            if (Option("--out") == null) throw new ArgumentException("Specify the voice model folder with --out.");
            await VoiceAudit.Download(report);
        }
        if (suite is "desktop" or "all") await DesktopAudit.Run(report);
        if (suite is "pipeline" or "all") await PipelineAudit.Run(report);
        if (suite is "screen" or "all") await ScreenAudit.Run(report, Option("--model-url"), Option("--model-name"), args.Contains("--ocr-only"), Option("--ocr-path"));
        if (suite == "ocr-study") await OcrStudy.Run(report);
        if (suite == "icons")
            await PointAudit.Run(report, Option("--input"), Option("--split") ?? "dev", Option("--model-url"),
                Option("--model-name"), args.Contains("--hybrid-only"), args.Contains("--resume"), args.Contains("--inspect"),
                Option("--provider"), Option("--model-folder") ?? ".local/grounders", Option("--resolution") ?? "standard",
                args.Contains("--vulkan"));
        if (suite == "screenspot")
        {
            if (args.Contains("--model-url")) throw new ArgumentException("The public benchmark is local-only.");
            await ScreenSpotAudit.Run(report, Option("--input") ?? ".local/screenspot", Option("--split") ?? "dev",
                args.Contains("--inspect"));
        }
        if (suite is "workbench" or "all") await WorkbenchAudit.Run(report);
        if (suite == "cache-study") await CacheStudy.Run(report);
        if (suite == "questions") await QuestionAudit.Run(report, Option("--model-url"), Option("--model-name"), args.Contains("--ocr-only"));
        if (suite == "showcase") await Showcase.Run(report);
        if (suite == "web-demo") await WebDemo.Run(report);
        if (suite is "icon-lab" or "all") await IconLab.Run(report);
        if (suite is "pack-check" or "pack-ranges")
            await GrounderAudit.Run(report, Option("--model-folder") ?? ".local/grounders", suite == "pack-ranges");
        if (suite is "temporal" or "all") TemporalAudit.Run(report);
        if (args.Contains("--strict")) report.Enforce(suite);
        report.Save();
        return report.Failed || report.Samples.Count == 0 ? 1 : 0;
    }
}
