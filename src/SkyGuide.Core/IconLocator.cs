using System.Buffers;
using System.Numerics;

namespace SkyGuide.Core;

/// <summary>Compare contrast-normalized shapes, independent of foreground colour and control size.</summary>
public sealed class IconPattern
{
    private const int Side = 16;
    private readonly float[] _values = new float[Side * Side];
    private readonly float _aspect;
    public IconKind? Kind { get; }

    private IconPattern(IconKind? kind, int width, int height)
    {
        Kind = kind;
        _aspect = (float)width / height;
    }

    // The input is foreground coverage on a black background, with a stride measured in pixels.
    public static IconPattern? Create(IconKind? kind, ReadOnlySpan<byte> ink, int w, int h, int stride)
    {
        if (w <= 0 || h <= 0 || w > stride || (h - 1L) * stride + w > ink.Length) return null;
        int l = w, r = -1, t = h, b = -1;
        for (int y = 0; y < h; y++)
        for (int x = 0; x < w; x++)
        {
            if (ink[y * stride + x] < 72) continue;
            l = Math.Min(l, x);
            r = Math.Max(r, x);
            t = Math.Min(t, y);
            b = Math.Max(b, y);
        }
        int width = r - l + 1, height = b - t + 1;
        if (width < 2 || height < 2) return null;
        var pattern = new IconPattern(kind, width, height);
        Span<float> raw = stackalloc float[Side * Side];
        // A 2x2 sampling grid per cell, then a small separable blur for antialiasing differences.
        for (int y = 0; y < Side; y++)
        for (int x = 0; x < Side; x++)
        {
            int x0 = l + (4 * x + 1) * width / (4 * Side);
            int x1 = l + (4 * x + 3) * width / (4 * Side);
            int y0 = (t + (4 * y + 1) * height / (4 * Side)) * stride;
            int y1 = (t + (4 * y + 3) * height / (4 * Side)) * stride;
            raw[y * Side + x] = ink[y0 + x0] + ink[y0 + x1] + ink[y1 + x0] + ink[y1 + x1];
        }

        var a = pattern._values;
        for (int i = 0; i < a.Length; i++)
            a[i] = 2 * raw[i] + raw[i % Side == 0 ? i : i - 1] + raw[i % Side == Side - 1 ? i : i + 1];
        float mean = 0;
        for (int i = 0; i < a.Length; i++)
            mean += raw[i] = 2 * a[i] + a[i < Side ? i : i - Side] + a[i >= a.Length - Side ? i : i + Side];
        mean /= a.Length;
        float square = 0;
        for (int i = 0; i < a.Length; i++)
        {
            a[i] = raw[i] - mean;
            square += a[i] * a[i];
        }
        if (square < 1) return null;
        float factor = 1 / MathF.Sqrt(square);
        for (int i = 0; i < a.Length; i++) a[i] *= factor;
        return pattern;
    }

    public float Similarity(IconPattern other)
    {
        float ratio = Math.Min(_aspect, other._aspect) / Math.Max(_aspect, other._aspect);
        if (ratio < .53f) return -1;
        var sum = Vector<float>.Zero;
        for (int i = 0; i < _values.Length; i += Vector<float>.Count)
            sum += new Vector<float>(_values, i) * new Vector<float>(other._values, i);
        return Vector.Sum(sum) - .42f * (1 - ratio);
    }
}

public sealed record IconCandidate(Box Bounds, float Score, float Alternative, IconKind? Other, int Contrast);

/// <summary>Bounded connected-component search. No corner defaults or stored screenshots.</summary>
public static class IconLocator
{
    private const int MaxSide = 82;
    private const int MaxRegions = 1800;
    private readonly record struct Region(int X, int Y, int Right, int Bottom)
    {
        public int Width => Right - X;
        public int Height => Bottom - Y;
        public int Long => Math.Max(Width, Height);
        public Region Join(Region b) => new(Math.Min(X, b.X), Math.Min(Y, b.Y),
            Math.Max(Right, b.Right), Math.Max(Bottom, b.Bottom));
    }

