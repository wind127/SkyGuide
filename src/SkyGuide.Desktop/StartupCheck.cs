using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using SkyGuide.Core;
using SkyGuide.Desktop.Platform;
using SkyGuide.Desktop.Views;

namespace SkyGuide.Desktop;

internal static class StartupCheck
{
    // Used by the packaging script. Never attach to the desktop, listen to audio, or make a network request.
    public static async Task<int> Run(bool requirePack, string? voicePath)
    {
        if (requirePack && !LocalReader.Installed) return 2;
        var shell = new MainWindow();
        try
        {
            var content = (FrameworkElement)shell.Content;
            content.Measure(new Size(402, 800));
            content.Arrange(new Rect(new Point(), content.DesiredSize));
            if (content.ActualHeight < 400 || shell.Coaching.Visibility != Visibility.Collapsed) return 3;

            var sample = new Border
            {
                Background = Brushes.White,
                Child = new TextBlock
                {
                    Text = "Export", FontFamily = new FontFamily("Segoe UI"), FontSize = 32,
                    Foreground = Brushes.Black, VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center
                }
            };
            sample.Measure(new Size(400, 200));
            sample.Arrange(new Rect(0, 0, 400, 200));
            var bitmap = new RenderTargetBitmap(400, 200, 96, 96, PixelFormats.Pbgra32);
            bitmap.Render(sample);
            var image = Pixels.From(bitmap);
            var labels = await Task.Run(() => new LocalReader(null).ReadAsync(image, default));
            var guide = await new LocalCoach().AdviseAsync(new("Export PNG"), new(labels), default);
            if (guide.Target is not { } target || !target.Contains(.5, .5)) return 4;
            var ink = new GuideInk();
            ink.Set(guide, null);
            ink.Measure(new(400, 200));
            ink.Arrange(new(0, 0, 400, 200));
            bitmap.Render(ink);
            if (ink.Placement == null) return 5;
            // The release must include the vector resources and the pixel-only locator.
            if ((await IconAtlas.GetAsync(default)).Count < 100) return 6;
            var drawing = new DrawingVisual();
            using (var dc = drawing.RenderOpen())
            {
                dc.DrawRectangle(Brushes.White, null, new Rect(0, 0, 400, 200));
                dc.DrawRectangle(Brushes.Black, null, new Rect(288, 78, 24, 4));
                dc.DrawRectangle(Brushes.Black, null, new Rect(298, 68, 4, 24));
            }
            bitmap.Render(drawing);
            var scene = await IconReader.ReadAsync(new("Add"), Pixels.From(bitmap), [], [], default);
            if (scene.Icon == null || !scene.Icon.Bounds.Contains(.75, .4)) return 7;
            if (voicePath != null)
            {
                // Also exercise native library extraction, Unicode paths and the separate speech asset.
                using var recognizer = new NeuralSpeech();
                _ = recognizer.Transcribe(new float[Utterance.Rate], Utterance.Rate, voicePath);
            }
            return 0;
        }
        finally { shell.Close(); }
    }
}
