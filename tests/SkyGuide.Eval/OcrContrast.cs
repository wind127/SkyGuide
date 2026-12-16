using System.Windows.Media;
using System.Windows.Media.Imaging;
using SkyGuide.Desktop.Platform;

namespace SkyGuide.Eval;

internal static class OcrContrast
{
    /// <summary>Turn text on dark or saturated buttons into dark glyphs without changing its position.</summary>
    public static Pixels Normalize(Pixels source, double zoom)
    {
        int w = source.Width, h = source.Height;
        int stride = w + 1;
        int[] sum = new int[(w + 1) * (h + 1)];
        byte[] gray = new byte[w * h];
        for (var y = 0; y < h; y++)
        {
            int line = 0;
            for (var x = 0; x < w; x++)
            {
                int i = y * w + x, p = i * 4;
                byte luma = (byte)((source.Bgra[p] * 3 + source.Bgra[p + 1] * 8 + source.Bgra[p + 2] * 5) / 16);
                gray[i] = luma;
                line += luma;
                sum[(y + 1) * stride + x + 1] = sum[y * stride + x + 1] + line;
            }
        }
        byte[] output = new byte[w * h * 4];
        const int radius = 10;
        for (var y = 0; y < h; y++)
        {
            int top = Math.Max(y - radius, 0), bottom = Math.Min(h, y + radius + 1);
            for (var x = 0; x < w; x++)
            {
                int left = Math.Max(x - radius, 0), right = Math.Min(w, x + radius + 1);
                int total = sum[bottom * stride + right] + sum[top * stride + left]
                            - sum[top * stride + right] - sum[bottom * stride + left];
                int mean = total / ((right - left) * (bottom - top));
                int i = y * w + x;
                int contrast = mean < 145 ? gray[i] - mean : mean - gray[i];
                byte v = (byte)Math.Clamp(300 - 3 * contrast, 0, 255);
                output[4 * i] = output[4 * i + 1] = output[4 * i + 2] = v;
                output[4 * i + 3] = 255;
            }
        }
        return Scale(new(w, h, output), zoom);
    }

    public static Pixels Scale(Pixels image, double zoom)
    {
        double ratio = Math.Min(zoom, 2400d / Math.Max(image.Width, image.Height));
        return ratio <= 1 ? image : Pixels.From(new TransformedBitmap(image.Bitmap(), new ScaleTransform(ratio, ratio)));
    }
}
