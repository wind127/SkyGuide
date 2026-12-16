using System.IO;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using Microsoft.ML.OnnxRuntime;
using SkyGuide.Core;

namespace SkyGuide.Desktop.Platform;

/// <summary>Horizontal UI text detection (DB) and CTC decoding using unmodified PP-OCR mobile ONNX weights.</summary>
internal sealed class NeuralOcr : IDisposable
{
    private readonly InferenceSession _detect;
    private readonly InferenceSession _recognize;
    private readonly string[] _characters;
    private readonly object _sync = new();

    public NeuralOcr(string folder)
    {
        using var config = new SessionOptions
        {
            IntraOpNumThreads = 2,
            InterOpNumThreads = 1,
            EnableMemoryPattern = false,
            EnableCpuMemArena = true
        };
        _detect = new InferenceSession(Path.Combine(folder, "det.onnx"), config);
        try
        {
            _recognize = new InferenceSession(Path.Combine(folder, "rec.onnx"), config);
            _characters = ["", .. _recognize.ModelMetadata.CustomMetadataMap["character"].Split('\n'), " "];
        }
        catch
        {
            _recognize?.Dispose();
            _detect.Dispose();
            throw;
        }
    }

    // Owned by one reader, never shared between lessons. Do not keep crops or source pixels.
    internal sealed class RegionCache
    {
        public Dictionary<string, string> Previous { get; set; } = [];
        public int Hits { get; set; }
    }

    public IReadOnlyList<Label> Read(Pixels image, CancellationToken ct, RegionCache? cache = null)
    {
        lock (_sync)
        {
            ct.ThrowIfCancellationRequested();
            using var options = new RunOptions();
            using var registration = ct.Register(() => options.Terminate = true);
            var labels = new List<Label>();
            var next = new Dictionary<string, string>();
            int hits = 0;
            foreach (var rect in Regions(image, options))
            {
                ct.ThrowIfCancellationRequested();
                const int h = 48;
                int w = Math.Clamp((int)Math.Ceiling(rect.Width * h / rect.Height / 8) * 8, 32, 840);
                float[] input = Resize(image, rect, w, h, false);
                // A change of a single feature byte requires new inference. Always recompute the region bounds.
                string key = cache == null ? "" : Convert.ToHexString(SHA256.HashData(MemoryMarshal.AsBytes(input.AsSpan())));
                string text;
                if (cache != null && cache.Previous.TryGetValue(key, out string? previous))
                {
                    hits++;
                    text = previous;
                }
                else text = Recognize(input, w, h, options);
                if (cache != null) next[key] = text;
                if (text.Length is > 0 and <= 240)
                    labels.Add(new(text, rect.RelativeTo(new(0, 0, image.Width, image.Height))));
            }
            ct.ThrowIfCancellationRequested();
            if (cache != null) (cache.Previous, cache.Hits) = (next, hits);
            return labels;
        }
    }

    private List<Box> Regions(Pixels image, RunOptions options)
    {
        const int limit = 960;
        double scale = Math.Min(1, limit / (double)Math.Max(image.Width, image.Height));
        int Align(int value) => Math.Max(32, 32 * (int)Math.Round(value * scale / 32));
        int w = Align(image.Width), h = Align(image.Height);
        var full = new Box(0, 0, image.Width, image.Height);
        var input = Resize(image, full, w, h, true);
        using var tensor = OrtValue.CreateTensorValueFromMemory(input, [1, 3, h, w]);
        using var result = _detect.Run(options, _detect.InputNames, [tensor], _detect.OutputNames);
        var probabilities = result.First().GetTensorDataAsSpan<float>();
        if (probabilities.Length != w * h) throw new InvalidDataException("Unexpected text detector output.");

        // Connected components on DB's shrunken probability map. UI text is assumed axis-aligned.
        var mask = new byte[probabilities.Length];
        for (int i = 0; i < mask.Length; i++) mask[i] = probabilities[i] >= .30f ? (byte)1 : (byte)0;
        var queue = new int[mask.Length];
        var boxes = new List<Box>();
        for (var first = 0; first < mask.Length; first++)
        {
            if (mask[first] == 0) continue;
            int count = 1;
            int x1 = w, y1 = h, x2 = 0, y2 = 0;
            float total = 0;
            queue[0] = first;
            mask[first] = 0;
            void Visit(int next)
            {
                if (mask[next] == 0) return;
                mask[next] = 0;
                queue[count++] = next;
            }

            for (int cursor = 0; cursor < count; cursor++)
            {
                int id = queue[cursor];
                total += probabilities[id];
                int x = id % w, y = id / w;
                x1 = Math.Min(x1, x);
                x2 = Math.Max(x2, x + 1);
                y1 = Math.Min(y1, y);
                y2 = Math.Max(y2, y + 1);
                if (x > 0) Visit(id - 1);
                if (x + 1 < w) Visit(id + 1);
                if (y > 0) Visit(id - w);
                if (y + 1 < h) Visit(id + w);
            }
            if (count < 12 || total / count < .53f || x2 - x1 < 3 || y2 - y1 < 3) continue;
            var region = new Box(x1, y1, x2 - x1, y2 - y1);
            var margin = 1.65 * region.Area / (2 * (region.Width + region.Height));
            var expanded = region.Pad(margin).RelativeTo(new(0, 0, w, h)).MapTo(full).Intersect(full);
            if (expanded.IsValid && expanded.Height >= 6 && expanded.Width >= 6)
                boxes.Add(expanded);
        }
        return boxes.OrderByDescending(b => b.Height).Take(100).OrderBy(b => b.Y).ThenBy(b => b.X).ToList();
    }

