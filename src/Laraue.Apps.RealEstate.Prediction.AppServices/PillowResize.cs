namespace Laraue.Apps.RealEstate.Prediction.AppServices;

/// <summary>
/// Bilinear resize that gives the same bytes as Pillow, which prepared the training photos.
/// Pillow averages all source pixels a target pixel covers; the usual bilinear resize takes only
/// the nearest four, and the model then sees a different picture. Port of Pillow's Resample.c.
/// </summary>
public static class PillowResize
{
    private const int Channels = 3;
    private const int PrecisionBits = 22;

    /// <summary>
    /// Resize an image stored as interleaved RGB bytes.
    /// </summary>
    public static byte[] Resize(byte[] rgb, int width, int height, int newWidth, int newHeight)
    {
        var result = width == newWidth ? rgb : Horizontal(rgb, width, height, newWidth);

        return height == newHeight ? result : Vertical(result, newWidth, height, newHeight);
    }

    private static byte[] Horizontal(byte[] source, int width, int height, int newWidth)
    {
        var target = new byte[newWidth * height * Channels];
        var windows = GetWindows(width, newWidth);

        for (var y = 0; y < height; y++)
        {
            for (var x = 0; x < newWidth; x++)
            {
                var (start, weights) = windows[x];
                for (var channel = 0; channel < Channels; channel++)
                {
                    var sum = 1 << (PrecisionBits - 1);
                    for (var i = 0; i < weights.Length; i++)
                    {
                        sum += source[(y * width + start + i) * Channels + channel] * weights[i];
                    }

                    target[(y * newWidth + x) * Channels + channel] = (byte)Math.Clamp(sum >> PrecisionBits, 0, 255);
                }
            }
        }

        return target;
    }

    private static byte[] Vertical(byte[] source, int width, int height, int newHeight)
    {
        var target = new byte[width * newHeight * Channels];
        var windows = GetWindows(height, newHeight);
        var rowLength = width * Channels;

        for (var y = 0; y < newHeight; y++)
        {
            var (start, weights) = windows[y];
            for (var x = 0; x < rowLength; x++)
            {
                var sum = 1 << (PrecisionBits - 1);
                for (var i = 0; i < weights.Length; i++)
                {
                    sum += source[(start + i) * rowLength + x] * weights[i];
                }

                target[y * rowLength + x] = (byte)Math.Clamp(sum >> PrecisionBits, 0, 255);
            }
        }

        return target;
    }

    private static (int Start, int[] Weights)[] GetWindows(int size, int newSize)
    {
        var scale = (double)size / newSize;
        var filterScale = Math.Max(scale, 1);
        var result = new (int, int[])[newSize];

        for (var target = 0; target < newSize; target++)
        {
            var center = (target + 0.5) * scale;
            var start = Math.Max((int)(center - filterScale + 0.5), 0);
            var end = Math.Min((int)(center + filterScale + 0.5), size);

            var weights = new double[end - start];
            var total = 0.0;
            for (var i = 0; i < weights.Length; i++)
            {
                weights[i] = Math.Max(0, 1 - Math.Abs((i + start - center + 0.5) / filterScale));
                total += weights[i];
            }

            result[target] = (start, weights.Select(w => (int)(0.5 + w / total * (1 << PrecisionBits))).ToArray());
        }

        return result;
    }
}
