namespace SkyGuide.Core;

/// <summary>A rectangle in a single coordinate space. OCR/model rectangles are fractions of the frame.</summary>
public readonly record struct Box(double X, double Y, double Width, double Height)
{
    public double Right => X + Width;
    public double Bottom => Y + Height;
    public double CenterX => X + Width / 2;
    public double CenterY => Y + Height / 2;
    public double Area => Width * Height;
    public bool IsValid => double.IsFinite(X) && double.IsFinite(Y) &&
                           double.IsFinite(Right) && double.IsFinite(Bottom) && Width > 0 && Height > 0;
    public bool IsUnit => IsValid && X >= 0 && Y >= 0 && Right <= 1.000001 && Bottom <= 1.000001;

    public Box Translate(double dx, double dy) => this with { X = X + dx, Y = Y + dy };

    public Box Pad(double margin) => new(X - margin, Y - margin, Width + 2 * margin, Height + 2 * margin);

    public Box MapTo(Box viewport) => new(viewport.X + X * viewport.Width, viewport.Y + Y * viewport.Height,
        Width * viewport.Width, Height * viewport.Height);

    public Box RelativeTo(Box viewport) => new((X - viewport.X) / viewport.Width, (Y - viewport.Y) / viewport.Height,
        Width / viewport.Width, Height / viewport.Height);

    public bool Contains(double x, double y) => x >= X && x <= Right && y >= Y && y <= Bottom;

    public Box Intersect(Box other)
    {
        double x = Math.Max(X, other.X), y = Math.Max(Y, other.Y);
        return new(x, y, Math.Max(0, Math.Min(Right, other.Right) - x),
            Math.Max(0, Math.Min(Bottom, other.Bottom) - y));
    }
}

public readonly record struct Point2(double X, double Y);

public static class PanelPlacement
{
    /// <summary>Stay still unless the assistant blocks a target. Choose the nearest free corner.</summary>
    public static Box MoveAside(Box panel, Box target, Box workArea)
    {
        if (!panel.IsValid || !target.IsValid || !workArea.IsValid || panel.Intersect(target.Pad(10)).Area == 0)
            return panel;
        if (workArea.Width < panel.Width || workArea.Height < panel.Height) return panel;
        // A narrow work area may fit the panel but not the preferred margins.
        var inset = Math.Min(18, Math.Min(workArea.Width - panel.Width, workArea.Height - panel.Height) / 2);
        var safe = workArea.Pad(-inset);
        Box[] choices =
        [
            panel with { X = safe.X, Y = safe.Y },
            panel with { X = safe.Right - panel.Width, Y = safe.Y },
            panel with { X = safe.X, Y = safe.Bottom - panel.Height },
            panel with { X = safe.Right - panel.Width, Y = safe.Bottom - panel.Height }
        ];
        return choices.Where(c => c.Intersect(target.Pad(14)).Area == 0)
            .OrderBy(c => Math.Abs(c.X - panel.X) + Math.Abs(c.Y - panel.Y)).FirstOrDefault(panel);
    }
}

/// <summary>All coordinates are logical pixels. Omit the label if it would hide the target.</summary>
public sealed record Annotation(Box Outline, Box? Label, Point2 Tail, Point2 Tip)
{
    public static Annotation? Place(Box relative, double width, double height, double labelWidth, double labelHeight,
        Box? avoid = null)
    {
        if (!relative.IsUnit || width < 24 || height < 24 || !double.IsFinite(width + height))
            return null;
        var bounds = new Box(0, 0, width, height);
        var outline = relative.MapTo(bounds).Pad(6).Intersect(bounds.Pad(-2));
        if (!outline.IsValid) return null;
        var center = new Point2(outline.CenterX, outline.CenterY);
        if (labelWidth < 1 || labelHeight < 1 || labelWidth > width - 12 || labelHeight > height - 12)
            return new(outline, null, center, center);

        const double gap = 49;
        double x = Math.Clamp(outline.CenterX - labelWidth / 2, 6, width - 6 - labelWidth);
        double y = Math.Clamp(outline.CenterY - labelHeight / 2, 6, height - 6 - labelHeight);
        Box[] options =
        [
            new(x, outline.Bottom + gap, labelWidth, labelHeight),
            new(x, outline.Y - gap - labelHeight, labelWidth, labelHeight),
            new(outline.Right + gap, y, labelWidth, labelHeight),
            new(outline.X - gap - labelWidth, y, labelWidth, labelHeight)
        ];
        Box? best = null;
        double bestCost = double.MaxValue;
        bool sidebar = outline.Y >= .14 * height && outline.Bottom <= .90 * height
            && (outline.CenterX > .67 * width || outline.CenterX < .33 * width);
        foreach (var candidate in options)
        {
            var fit = candidate with
            {
                X = Math.Clamp(candidate.X, 6, width - 6 - labelWidth),
                Y = Math.Clamp(candidate.Y, 6, height - 6 - labelHeight)
            };
            if (fit.Intersect(outline.Pad(16)).Area > 0) continue;
            var cost = Math.Abs(fit.X - candidate.X) + Math.Abs(fit.Y - candidate.Y)
                       + 2 * (avoid?.Intersect(fit).Area ?? 0);
            // Keep the other items in a vertical toolbar readable.
            if (sidebar && candidate.X < outline.Right && candidate.Right > outline.X) cost += 30;
            if (sidebar && (outline.CenterX > .67 * width ? fit.X > outline.X : fit.Right < outline.Right)) cost += 10;
            if (cost >= bestCost) continue;
            bestCost = cost;
            best = fit;
        }

        if (best is not { } label) return new(outline, null, center, center);
        var tip = new Point2(Math.Clamp(label.CenterX, outline.X, outline.Right),
            Math.Clamp(label.CenterY, outline.Y, outline.Bottom));
        var tail = new Point2(Math.Clamp(outline.CenterX, label.X, label.Right),
            Math.Clamp(outline.CenterY, label.Y, label.Bottom));
        return new(outline, label, tail, tip);
    }
}
