namespace Laraue.Apps.RealEstate.Prediction.AppServices;

public sealed class RecognitionOptions
{
    /// <summary>
    /// Path to renovation.onnx. The file is not a part of the repository.
    /// </summary>
    public required string ModelPath { get; init; }

    /// <summary>
    /// CPU threads used by the model.
    /// </summary>
    public int Threads { get; init; } = 2;

    /// <summary>
    /// The least time between two photo downloads.
    /// </summary>
    public TimeSpan RequestDelay { get; init; } = TimeSpan.FromMilliseconds(500);

    public string UserAgent { get; init; } = "flat-crawler/1.0";
}