    public static Box? Choose(IReadOnlyList<IconCandidate> candidates)
    {
        if (candidates.Count == 0) return null;
        var best = candidates[0];
        // Near-identical silhouettes (e.g. a skip bar vs an arrow) warrant a smaller margin
        // only for a near-perfect target. A second copy elsewhere always counts as ambiguous.
        if (best.Score < .75 || best.Score - best.Alternative < (best.Score >= .92 ? .02 : .045)) return null;
        return Ambiguous(candidates) ? null : best.Bounds;
    }

    public static bool Ambiguous(IReadOnlyList<IconCandidate> candidates) =>
        candidates.Count > 1 && candidates[0].Score >= .75 && candidates[0].Score > candidates[0].Alternative &&
        candidates.Skip(1).Any(c => candidates[0].Score - c.Score < .055 && c.Alternative - c.Score < .06);

    public static IReadOnlyList<IconCandidate> Rank(IconKind kind, byte[] bgra, int width, int height,
        IReadOnlyList<IconPattern> atlas, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        if (width is < 12 or > 8192 || height is < 12 or > 8192 ||
            (long)width * height > Math.Min(8_400_000, bgra.LongLength / 4)) return [];
        var wanted = atlas.Where(s => s.Kind == kind).ToArray();
        if (wanted.Length == 0) return [];
        var alternatives = atlas.Where(s => s.Kind != kind).ToArray();
        int length = width * height;
        byte[] gray = ArrayPool<byte>.Shared.Rent(length), mask = ArrayPool<byte>.Shared.Rent(length);
        int[] flood = ArrayPool<int>.Shared.Rent(Math.Min(length, 32768));
        try
        {
            for (int i = 0; i < length; i++)
                gray[i] = (byte)((bgra[i * 4] + 2 * bgra[i * 4 + 1] + bgra[i * 4 + 2]) >> 2);
            // Keep polarities independent. This also covers a dark toolbar on a bright document.
            Array.Clear(mask, 0, length);
            for (int y = 2; y < height - 2; y++)
            {
                if (y % 128 == 0) ct.ThrowIfCancellationRequested();
                int dy = Math.Min(5, Math.Min(y, height - y - 1)) * width;
                for (int i = y * width + 2, end = (y + 1) * width - 2; i < end; i++)
                {
                    int dx = Math.Min(5, Math.Min(i - y * width, end + 1 - i));
                    int a = gray[i - dy], b = gray[i + dy], c = gray[i - dx], d = gray[i + dx];
                    int max = Math.Max(Math.Max(a, b), Math.Max(c, d));
                    int min = Math.Min(Math.Min(a, b), Math.Min(c, d));
                    mask[i] = (byte)((max - gray[i] >= 26 ? 1 : 0) | (gray[i] - min >= 26 ? 2 : 0));
                }
            }
            var hits = new List<IconCandidate>();
            var viewport = new Box(0, 0, width, height);
            for (int bit = 1; bit <= 2; bit++)
            {
                var regions = Components(mask, width, length, bit, flood, ct);
                if (regions == null) return []; // Very noisy image. Do not select from a partial search.
                int examined = 0;
                foreach (var region in Expand(regions, kind))
                {
                    if (++examined > MaxRegions * 4) return [];
                    if (examined % 64 == 0) ct.ThrowIfCancellationRequested();
                    var pattern = Extract(region, gray, width, bit, out int contrast);
                    if (pattern == null) continue;
                    if (kind == IconKind.Start && NestedLogo(region, gray, width, height)) continue;
                    // A triangle beside a detached vertical stop is part of a skip control.
                    if (kind is IconKind.Play or IconKind.Next or IconKind.Previous &&
                        AdjacentBar(region, gray, width, bit, kind == IconKind.Previous, contrast)) continue;
                    float score = -1;
                    foreach (var target in wanted) score = Math.Max(score, pattern.Similarity(target));
                    if (score < .38f) continue;
                    if (score >= .70f && kind is IconKind.Forward or IconKind.Back &&
                        PartOfMove(region, regions, gray, width, bit, alternatives)) continue;
                    // A calculator keypad, a plus on a document, or a cog's inner
                    // ring must not be mistaken for a separate button.
                    if (score >= .70f && IsDetail(region, regions, gray, width, bit, alternatives)) continue;
                    float rival = 0;
                    IconKind? other = null;
                    foreach (var item in alternatives)
                    {
                        var similarity = pattern.Similarity(item);
                        if (similarity <= rival) continue;
                        rival = similarity;
                        other = item.Kind;
                    }
                    var rect = new Box(region.X, region.Y, region.Width, region.Height).Pad(2)
                        .Intersect(viewport).RelativeTo(viewport);
                    hits.Add(new(rect, score, rival, other, contrast));
                }
            }

            var distinct = new List<IconCandidate>();
            foreach (var hit in hits.OrderByDescending(h => h.Score))
            {
                var box = hit.Bounds;
                if (distinct.Any(h => h.Bounds.Intersect(box).Area >= Math.Min(h.Bounds.Area, box.Area) * .48))
                    continue;
                distinct.Add(hit);
                if (distinct.Count == 8) break;
            }
            return distinct;
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(gray, clearArray: true);
            ArrayPool<byte>.Shared.Return(mask, clearArray: true);
            ArrayPool<int>.Shared.Return(flood, clearArray: true);
        }
    }

