using System.Globalization;
using System.Windows;
using System.Windows.Media;
using SkyGuide.Core;

namespace SkyGuide.Desktop.Views;

/// <summary>The same drawing is used on the live overlay and in offscreen visual regression tests.</summary>
internal sealed class GuideInk : FrameworkElement
{
    private Guide? _guide;
    private Box? _avoid;
    public Annotation? Placement { get; private set; }

    public void Set(Guide? guide, Box? avoid)
    {
        _guide = guide;
        _avoid = avoid;
        InvalidateVisual();
    }

    private static SolidColorBrush Paint(uint color)
    {
        var brush = new SolidColorBrush(Color.FromArgb((byte)(color >> 24), (byte)(color >> 16),
            (byte)(color >> 8), (byte)color));
        brush.Freeze();
        return brush;
    }

    private static Rect AsRect(Box box) => new(box.X, box.Y, box.Width, box.Height);

    protected override void OnRender(DrawingContext dc)
    {
        base.OnRender(dc);
        Placement = null;
        if (_guide?.Target is not { } target) return;
        var accent = Paint(_guide.Kind == GuideKind.Diagnose ? 0xffc25a12 : 0xff1764eb);
        var text = new FormattedText(_guide.Title, CultureInfo.CurrentUICulture, FlowDirection.LeftToRight,
            new Typeface(new FontFamily("Segoe UI Variable Text, Microsoft YaHei UI"), FontStyles.Normal,
                FontWeights.SemiBold, FontStretches.Normal), 15, Brushes.White, VisualTreeHelper.GetDpi(this).PixelsPerDip)
        {
            MaxTextWidth = 252,
            MaxLineCount = 2,
            Trimming = TextTrimming.CharacterEllipsis
        };
        Placement = Annotation.Place(target, ActualWidth, ActualHeight,
            Math.Ceiling(text.Width) + 48, Math.Ceiling(text.Height) + 22, _avoid);
        if (Placement is not { } layout) return;

        var rect = AsRect(layout.Outline);
        double radius = Math.Min(10, Math.Min(rect.Width, rect.Height) / 3);
        dc.DrawRoundedRectangle(Paint(0x161764eb), new Pen(Brushes.White, 6), rect, radius, radius);
        dc.DrawRoundedRectangle(null, new Pen(accent, 3), rect, radius, radius);
        if (layout.Label is not { } caption) return;

        var source = new Point(layout.Tail.X, layout.Tail.Y);
        var end = new Point(layout.Tip.X, layout.Tip.Y);
        Vector dir = end - source;
        if (dir.Length > 12)
        {
            dir.Normalize();
            var normal = new Vector(-dir.Y, dir.X);
            var tip = end - 4 * dir;
            var elbow = tip - 10 * dir;
            var path = new StreamGeometry();
            using (var context = path.Open())
            {
                context.BeginFigure(source, false, false);
                context.LineTo(tip, true, false);
                context.BeginFigure(elbow + normal * 6, false, false);
                context.LineTo(tip, true, false);
                context.LineTo(elbow - normal * 6, true, false);
            }
            foreach (var pen in new[] { new Pen(Brushes.White, 7), new Pen(accent, 3.5) })
            {
                pen.StartLineCap = pen.EndLineCap = PenLineCap.Round;
                pen.LineJoin = PenLineJoin.Round;
                dc.DrawGeometry(null, pen, path);
            }
        }
        var bubble = AsRect(caption);
        dc.DrawRoundedRectangle(Paint(0x28112648), null, AsRect(caption.Translate(0, 3).Pad(1)), 14, 14);
        dc.DrawRoundedRectangle(Paint(0xff14263e), new Pen(Brushes.White, 1.4), bubble, 12, 12);
        var center = new Point(caption.X + 18, caption.CenterY);
        dc.DrawEllipse(accent, null, center, 7, 7);
        dc.DrawEllipse(Brushes.White, null, center, 3, 3);
        dc.DrawText(text, new Point(caption.X + 33, caption.Y + 10));
    }
}
