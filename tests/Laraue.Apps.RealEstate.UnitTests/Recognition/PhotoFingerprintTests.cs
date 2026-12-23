using System.Numerics;
using Laraue.Apps.RealEstate.Prediction.AppServices;
using Microsoft.Extensions.Options;
using SkiaSharp;
using Xunit;

namespace Laraue.Apps.RealEstate.UnitTests.Recognition;

public class PhotoFingerprintTests
{
    // the model is loaded by the first Recognize only, a fingerprint does not need it
    private readonly PhotoRecognizer _recognizer = new(Options.Create(new RecognitionOptions
    {
        ModelPath = "",
        Threads = 1,
        RequestDelay = TimeSpan.Zero,
        UserAgent = "tests",
    }));

    [Fact]
    public void Calculate_ReadsRowsFromTheTopLeft()
    {
        // 9x8, so every cell is one pixel; only the first pixel is brighter than its right neighbour
        var rgb = new byte[9 * 8 * 3];
        rgb[0] = rgb[1] = rgb[2] = 255;

        Assert.Equal(long.MinValue, PhotoFingerprint.Calculate(rgb, 9, 8));
    }

    [Fact]
    public void GetFingerprint_SamePictureInAnotherSizeAndQuality_IsAlmostTheSame()
    {
        var original = _recognizer.GetFingerprint(Draw(seed: 1, 1200, 900, quality: 95));
        var copy = _recognizer.GetFingerprint(Draw(seed: 1, 640, 480, quality: 50));

        Assert.True(Distance(original, copy) <= 4);
    }

    [Fact]
    public void GetFingerprint_AnotherPicture_IsFarAway()
    {
        var first = _recognizer.GetFingerprint(Draw(seed: 1, 640, 480, quality: 90));
        var second = _recognizer.GetFingerprint(Draw(seed: 2, 640, 480, quality: 90));

        Assert.True(Distance(first, second) > 12);
    }

    [Fact]
    public void GetFingerprint_BlankPicture_IsNone()
    {
        using var bitmap = new SKBitmap(640, 480);
        bitmap.Erase(SKColors.White);
        using var data = bitmap.Encode(SKEncodedImageFormat.Png, 100);

        Assert.Equal(PhotoFingerprint.None, _recognizer.GetFingerprint(data.ToArray()));
    }

    [Fact]
    public void GetFingerprint_NotAnImage_IsNull()
    {
        Assert.Null(_recognizer.GetFingerprint([1, 2, 3]));
    }

    private static int Distance(long? first, long? second)
    {
        return BitOperations.PopCount((ulong)(first!.Value ^ second!.Value));
    }

    /// <summary>
    /// A picture of 6x5 gray rectangles, the same for one seed in any size.
    /// </summary>
    private static byte[] Draw(int seed, int width, int height, int quality)
    {
        var random = new Random(seed);
        using var bitmap = new SKBitmap(width, height);
        using var canvas = new SKCanvas(bitmap);
        for (var row = 0; row < 5; row++)
        {
            for (var column = 0; column < 6; column++)
            {
                var gray = (byte)random.Next(256);
                using var paint = new SKPaint { Color = new SKColor(gray, gray, gray) };
                canvas.DrawRect(column * width / 6f, row * height / 5f, width / 6f + 1, height / 5f + 1, paint);
            }
        }

        using var data = bitmap.Encode(SKEncodedImageFormat.Jpeg, quality);

        return data.ToArray();
    }
}