    private static List<Region>? Components(byte[] mask, int stride, int length, int bit, int[] stack, CancellationToken ct)
    {
        List<Region> parts = [];
        int[] neighbors = [-stride - 1, -stride, -stride + 1, -1, 1, stride - 1, stride, stride + 1];
        byte clear = (byte)(255 ^ bit);
        for (int i = 0; i < length; i++)
        {
            if ((i & 0xffff) == 0) ct.ThrowIfCancellationRequested();
            if ((mask[i] & bit) == 0) continue;
            mask[i] &= clear;
            int count = 1, left = i % stride, right = left, top = i / stride, bottom = top, ink = 0;
            stack[0] = i;
            while (count > 0)
            {
                var current = stack[--count];
                int y = Math.DivRem(current, stride, out int x);
                bottom = Math.Max(bottom, y);
                left = Math.Min(left, x);
                right = Math.Max(right, x);
                ink++;
                foreach (int offset in neighbors)
                {
                    int next = current + offset;
                    if ((mask[next] & bit) == 0) continue;
                    if (count == stack.Length) return null;
                    stack[count++] = next;
                    mask[next] &= clear;
                }
            }
            var r = new Region(left, top, right + 1, bottom + 1);
            if (ink >= 4 && r.Long is >= 3 and <= MaxSide)
            {
                parts.Add(r);
                if (parts.Count > MaxRegions * 4) return null;
            }
        }
        return parts;
    }

    private static IEnumerable<Region> Expand(List<Region> regions, IconKind kind)
    {
        // Group separated pieces (e.g. two pause bars, skip bar + triangle, hamburger lines).
        static bool Shape(Region r) => r.Long is >= 8 and <= MaxSide &&
            Math.Min(r.Width, r.Height) * 2 >= r.Long;
        for (int i = 0; i < regions.Count; i++)
        {
            var a = regions[i];
            if (Shape(a)) yield return a;
            // Several shapes consist of three or four disconnected pieces. Test whole rows,
            // columns and corners, including the gaps. An isolated dot or bar cannot qualify.
            if (kind is IconKind.Menu or IconKind.More or IconKind.FullScreen or IconKind.Start or IconKind.Grid)
            {
                var grouped = Aligned(regions, i, kind);
                if (grouped is { } g && (Shape(g) || kind == IconKind.More)) yield return g;
            }
            if (kind is IconKind.AlignLeft or IconKind.AlignCenter or IconKind.AlignRight or
                IconKind.Move or IconKind.Wifi or IconKind.Weather or IconKind.Underline or
                IconKind.BulletList or IconKind.NumberList or IconKind.CheckList or IconKind.Quote or
                IconKind.Code or IconKind.Indent or IconKind.Outdent)
            {
                var whole = a;
                for (int j = i + 1; j < regions.Count; j++)
                {
                    var b = regions[j];
                    if (b.Y > a.Y + a.Long * 3) break;
                    var union = whole.Join(b);
                    if (union.Long > Math.Min(MaxSide, a.Long * (kind == IconKind.Move ? 3 : 2))) continue;
                    if (kind is IconKind.AlignLeft or IconKind.AlignCenter or IconKind.AlignRight or
                        IconKind.Wifi or IconKind.Weather && (b.X < a.X - 2 || b.Right > a.Right + 2)) continue;
                    whole = union;
                }
                if (whole != a && Shape(whole)) yield return whole;
            }
            if (a.Long < 5) continue;
            var cluster = a;
            for (int j = i + 1; j < regions.Count; j++)
            {
                var b = regions[j];
                if (b.Y > a.Bottom + a.Long) break;
                if (b.Long * 3 < a.Long || b.Long > a.Long * 3) continue;
                int gapX = Math.Max(b.X - a.Right, a.X - b.Right);
                int gapY = Math.Max(b.Y - a.Bottom, a.Y - b.Bottom);
                if (gapX > Math.Max(3, a.Long / 2) || gapY > Math.Max(3, a.Long / 2)) continue;
                if (gapX > 0 && gapY > 0) continue;
                var joined = a.Join(b);
                if (joined == a || joined == b || joined.Long > Math.Max(a.Long, b.Long) * 2) continue;
                if (Shape(joined)) yield return joined;
                cluster = cluster.Join(b);
            }
            if (cluster != a && Shape(cluster) && cluster.Long <= a.Long * 2) yield return cluster;
        }
    }

