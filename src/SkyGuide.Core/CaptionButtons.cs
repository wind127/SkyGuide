namespace SkyGuide.Core;

/// <summary>
/// A narrow visual fallback for classic Windows title bars. Require a dash, a square and
/// a cross on a common baseline. A cropped, nonstandard or ambiguous group gets no pointer.
/// </summary>
public static class CaptionButtons
{
    private enum Symbol { Minimize, Maximize, Close }

    public static IReadOnlyList<Label> Enrich(Lesson lesson, IReadOnlyList<Label> labels,
        byte[] bgra, int width, int height)
    {
        string q = GuidancePolicy.Fold(lesson.Current);
        if (width < 80 || height < 16 || (long)width * height > bgra.Length / 4 || LocalCoach.HasExplicitTarget(lesson.Current))
            return labels;
        var symbol = q switch
        {
            "最小化" or "最小化窗口" or "最小化这个窗口" or "minimize" or "minimizewindow" or
                "minimizethiswindow" or "minimizethewindow" or "minimisewindow" => Symbol.Minimize,
            "最大化" or "最大化窗口" or "最大化这个窗口" or "maximize" or "maximizewindow" or
                "maximizethiswindow" or "maximizethewindow" or "maximisewindow" => Symbol.Maximize,
            "关闭窗口" or "关闭这个窗口" or "closewindow" or "closethiswindow" or "closethewindow" => Symbol.Close,
            _ => (Symbol?)null
        };
        if (symbol == null) return labels;
        (string chinese, string english) = symbol switch
        {
            Symbol.Minimize => ("最小化", "Minimize"),
            Symbol.Maximize => ("最大化", "Maximize"),
            _ => ("关闭窗口", "Close window")
        };
        if (labels.Any(l => l.Text == chinese || l.Text.Equals(english, StringComparison.OrdinalIgnoreCase))) return labels;
        var match = Locate(bgra, width, height, symbol.Value);
        if (!match.HasValue) return labels;
        return [.. labels, new Label(lesson.English ? english : chinese, match.Value)];
    }

    private static Box? Locate(byte[] data, int w, int h, Symbol wanted)
    {
        int Light(int x, int y)
        {
            int i = (y * w + x) * 4;
            return (data[i] + data[i + 1] * 2 + data[i + 2]) >> 2;
        }

        int candidates = 0;
        Box? result = null;
        for (int y = 6; y < h - 6; y++)
        for (int x = 3; x < w - 54; x++)
        {
            int background = Light(x - 1, y);
            if (Math.Abs(Light(x, y) - background) < 86) continue;
            int length = 1;
            while (length < 25 && Math.Abs(Light(x + length, y) - background) > 65) length++;
            if (length is < 7 or > 24 || Light(x - 2, y) != background) continue;
            int top = y - length / 2;
            if (top < 2 || top + length + 2 >= h) continue;
            // The horizontal stroke needs empty space on both sides, above and below.
            bool clear = true;
            for (int k = x - 2; k <= x + length + 1; k++)
            {
                if (Math.Abs(Light(k, y - 4) - background) <= 30 && Math.Abs(Light(k, y + 4) - background) <= 30) continue;
                clear = false;
                break;
            }
            if (!clear) continue;
            if (++candidates > 256) return null;

            int maxDistance = Math.Min(length * 6, (w - x - length - 2) / 2);
            for (int d = length * 3; d <= maxDistance; d++)
            {
                int square = x + d, cross = x + 2 * d;
                if (!LooksLikeCross(cross, top, length) || !LooksLikeBox(square, top, length)) continue;
                int left = wanted switch { Symbol.Minimize => x, Symbol.Maximize => square, _ => cross };
                var box = new Box(left, top, length, length).Pad(3).Intersect(new(0, 0, w, h));
                if (result is { } other && other.Intersect(box).Area == 0) return null;
                result = box;
                break;
            }
        }
        return result?.RelativeTo(new(0, 0, w, h));

        bool LooksLikeCross(int x, int y0, int n)
        {
            int bg = Light(x - 2, y0);
            bool Ink(int dx, int dy) => Math.Abs(Light(x + dx, y0 + dy) - bg) > 65;
            if (!Ink(n / 2, n / 2) && !Ink(n / 2 - 1, n / 2)) return false;
            if (Ink(0, n / 2) || Ink(n - 1, n / 2) || Ink(n / 2, 0) || Ink(n / 2, n - 1)) return false;
            int hits = 0;
            for (int k = 0; k < n; k++)
            {
                if (Ink(k, k) || Ink(k, k - 1) || Ink(k, k + 1)) hits++;
                if (Ink(n - 1 - k, k) || Ink(n - 1 - k, k - 1) || Ink(n - 1 - k, k + 1)) hits++;
            }
            return hits >= n * 1.7;
        }

        bool LooksLikeBox(int x, int y0, int n)
        {
            int bg = Light(x - 2, y0);
            bool Ink(int dx, int dy) => Math.Abs(Light(x + dx, y0 + dy) - bg) > 65;
            if (Ink(n / 2, n / 2)) return false;
            int horizontal = 0, vertical = 0;
            for (int k = 0; k < n; k++)
            {
                if (Ink(k, -1) || Ink(k, 0) || Ink(k, 1)) horizontal++;
                if (Ink(k, n - 2) || Ink(k, n - 1) || Ink(k, n)) horizontal++;
                if (Ink(-1, k) || Ink(0, k) || Ink(1, k)) vertical++;
                if (Ink(n - 2, k) || Ink(n - 1, k) || Ink(n, k)) vertical++;
            }
            double threshold = wanted == Symbol.Maximize ? 1.8 : 1.25;
            return horizontal >= threshold * n && vertical >= threshold * n;
        }
    }
}
