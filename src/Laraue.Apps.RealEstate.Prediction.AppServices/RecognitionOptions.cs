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
    public required int Threads { get; init; }

    /// <summary>
    /// The least time between two photo downloads.
    /// </summary>
    public required TimeSpan RequestDelay { get; init; }

    public required string UserAgent { get; init; }
}