    private static Region? Aligned(List<Region> parts, int start, IconKind kind)
    {
        var a = parts[start];
        bool square = kind is IconKind.FullScreen or IconKind.Start or IconKind.Grid;
        bool dots = kind == IconKind.More;
        int n = a.Long, tolerance = Math.Max(1, n / 4);
        if (dots && (n > 13 || Math.Abs(a.Width - a.Height) > tolerance)) return null;
        if (square && Math.Abs(a.Width - a.Height) > tolerance) return null;
        if (kind == IconKind.Menu && (a.Width < 8 || a.Height * 3 > a.Width)) return null;
        int range = Math.Min(MaxSide, n * (dots ? 7 : square ? 4 : 2));
        var cluster = a;
        int count = 1;
        for (int j = start + 1; j < parts.Count; j++)
        {
            var b = parts[j];
            if (b.Y - a.Y > range) break;
            if (Math.Abs(b.X - a.X) > range || Math.Abs(b.Width - a.Width) > tolerance ||
                Math.Abs(b.Height - a.Height) > tolerance) continue;
            if (!square && Math.Abs(b.X - a.X) > tolerance && (!dots || Math.Abs(b.Y - a.Y) > tolerance)) continue;
            var union = cluster.Join(b);
            if (union.Long > range) continue;
            cluster = union;
            if (++count == (square ? 4 : 3) && cluster.Long >= 8) return cluster;
        }
        return null;
    }

    // Four disconnected arrows around a centre are often the move tool.
    private static bool PartOfMove(Region r, List<Region> parts, byte[] gray, int stride, int bit, IconPattern[] alternatives)
    {
        var area = r;
        int count = 0;
        foreach (var part in parts)
        {
            if (part.Y > r.Bottom + r.Long) break;
            if (part.Bottom < r.Y - r.Long || Math.Abs(part.Long - r.Long) > 2 ||
                Math.Abs(part.X - r.X) > r.Long * 2 || Math.Abs(part.Y - r.Y) > r.Long) continue;
            area = area.Join(part);
            count++;
        }
        if (count < 4 || area.Long > MaxSide || Math.Abs(area.Width - area.Height) > 3) return false;
        var parent = Extract(area, gray, stride, bit, out _);
        return parent != null && alternatives.Any(t => t.Kind == IconKind.Move && parent.Similarity(t) > .72f);
    }

