using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using SkyGuide.Desktop.Views;

namespace SkyGuide.Eval;

internal static class Showcase
{
    // Render only our own WPF controls. There is no desktop screenshot in the repository.
    public static async Task Run(Report report)
    {
        var main = new MainWindow();
        var practice = new PracticeWindow(Exercise.Export);
        var frames = new List<BitmapSource>();
        try
        {
            await Visuals.Offscreen(main);
            Visuals.Png(report.Folder, "start", Visuals.Render((FrameworkElement)main.Content, 1.5));
            await Visuals.Offscreen(practice);
            main.AttachPractice(practice);
            async Task Frame(string expected, string name)
            {
                for (int i = 0; i < 40 && !main.Headline.Text.Contains(expected); i++) await Task.Delay(50);
                await Visuals.Layout();
                if (!main.Headline.Text.Contains(expected) || main.Presented == null)
                    throw new InvalidOperationException("Missing live hint " + expected);
                var panel = Visuals.Render((FrameworkElement)main.Content, 1.5);
                var sample = Visuals.WithGuide(practice.RenderPractice().Bitmap(), main.Presented);
                var frame = Compose(sample, panel);
                frames.Add(frame);
                Visuals.Png(report.Folder, name, frame);
                report.Record("Showcase", expected, expected, main.Headline.Text, true, 0);
            }

            await Frame("导出", "overview");
            Visuals.Click(practice.ExportButton);
            await Frame("PNG", "format");
            Visuals.Click(practice.Jpg);
            await Frame("请把 JPG 改为 PNG", "correction");
            Visuals.Click(practice.Png);
            await Frame("导出为 PNG", "save");
            Visuals.Click(practice.Save);
            await Frame("完成", "done");
            Animate(Path.Combine(report.Folder, "practice.gif"), frames);
            Icon(report.Folder);
        }
        finally { main.Close(); }
    }

    private static BitmapSource Compose(BitmapSource scene, BitmapSource panel)
    {
        const int w = 1360, h = 640;
        var visual = new DrawingVisual();
        using (var dc = visual.RenderOpen())
        {
            dc.DrawRectangle(new LinearGradientBrush(Color.FromRgb(222, 237, 255),
                Color.FromRgb(177, 207, 248), 32), null, new(0, 0, w, h));
            void Place(BitmapSource image, double x, double y, double width)
            {
                var r = new Rect(x, y, width, width * image.PixelHeight / image.PixelWidth);
                for (int i = 18; i > 0; i--)
                {
                    var shadow = new Rect(x - i, y - i + 6, r.Width + i * 2, r.Height + i * 2);
                    dc.DrawRoundedRectangle(new SolidColorBrush(Color.FromArgb(2, 37, 63, 128)), null, shadow, 12 + i, 12 + i);
                }
                dc.PushClip(new RectangleGeometry(r, 12, 12));
                dc.DrawImage(image, r);
                dc.Pop();
            }
            Place(scene, 36, 36, 854);
            Place(panel, 922, 36, 402);
        }
        var bitmap = new RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32);
        bitmap.Render(visual);
        return bitmap;
    }

    private static void Animate(string path, IReadOnlyList<BitmapSource> frames)
    {
        var gif = new GifBitmapEncoder();
        foreach (var image in frames)
        {
            var meta = new BitmapMetadata("gif");
            meta.SetQuery("/grctlext/Delay", (ushort)205);
            meta.SetQuery("/grctlext/Disposal", (byte)1);
            gif.Frames.Add(BitmapFrame.Create(image, null, meta, null));
        }
        using var stream = new MemoryStream();
        gif.Save(stream);
        var data = stream.ToArray();
        // GIF89a Application Extension. Place the standard looping directive after the global palette.
        int offset = 13 + ((data[10] & 0x80) == 0 ? 0 : 3 * (2 << (data[10] & 7)));
        // Some WIC versions zero frame delays when converting BGRA to an indexed palette.
        // Walk GIF blocks, never compressed pixel bytes, and verify every frame has a delay.
        int count = 0, cursor = offset;
        while (cursor < data.Length && data[cursor] != 0x3b)
        {
            byte block = data[cursor++];
            if (block == 0x21)
            {
                if (data[cursor++] == 0xf9)
                {
                    data[cursor + 2] = 205;
                    data[cursor + 3] = 0;
                    count++;
                }
            }
            else if (block == 0x2c)
            {
                var packed = data[cursor + 8];
                cursor += 9 + ((packed & 0x80) == 0 ? 0 : 3 * (2 << (packed & 7))) + 1;
            }
            else throw new InvalidDataException("Unexpected GIF block.");
            while (data[cursor] > 0) cursor += 1 + data[cursor];
            cursor++;
        }
        if (count != frames.Count) throw new InvalidDataException("Missing GIF frame metadata.");
        using var file = File.Create(path);
        file.Write("GIF89a"u8);
        file.Write(data.AsSpan(6, offset - 6));
        file.Write([0x21, 0xff, 0x0b]);
        file.Write("NETSCAPE2.0"u8);
        file.Write([3, 1, 0, 0, 0]);
        file.Write(data.AsSpan(offset));
    }

    private static void Icon(string folder)
    {
        var logo = (ImageSource)Application.Current.FindResource("PaperPlane");
        int[] sizes = [16, 24, 32, 48, 64, 128, 256];
        var entries = new List<byte[]>();
        foreach (int size in sizes)
        {
            var visual = new DrawingVisual();
            using (var dc = visual.RenderOpen())
            {
                var bg = new LinearGradientBrush(Colors.White, Color.FromRgb(222, 239, 255), 70);
                dc.DrawRoundedRectangle(bg, null, new(0, 0, size, size), size * .22, size * .22);
                dc.DrawImage(logo, new(size * .12, size * .125, size * .74, size * .74));
            }
            var bmp = new RenderTargetBitmap(size, size, 96, 96, PixelFormats.Pbgra32);
            bmp.Render(visual);
            if (size == 256) Visuals.Png(folder, "logo", bmp);
            var png = new PngBitmapEncoder();
            png.Frames.Add(BitmapFrame.Create(bmp));
            using var bytes = new MemoryStream();
            png.Save(bytes);
            entries.Add(bytes.ToArray());
        }
        using var writer = new BinaryWriter(File.Create(Path.Combine(folder, "SkyGuide.ico")), Encoding.UTF8);
        writer.Write((ushort)0);
        writer.Write((ushort)1);
        writer.Write((ushort)sizes.Length);
        int offset = 6 + 16 * entries.Count;
        for (int i = 0; i < sizes.Length; i++)
        {
            writer.Write((byte)sizes[i]);
            writer.Write((byte)sizes[i]);
            writer.Write((ushort)0);
            writer.Write((ushort)1);
            writer.Write((ushort)32);
            writer.Write(entries[i].Length);
            writer.Write(offset);
            offset += entries[i].Length;
        }
        foreach (var png in entries) writer.Write(png);
    }
}
