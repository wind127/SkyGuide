using System.Windows;

namespace SkyGuide.Desktop;

public partial class App : Application
{
    protected override void OnExit(ExitEventArgs e)
    {
        Platform.LocalGrounder.FinishShutdown();
        base.OnExit(e);
    }

    protected override async void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        if (e.Args.Contains("--self-test"))
        {
            ShutdownMode = ShutdownMode.OnExplicitShutdown;
            int code;
            try
            {
                int voiceIndex = Array.IndexOf(e.Args, "--voice-pack");
                string? voicePath = voiceIndex < 0 ? null : e.Args[voiceIndex + 1];
                code = await StartupCheck.Run(e.Args.Contains("--require-ocr-pack"), voicePath);
            }
            catch (Exception error)
            {
                Console.Error.WriteLine(error.GetType().Name);
                code = 1;
            }
            Shutdown(code);
            return;
        }
        MainWindow = new Views.MainWindow();
        MainWindow.Show();
    }
}