    private static bool IsDetail(Region r, List<Region> parts, byte[] gray, int stride, int bit, IconPattern[] rivals)
    {
        // Components are ordered by their top row. Limit the search to the preceding vertical band.
        int low = 0, high = parts.Count;
        while (low < high)
        {
            int mid = (low + high) / 2;
            if (parts[mid].Y < r.Bottom - MaxSide) low = mid + 1;
            else high = mid;
        }
        for (int i = low; i < parts.Count; i++)
        {
            var outer = parts[i];
            if (outer.Y >= r.Y) break;
            if (outer.X >= r.X || outer.Bottom <= r.Bottom || outer.Right <= r.Right ||
                outer.Long > 5 * r.Long || Math.Min(outer.Width, outer.Height) * 2 < outer.Long) continue;
            var parent = Extract(outer, gray, stride, bit, out _);
            if (parent == null) continue;
            foreach (var rival in rivals)
                if (rival.Kind is not (null or IconKind.Maximize) && parent.Similarity(rival) >= .66f) return true;
        }
        return false;
    }

    // A four-pane mark can also be a badge printed on another application icon.
    // Require space around the mark before treating it as a standalone Start control.
    private static bool NestedLogo(Region r, byte[] gray, int w, int h)
    {
        int gap = Math.Max(4, (r.Long * 3 + 4) / 5);
        bool Edge(int start, int step, int outside, int size)
        {
            int changed = 0;
            for (int i = 0; i < size; i++, start += step)
                if (Math.Abs(gray[start] - gray[start + outside]) > 55) changed++;
            return changed * 2 >= size;
        }
        return r.X > gap && Edge(r.Y * w + r.X - 1, w, -gap, r.Height) ||
            r.Right + gap < w && Edge(r.Y * w + r.Right, w, gap, r.Height) ||
            r.Y > gap && Edge((r.Y - 1) * w + r.X, 1, -gap * w, r.Width) ||
            r.Bottom + gap < h && Edge(r.Bottom * w + r.X, 1, gap * w, r.Width);
    }

    private static bool AdjacentBar(Region r, byte[] gray, int w, int bit, bool before, int contrast)
    {
        int direction = before ? -1 : 1, sign = bit == 1 ? -1 : 1;
        int edge = before ? r.X : r.Right - 1;
        for (int gap = 2; gap <= Math.Max(3, r.Height / 3); gap++)
        {
            int x = edge + direction * gap;
            if (x < 1 || x >= w - 1) break;
            int coverage = 0;
            for (int y = r.Y; y < r.Bottom; y++)
                if ((gray[y * w + x] - gray[y * w + edge + direction]) * sign > contrast * .35) coverage++;
            if (coverage >= r.Height * .80) return true;
        }
        return false;
    }

    private static IconPattern? Extract(Region r, byte[] gray, int w, int bit, out int contrast)
    {
        contrast = 0;
        int step = r.Long > 18 ? 2 : 1;
        int left = r.X - step, top = r.Y - step, right = r.Right - 1 + step, bottom = r.Bottom - 1 + step;
        Span<byte> border = stackalloc byte[4 * (MaxSide + 4)];
        int n = 0;
        for (int x = left; x <= right; x++)
        {
            border[n++] = gray[top * w + x];
            border[n++] = gray[bottom * w + x];
        }
        for (int y = top + 1; y < bottom; y++)
        {
            border[n++] = gray[y * w + left];
            border[n++] = gray[y * w + right];
        }
        int total = 0;
        foreach (byte sample in border[..n]) total += sample;
        int bg = total / n, outside = 0;
        foreach (byte sample in border[..n])
            if (Math.Abs(sample - bg) > 26) outside++;
        if (outside * 9 > n) return null;

        int sign = bit == 1 ? -1 : 1, index = 0;
        Span<byte> ink = stackalloc byte[MaxSide * MaxSide];
        for (int y = r.Y; y < r.Bottom; y++)
        for (int x = r.X; x < r.Right; x++)
        {
            int level = Math.Max(0, (gray[y * w + x] - bg) * sign);
            contrast = Math.Max(contrast, level);
            ink[index++] = (byte)level;
        }
        if (contrast < 48) return null;
        int filled = 0;
        for (int i = 0; i < index; i++)
        {
            ink[i] = (byte)(ink[i] * 255 / contrast);
            if (ink[i] > 90) filled++;
        }
        if (filled < 8 || filled * 10 > index * 9) return null;
        return IconPattern.Create(null, ink, r.Width, r.Height, r.Width);
    }
}
