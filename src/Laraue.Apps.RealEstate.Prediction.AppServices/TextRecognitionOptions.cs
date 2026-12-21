namespace Laraue.Apps.RealEstate.Prediction.AppServices;

public sealed class TextRecognitionOptions
{
    /// <summary>
    /// Path to description-tags.onnx. The file is not a part of the repository. Next to it lie
    /// description-tags.tags.json (the tags in the order of the model outputs) and
    /// description-tags.thresholds.json (the probability from which a tag is on).
    /// </summary>
    public required string ModelPath { get; init; }

    /// <summary>
    /// The number written to <c>TextModelVersion</c> of the flats tagged by this file. Raise it with a new file.
    /// </summary>
    public required int Version { get; init; }

    /// <summary>
    /// CPU threads used by the model.
    /// </summary>
    public required int Threads { get; init; }
}
