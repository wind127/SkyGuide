using System.Runtime.InteropServices.WindowsRuntime;
using SkyGuide.Core;
using Windows.Globalization;
using Windows.Graphics.Imaging;
using Windows.Media.Ocr;
using Region = SkyGuide.Core.Box;

namespace SkyGuide.Desktop.Platform;

internal sealed class ScreenReader
{
    private readonly OcrEngine? _engine;
    public string Language => _engine?.RecognizerLanguage.LanguageTag ?? "";
    public static string[] Languages => OcrEngine.AvailableRecognizerLanguages.Select(l => l.LanguageTag).ToArray();

    public ScreenReader(string? language = null)
    {
        if (!string.IsNullOrWhiteSpace(language))
            _engine = OcrEngine.TryCreateFromLanguage(new Language(language));
        _engine ??= OcrEngine.TryCreateFromUserProfileLanguages();
        if (_engine == null && OcrEngine.AvailableRecognizerLanguages.FirstOrDefault() is { } installed)
            _engine = OcrEngine.TryCreateFromLanguage(installed);
    }

    public async Task<IReadOnlyList<Label>> ReadAsync(Pixels frame, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        if (_engine == null)
            throw new CoachException("没有可用的 Windows OCR 语言包。请在系统的语言选项中安装文字识别组件。");
        using var image = SoftwareBitmap.CreateCopyFromBuffer(frame.Bgra.AsBuffer(), BitmapPixelFormat.Bgra8,
            frame.Width, frame.Height, BitmapAlphaMode.Ignore);
        var result = await _engine.RecognizeAsync(image).AsTask(token);
        var found = new List<Label>();
        var viewport = new Region(0, 0, frame.Width, frame.Height);
        foreach (var line in result.Lines)
        {
            // Windows sometimes groups an entire toolbar as one line. Split only at control-sized gaps.
            string text = "";
            Region range = default;
            void Emit()
            {
                var box = range.Intersect(viewport).RelativeTo(viewport);
                if (text.Length > 0 && text.Length <= 240 && box.IsUnit)
                    found.Add(new(text, box));
                text = "";
                range = default;
            }
            foreach (var word in line.Words)
            {
                var r = word.BoundingRect;
                var b = new Region(r.X, r.Y, r.Width, r.Height);
                if (!b.IsValid || string.IsNullOrWhiteSpace(word.Text)) continue;
                if (range.IsValid && b.X - range.Right > Math.Max(10, .85 * Math.Max(b.Height, range.Height))) Emit();
                if (text.Length > 0 && IsLatin(text[^1]) && IsLatin(word.Text[0])) text += " ";
                text += word.Text.Trim();
                range = range.IsValid ? Union(range, b) : b;
            }
            Emit();
        }
        return found;
    }

    private static bool IsLatin(char c) => c < 128 && char.IsLetterOrDigit(c);

    private static Region Union(Region a, Region b)
    {
        var x = Math.Min(a.X, b.X);
        var y = Math.Min(a.Y, b.Y);
        return new(x, y, Math.Max(a.Right, b.Right) - x, Math.Max(a.Bottom, b.Bottom) - y);
    }
}
