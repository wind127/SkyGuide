using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using SkyGuide.Core;
using static SkyGuide.Core.IconKind;

namespace SkyGuide.Desktop.Platform;

/// <summary>Render small masks once from the user's installed Windows symbol fonts. No font files are shipped.</summary>
internal static class IconAtlas
{
    internal sealed record Symbol(string Kind, string Name, string Path);
    internal static Symbol[] ReadLibrary(System.Reflection.Assembly source, string name)
    {
        using var stream = source.GetManifestResourceStream(name) ?? throw new InvalidDataException("Missing icon data.");
        return JsonSerializer.Deserialize<Symbol[]>(stream, JsonSerializerOptions.Web)!;
    }
    private static readonly Lazy<Task<IReadOnlyList<IconPattern>>> Cached = new(Load);
    internal static Task<IReadOnlyList<IconPattern>> GetAsync(CancellationToken ct) =>
        Cached.Value.WaitAsync(ct);

    private static Task<IReadOnlyList<IconPattern>> Load()
    {
        var source = new TaskCompletionSource<IReadOnlyList<IconPattern>>(TaskCreationOptions.RunContinuationsAsynchronously);
        var worker = new Thread(() =>
        {
            try { source.SetResult(Build()); }
            catch (Exception ex) when (ex is IOException or InvalidOperationException or ArgumentException
                or NotSupportedException or System.Runtime.InteropServices.COMException)
            {
                source.SetResult([]); // Retain OCR, accessibility and model paths.
            }
            catch (Exception ex) { source.SetException(ex); }
        }) { IsBackground = true, Name = "SkyGuide icon masks" };
        worker.SetApartmentState(ApartmentState.STA);
        worker.Start();
        return source.Task;
    }

    // https://learn.microsoft.com/windows/apps/design/iconography/segoe-ui-symbol-font
    private static readonly (IconKind? Kind, string Characters)[] Glyphs =
    [
        (Add, "\uE710\uE948"), (Account, "\uE77B\uE8D4\uEA8C"), (Settings, "\uE713\uF8B0"),
        (Download, "\uE896\uF0AE"), (Upload, "\uE898\uF0AD"), (Refresh, "\uE72C"),
        (Back, "\uE72B\uE830\uE76B\uF0B0\uF8AC"), (Forward, "\uE72A\uE76C\uF0AF\uF8AD"),
        (Home, "\uE80F\uEA8A"), (Menu, "\uE700"), (More, "\uE712"), (Search, "\uE721\uE71E"),
        (Favorite, "\uE734\uE735"), (Like, "\uEB51\uEB52\uE8E1"), (Share, "\uE72D\uE8EB"),
        (History, "\uE81C"), (FullScreen, "\uE740\uE92D"), (Play, "\uE768\uF5B0\uEE4A"),
        (Pause, "\uE769\uF8AE"), (Previous, "\uE892"), (Next, "\uE893"),
        (Shuffle, "\uE8B1"), (IconKind.Repeat, "\uE8ED\uE8EE"), (Mute, "\uE74F"), (Volume, "\uE767\uE993"),
        (Undo, "\uE7A7"), (Redo, "\uE7A6"), (Print, "\uE749"), (Save, "\uE74E"),
        (Copy, "\uE8C8"), (Cut, "\uE8C6"), (Paste, "\uE77F"), (Crop, "\uE7A8"),
        (RotateLeft, "\uE80D"), (RotateRight, "\uE7AD\uE80C"), (ZoomIn, "\uE8A3"), (ZoomOut, "\uE71F"),
        (Filter, "\uE71C"), (Help, "\uE897"), (Folder, "\uE8B7\uE8D5\uE838"), (Mail, "\uE715\uE8A8"),
        (Calendar, "\uE787\uEA53"), (Camera, "\uE722"), (Pin, "\uE718\uE841"), (Microphone, "\uE720"),
        (Wifi, "\uE701"), (Bluetooth, "\uE702"), (Pencil, "\uE70F\uED63"),
        (Attach, "\uE723"), (IconKind.Lock, "\uE72E"), (Eraser, "\uE75C\uE82B"), (Language, "\uE774\uE775"),
        (Palette, "\uE790\uEE56"), (Highlight, "\uE7E6\uE82A"), (IconKind.Desktop, "\uE7F4\uE7FB"),
        (Layers, "\uE81E"), (Battery, "\uE83F\uE850\uE858"), (Keyboard, "\uE765"),
        (Ruler, "\uED5E"), (AlignLeft, "\uE8E4"), (Calculator, "\uE8EF"), (IconKind.Image, "\uE91B"),
        (AlignCenter, "\uE8E3"), (AlignRight, "\uE8E2"), (Bold, "\uE8DD"), (Italic, "\uE8DB"),
        (Underline, "\uE8DC"),
        (Maximize, "\uE922"), (Close, "\uE8BB"),
        (null, "\uE711\uE71A\uE70D\uE70E\uE74D\uE8FB\uE923\uE890\uE73F\uE8FD\uE9CE")
    ];

