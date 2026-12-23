using Laraue.Apps.RealEstate.Contracts;
using Microsoft.Extensions.Options;
using Microsoft.ML.OnnxRuntime;
using Microsoft.ML.OnnxRuntime.Tensors;
using SkiaSharp;

namespace Laraue.Apps.RealEstate.Prediction.AppServices;

/// <summary>
/// What the model sees on one photo. Only rooms have a grade, from 1 to 6.
/// </summary>
public sealed record PhotoRecognition(PhotoType Type, int? Grade)
{
    /// <summary>
    /// See <see cref="PhotoFingerprint"/>.
    /// </summary>
    public long Fingerprint { get; init; }
}

public interface IPhotoRecognizer
{
    /// <summary>
    /// Recognize an image file, null when it can't be read as an image.
    /// </summary>
    PhotoRecognition? Recognize(byte[] file);

    /// <summary>
    /// The fingerprint alone, without the model. Null when the file can't be read as an image.
    /// </summary>
    long? GetFingerprint(byte[] file);

    /// <summary>
    /// Frees the model while there is nothing to recognize. The next photo loads it again.
    /// </summary>
    void Release();
}

/// <summary>
/// Runs renovation.onnx on CPU. Register as a singleton. The model is loaded by the first photo and kept
/// until <see cref="Release"/>, so it takes no memory while the worker has nothing to grade.
/// </summary>
public sealed class PhotoRecognizer : IPhotoRecognizer, IDisposable
{
    private const int Size = 336;

    private readonly RecognitionOptions _options;
    private readonly Lock _lock = new();
    private InferenceSession? _session;

    public PhotoRecognizer(IOptions<RecognitionOptions> options)
    {
        _options = options.Value;
    }

    public PhotoRecognition? Recognize(byte[] file)
    {
        var photo = ReadPhoto(file);
        if (photo is null)
        {
            return null;
        }

        var tensor = new DenseTensor<float>(ToPixels(photo), [1, 3, Size, Size]);
        var input = NamedOnnxValue.CreateFromTensor("pixels", tensor);
        IDisposableReadOnlyCollection<DisposableNamedOnnxValue> outputs;
        lock (_lock)
        {
            outputs = (_session ??= Load()).Run([input], ["type", "grade"]);
        }

        using var _ = outputs;

        var probabilities = outputs.First(x => x.Name == "type").AsEnumerable<float>().ToArray();
        var type = (PhotoType)Array.IndexOf(probabilities, probabilities.Max());
        var grade = (int)outputs.First(x => x.Name == "grade").AsEnumerable<long>().First();

        return new PhotoRecognition(type, FlatRating.IsRoom(type) ? grade : null)
        {
            Fingerprint = PhotoFingerprint.Calculate(photo, Size, Size),
        };
    }

    public long? GetFingerprint(byte[] file)
    {
        // from the same square as in Recognize, so a photo gets one fingerprint whichever way it comes
        return ReadPhoto(file) is { } photo ? PhotoFingerprint.Calculate(photo, Size, Size) : null;
    }

    /// <summary>
    /// The photo stretched to a square, interleaved RGB bytes.
    /// </summary>
    private static byte[]? ReadPhoto(byte[] file)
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

        return PillowResize.Resize(rgb, info.Width, info.Height, Size, Size);
    }

    /// <summary>
    /// The photo as the model was trained on it: channels first, 0..1.
    /// </summary>
    private static float[] ToPixels(byte[] photo)
    {
        var pixels = new float[3 * Size * Size];
        for (var i = 0; i < Size * Size; i++)
        {
            for (var channel = 0; channel < 3; channel++)
            {
                pixels[channel * Size * Size + i] = photo[i * 3 + channel] / 255f;
            }
        }

        return pixels;
    }

    public void Release()
    {
        lock (_lock)
        {
            _session?.Dispose();
            _session = null;
        }
    }

    public void Dispose() => Release();

    private InferenceSession Load()
    {
        using var sessionOptions = new SessionOptions
        {
            IntraOpNumThreads = _options.Threads,
            InterOpNumThreads = 1,
            // the arena keeps the peak memory reserved, the server has little of it
            EnableCpuMemArena = false,
        };

        return new InferenceSession(_options.ModelPath, sessionOptions);
    }
}
