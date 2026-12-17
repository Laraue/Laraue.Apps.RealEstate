using Laraue.Apps.RealEstate.Contracts;
using Microsoft.Extensions.Options;
using Microsoft.ML.OnnxRuntime;
using Microsoft.ML.OnnxRuntime.Tensors;
using SkiaSharp;

namespace Laraue.Apps.RealEstate.Prediction.AppServices;

/// <summary>
/// What the model sees on one photo. Only rooms have a grade, from 1 to 6.
/// </summary>
public sealed record PhotoRecognition(PhotoType Type, int? Grade);

public interface IPhotoRecognizer
{
    /// <summary>
    /// Recognize an image file, null when it can't be read as an image.
    /// </summary>
    PhotoRecognition? Recognize(byte[] file);
}

/// <summary>
/// Runs renovation.onnx on CPU. Register as a singleton.
/// </summary>
public sealed class PhotoRecognizer : IPhotoRecognizer, IDisposable
{
    private const int Size = 336;

    private readonly InferenceSession _session;

    public PhotoRecognizer(IOptions<RecognitionOptions> options)
    {
        using var sessionOptions = new SessionOptions
        {
            IntraOpNumThreads = options.Value.Threads,
            InterOpNumThreads = 1,
            // the arena keeps the peak memory reserved, the server has little of it
            EnableCpuMemArena = false,
        };

        _session = new InferenceSession(options.Value.ModelPath, sessionOptions);
    }

    public PhotoRecognition? Recognize(byte[] file)
    {
        var pixels = ReadPixels(file);
        if (pixels is null)
        {
            return null;
        }

        var input = NamedOnnxValue.CreateFromTensor("pixels", new DenseTensor<float>(pixels, [1, 3, Size, Size]));
        using var outputs = _session.Run([input], ["type", "grade"]);

        var probabilities = outputs.First(x => x.Name == "type").AsEnumerable<float>().ToArray();
        var type = (PhotoType)Array.IndexOf(probabilities, probabilities.Max());
        var grade = (int)outputs.First(x => x.Name == "grade").AsEnumerable<long>().First();

        return new PhotoRecognition(type, FlatRating.IsRoom(type) ? grade : null);
    }

    /// <summary>
    /// The photo as the model was trained on it: stretched to a square, channels first, 0..1.
    /// </summary>
    private static float[]? ReadPixels(byte[] file)
    {
        using var data = SKData.CreateCopy(file);
        using var codec = SKCodec.Create(data);
        if (codec is null)
        {
            return null;
        }

        // no color space, so the stored values are taken as they are
        var info = new SKImageInfo(codec.Info.Width, codec.Info.Height, SKColorType.Rgba8888, SKAlphaType.Unpremul);
        using var bitmap = new SKBitmap(info);
        if (codec.GetPixels(info, bitmap.GetPixels()) is not (SKCodecResult.Success or SKCodecResult.IncompleteInput))
        {
            return null;
        }

        var rgba = bitmap.GetPixelSpan();
        var rgb = new byte[info.Width * info.Height * 3];
        for (var i = 0; i < info.Width * info.Height; i++)
        {
            rgba.Slice(i * 4, 3).CopyTo(rgb.AsSpan(i * 3, 3));
        }

        var resized = PillowResize.Resize(rgb, info.Width, info.Height, Size, Size);

        var pixels = new float[3 * Size * Size];
        for (var i = 0; i < Size * Size; i++)
        {
            for (var channel = 0; channel < 3; channel++)
            {
                pixels[channel * Size * Size + i] = resized[i * 3 + channel] / 255f;
            }
        }

        return pixels;
    }

    public void Dispose()
    {
        _session.Dispose();
    }
}