    // Additional common silhouettes are specified as scalable paths, independent of screen position.
    private static readonly (IconKind Kind, string Path)[] Shapes =
    [
        (Add, "M 9 0 H 11 V 9 H 20 V 11 H 11 V 20 H 9 V 11 H 0 V 9 H 9 Z"),
        (Play, "M 0 0 L 17 10 L 0 20 Z"),
        (Next, "M 0 0 L 15 10 L 0 20 Z M 18 0 H 20 V 20 H 18 Z"),
        (Previous, "M 20 0 L 5 10 L 20 20 Z M 2 0 H 0 V 20 H 2 Z"),
        (Next, "M 0 0 L 16 10 L 0 20 Z M 19 0 H 20 V 20 H 19 Z"),
        (Previous, "M 20 0 L 4 10 L 20 20 Z M 1 0 H 0 V 20 H 1 Z"),
        (Next, "M 0 0 L 10 8 V 0 L 20 8 L 10 16 V 8 L 0 16 Z"),
        (Previous, "M 20 0 L 10 8 V 0 L 0 8 L 10 16 V 8 L 20 16 Z"),
        (Pause, "M 0 0 H 6 V 20 H 0 Z M 11 0 H 17 V 20 H 11 Z"),
        (Start, "M 0 0 H 9 V 9 H 0 Z M 11 0 H 20 V 9 H 11 Z M 0 11 H 9 V 20 H 0 Z M 11 11 H 20 V 20 H 11 Z"),
        (Start, "M 0 3 L 8 2 V 9 H 0 Z M 9 2 L 19 0 V 9 H 9 Z M 0 10 H 8 V 18 L 0 17 Z M 9 10 H 19 V 20 L 9 18 Z"),
        (Download, "M 9 0 H 11 V 12 L 16 7 L 17 9 L 10 16 L 3 9 L 4 7 L 9 12 Z M 1 18 H 19 V 20 H 1 Z"),
        (Download, "M 7 0 H 13 V 10 H 19 L 10 18 L 1 10 H 7 Z M 1 19 H 19 V 21 H 1 Z"),
        (Undo, "M 0 7 L 8 0 V 5 H 13 C 24 5 23 20 12 20 Q 19 18 18 13 Q 17 9 13 9 H 8 V 14 Z"),
        (Redo, "M 20 7 L 12 0 V 5 H 7 C -4 5 -3 20 8 20 Q 1 18 2 13 Q 3 9 7 9 H 12 V 14 Z"),
        (FullScreen, "M 0 0 H 7 V 2 H 2 V 7 H 0 Z M 13 0 H 20 V 7 H 18 V 2 H 13 Z M 0 13 H 2 V 18 H 7 V 20 H 0 Z M 13 20 V 18 H 18 V 13 H 20 V 20 Z")
    ];