    private string Recognize(float[] input, int w, int h, RunOptions options)
    {
        using var tensor = OrtValue.CreateTensorValueFromMemory(input, [1, 3, h, w]);
        using var result = _recognize.Run(options, _recognize.InputNames, [tensor], _recognize.OutputNames);
        var scores = result.First().GetTensorDataAsSpan<float>();
        int classes = (int)result.First().GetTensorTypeAndShape().Shape[^1];
        if (classes > _characters.Length || classes <= 1) throw new InvalidDataException("Invalid OCR alphabet.");

        int previous = -1, count = 0;
        float confidence = 0;
        var text = new StringBuilder();
        for (int offset = 0; offset < scores.Length; offset += classes)
        {
            var step = scores.Slice(offset, classes);
            int best = 0;
            for (var i = 1; i < classes; i++) if (step[i] > step[best]) best = i;
            if (best != 0 && best != previous)
            {
                text.Append(_characters[best]);
                confidence += step[best];
                count++;
            }
            previous = best;
        }
        return count != 0 && confidence / count >= .64f ? text.ToString().Trim() : "";
    }

    // Bilinear sampling straight into the model's BGR, NCHW input. No temporary crops or image files.
    private static float[] Resize(Pixels image, Box rect, int w, int h, bool detection)
    {
        var output = new float[w * h * 3];
        ReadOnlySpan<float> mean = detection ? [.485f, .456f, .406f] : [.5f, .5f, .5f];
        ReadOnlySpan<float> std = detection ? [.229f, .224f, .225f] : [.5f, .5f, .5f];
        var data = image.Bgra;
        for (int y = 0; y < h; y++)
        {
            double py = Math.Clamp(rect.Y + (y + .5) * rect.Height / h - .5, 0, image.Height - 1);
            int y0 = (int)py, y1 = Math.Min(y0 + 1, image.Height - 1);
            float fy = (float)(py - y0);
            for (int x = 0; x < w; x++)
            {
                double px = Math.Clamp(rect.X + (x + .5) * rect.Width / w - .5, 0, image.Width - 1);
                int x0 = (int)px, x1 = Math.Min(x0 + 1, image.Width - 1);
                float fx = (float)(px - x0);
                int lt = 4 * (y0 * image.Width + x0), rt = 4 * (y0 * image.Width + x1);
                int lb = 4 * (y1 * image.Width + x0), rb = 4 * (y1 * image.Width + x1);
                for (int c = 0; c < 3; c++)
                {
                    float top = data[lt + c] * (1 - fx) + data[rt + c] * fx;
                    float bottom = data[lb + c] * (1 - fx) + data[rb + c] * fx;
                    float value = (top * (1 - fy) + bottom * fy) / 255f;
                    output[c * w * h + y * w + x] = (value - mean[c]) / std[c];
                }
            }
        }
        return output;
    }

    public void Dispose()
    {
        _detect.Dispose();
        _recognize.Dispose();
    }
}