    private static readonly (IconKind Kind, string Path)[] StrokeShapes =
    [
        (FullScreen, "M 1 12 V 19 H 8 M 19 8 V 1 H 12 M 1 19 L 19 1"),
        (Refresh, "M 11 8 V 1 H 4 M 11 1 A 9 9 0 1 0 18 5"),
        (Refresh, "M 11 9 V 2 H 4 M 10 4 A 8 8 0 1 0 18 6"),
        (Refresh, "M 12 7 H 19 V 0 M 19 7 A 9 9 0 1 0 18 15"),
        (Share, "M 8 2 H 3 Q 1 2 1 4 V 17 Q 1 19 3 19 H 16 Q 18 19 18 17 V 11 M 9 11 L 19 1 H 11 M 19 1 V 9"),
        (RotateLeft, "M 7 12 V 19 H 0 M 7 19 A 9 9 0 1 1 19 10 M 13 10 A 3 3 0 1 1 7 10 A 3 3 0 1 1 13 10"),
        (RotateRight, "M 13 12 V 19 H 20 M 13 19 A 9 9 0 1 0 1 10 M 13 10 A 3 3 0 1 1 7 10 A 3 3 0 1 1 13 10"),
        (RotateLeft, "M 13 14 H 19 V 20 M 19 14 A 9 9 0 1 1 19 10"),
        (RotateRight, "M 7 14 H 1 V 20 M 1 14 A 9 9 0 1 0 1 10"),
        (History, "M 7 14 H 1 V 20 M 1 14 A 9 9 0 1 0 1 10 M 10 7 V 12 L 13 14"),
        (Save, "M 1 1 H 15 L 19 5 V 19 H 1 Z M 5 1 V 6 H 13 V 1 M 7 13 A 3 3 0 1 0 13 13 A 3 3 0 1 0 7 13"),
        (Filter, "M 1 2 H 19 L 12 11 V 18 L 8 20 V 11 Z"),
        (Filter, "M 2 2 H 18 Q 20 2 18 5 L 12 11 V 17 L 8 19 V 11 L 2 5 Q 0 2 2 2 Z"),
        (Copy, "M 13 6 V 3 Q 13 1 11 1 H 3 Q 1 1 1 3 V 11 Q 1 13 3 13 H 6 M 9 7 H 17 Q 19 7 19 9 V 17 Q 19 19 17 19 H 9 Q 7 19 7 17 V 9 Q 7 7 9 7 Z"),
        (Shuffle, "M 0 4 H 3 C 10 4 10 16 17 16 H 20 M 17 13 L 20 16 L 17 19 M 0 16 H 3 C 10 16 10 4 17 4 H 20 M 17 1 L 20 4 L 17 7"),
        (IconKind.Repeat, "M 2 10 V 8 Q 2 4 6 4 H 18 M 14 1 L 18 4 L 14 7 M 18 10 V 12 Q 18 16 14 16 H 2 M 6 13 L 2 16 L 6 19"),
        (Microphone, "M 7 4 A 3 3 0 1 1 13 4 V 10 A 3 3 0 1 1 7 10 Z M 3 9 V 10 A 7 7 0 0 0 17 10 V 9 M 10 17 V 21 M 6 21 H 14"),
        (Mute, "M 1 6 H 5 L 10 2 V 18 L 5 14 H 1 Z M 13 6 Q 17 10 13 14 M 16 2 Q 22 10 16 18 M 1 1 L 19 19"),
        (Undo, "M 6 0 L 1 5 L 6 10 M 1 5 H 14 A 5 5 0 0 1 14 15 H 13"),
        (Redo, "M 14 0 L 19 5 L 14 10 M 19 5 H 6 A 5 5 0 0 0 6 15 H 7"),
        (Move, "M 2 10 H 8 M 5 7 L 2 10 L 5 13 M 18 10 H 12 M 15 7 L 18 10 L 15 13 M 10 2 V 8 M 7 5 L 10 2 L 13 5 M 10 18 V 12 M 7 15 L 10 18 L 13 15"),
        (AlignLeft, "M 1 1 H 19 M 1 7 H 13 M 1 13 H 19 M 1 19 H 13"),
        (Ruler, "M 1 15 L 15 1 L 19 5 L 5 19 Z M 13 3 L 15 5 M 10 6 L 12 8 M 7 9 L 9 11 M 4 12 L 6 14"),
        (Battery, "M 2 4 H 16 Q 18 4 18 6 V 8 H 20 V 12 H 18 V 14 Q 18 16 16 16 H 2 Q 0 16 0 14 V 6 Q 0 4 2 4 Z"),
        (Battery, "M 1 4 H 17 V 16 H 1 Z M 20 8 V 12"),
        (Keyboard, "M 1 3 H 19 Q 20 3 20 4 V 16 Q 20 17 19 17 H 1 Q 0 17 0 16 V 4 Q 0 3 1 3 Z M 3 7 H 5 M 7 7 H 9 M 11 7 H 13 M 15 7 H 17 M 3 10 H 5 M 7 10 H 9 M 11 10 H 13 M 15 10 H 17 M 5 13 H 15"),
        (Copy, "M 6 6 H 20 V 20 H 6 Z M 2 14 H 0 V 0 H 14 V 2"),
        (Wifi, "M 1 6 Q 10 -1 19 6 M 4 9 Q 10 4 16 9 M 7 12 Q 10 10 13 12 M 9 15 H 11"),
        (IconKind.Brush, "M 1 19 Q 1 10 7 13 Q 11 19 1 19 Z M 6 12 Q 11 2 19 1 Q 17 10 8 15 M 9 8 L 12 11"),
        (Eraser, "M 1 14 L 13 2 L 19 8 L 8 19 H 6 Z M 8 7 L 14 13 M 7 19 H 19"),
        (IconKind.Image, "M 3 1 H 17 Q 19 1 19 3 V 17 Q 19 19 17 19 H 3 Q 1 19 1 17 V 3 Q 1 1 3 1 Z M 1 14 L 7 8 L 17 18 M 12 13 L 16 9 L 19 12 M 13 6 H 14"),
        (Keyboard, "M 2 4 H 18 Q 20 4 20 6 V 14 Q 20 16 18 16 H 2 Q 0 16 0 14 V 6 Q 0 4 2 4 Z M 3 8 H 5 M 7 8 H 9 M 11 8 H 13 M 15 8 H 17 M 3 12 H 5 M 8 12 H 12 M 15 12 H 17"),
        (Calculator, "M 4 1 H 16 Q 18 1 18 3 V 17 Q 18 19 16 19 H 4 Q 2 19 2 17 V 3 Q 2 1 4 1 Z M 6 5 H 14 V 8 H 6 Z M 5 12 H 7 M 9 12 H 11 M 13 12 H 15 M 5 15 H 7 M 9 15 H 11 M 13 15 H 15"),
        (Menu, "M 0 0 H 20 M 0 7 H 20 M 0 14 H 20")
    ];

    private static IReadOnlyList<IconPattern> Build()
    {
        const int size = 40, columns = 16;
        var elements = new List<(IconKind? Kind, Geometry Outline)>();
        foreach (string family in new[] { "Segoe MDL2 Assets", "Segoe Fluent Icons", "Segoe UI" })
        {
            if (!new Typeface(family).TryGetGlyphTypeface(out var face)) continue;
            IEnumerable<(IconKind? Kind, string Characters)> codes = family == "Segoe UI"
                ? [(null, "ACDEFGHIKLMNOPQRSTUVWXZabcdefghkopqrsxy023456789@&%#")] : Glyphs;
            foreach (var (kind, chars) in codes)
            foreach (char symbol in chars)
            {
                if (!face.CharacterToGlyphMap.TryGetValue(symbol, out var index) || index == 0) continue;
                var shape = face.GetGlyphOutline(index, 64, 64);
                if (!shape.Bounds.IsEmpty) elements.Add((kind, shape));
            }
        }
        foreach (var (kind, path) in Shapes) elements.Add((kind, Geometry.Parse(path)));
        foreach (var (kind, path) in StrokeShapes)
        foreach (int thickness in new[] { 1, 2, 3 })
            elements.Add((kind, Geometry.Parse(path).GetWidenedPathGeometry(new(Brushes.White, thickness))));
        // Line icons common in cross-platform and web applications. See licenses/Lucide.txt.
        foreach (var icon in ReadLibrary(typeof(IconAtlas).Assembly, "SkyGuide.Lucide.json"))
        {
            var brush = new Pen(Brushes.White, 2)
            {
                StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round, LineJoin = PenLineJoin.Round
            };
            var path = Geometry.Parse(icon.Path);
            var kind = Enum.Parse<IconKind>(icon.Kind);
            var outline = path.GetWidenedPathGeometry(brush);
            elements.Add((kind, outline));
            if (kind is IconKind.Ruler or IconKind.Image or IconKind.Eraser or IconKind.Pencil or IconKind.Brush or IconKind.Attach)
            {
                var mirror = outline.Clone();
                mirror.Transform = new ScaleTransform(-1, 1);
                elements.Add((kind, mirror));
            }
        }

        int w = columns * size, h = (elements.Count + columns - 1) / columns * size;
        var visual = new DrawingVisual();
        using (var dc = visual.RenderOpen())
        {
            for (int i = 0; i < elements.Count; i++)
            {
                var g = elements[i].Outline;
                var r = g.Bounds;
                if (r.Width < .01 || r.Height < .01) continue;
                double scale = (size - 4) / Math.Max(r.Width, r.Height);
                dc.PushTransform(new MatrixTransform(scale, 0, 0, scale,
                    (i % columns) * size + 2 - scale * r.Left, (i / columns) * size + 2 - scale * r.Top));
                dc.DrawGeometry(Brushes.White, null, g);
                dc.Pop();
            }
        }
        var surface = new RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32);
        surface.Render(visual);
        byte[] rgba = new byte[w * h * 4], ink = new byte[w * h];
        surface.CopyPixels(rgba, w * 4, 0);
        for (int i = 0; i < ink.Length; i++) ink[i] = rgba[i * 4 + 3];
        var patterns = new List<IconPattern>();
        for (int i = 0; i < elements.Count; i++)
        {
            int start = i / columns * size * w + i % columns * size;
            if (IconPattern.Create(elements[i].Kind, ink.AsSpan(start), size, size, w) is { } pattern)
                patterns.Add(pattern);
        }
        return patterns;
    }
}
