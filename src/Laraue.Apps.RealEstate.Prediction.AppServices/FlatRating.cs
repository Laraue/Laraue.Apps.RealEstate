using Laraue.Apps.RealEstate.Contracts;

namespace Laraue.Apps.RealEstate.Prediction.AppServices;

/// <summary>
/// One result for a flat from the results of its photos.
/// </summary>
public sealed record FlatRating(decimal? Grade, RatingConfidence Confidence, bool IsDesign)
{
    private const int DesignGrade = 6;

    /// <summary>
    /// The rating of a flat that photos can't tell anything about.
    /// </summary>
    public static readonly FlatRating Unknown = new(null, RatingConfidence.None, false);

    /// <summary>
    /// The seller says the flat is not finished. Photos of such flats are often renderings
    /// of the promised result, which the model can't tell from a real finish.
    /// </summary>
    public static bool IsUnfinished(string? condition, string? buildingStatus)
    {
        return condition?.EndsWith("frame", StringComparison.OrdinalIgnoreCase) == true
            // tbilisi-rent.ge: "Зеленый каркас", "Черный каркас"
            || condition?.EndsWith("каркас", StringComparison.OrdinalIgnoreCase) == true
            || string.Equals(condition, "Under renovation", StringComparison.OrdinalIgnoreCase)
            || string.Equals(buildingStatus, "Under construction", StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// How much each kind of room counts in the grade of a flat.
    /// </summary>
    private static readonly Dictionary<PhotoType, double> Weights = new()
    {
        [PhotoType.Kitchen] = 2,
        [PhotoType.Bathroom] = 2,
        [PhotoType.Room] = 1,
        [PhotoType.Hallway] = 0.5,
    };

    public static bool IsRoom(PhotoType type) => Weights.ContainsKey(type);

    /// <summary>
    /// Each kind of room is averaged first, so ten photos of one bedroom do not
    /// outweigh the only photo of the kitchen.
    /// The description of a flat that is not built yet lowers the confidence to Low, whatever the photos show:
    /// they may be renderings, and the listed condition may say the opposite.
    /// </summary>
    public static FlatRating Calculate(IEnumerable<PhotoRecognition> photos, DescriptionTags tags = DescriptionTags.None)
    {
        var graded = photos
            .Where(x => x.Grade is not null && IsRoom(x.Type))
            .ToArray();

        if (graded.Length == 0)
        {
            return Unknown;
        }

        var rooms = graded.GroupBy(x => x.Type).ToArray();
        var grade = rooms.Sum(room => Weights[room.Key] * room.Average(x => x.Grade!.Value))
            / rooms.Sum(room => Weights[room.Key]);

        var wetRooms = rooms.Count(x => x.Key is PhotoType.Kitchen or PhotoType.Bathroom);
        var confidence = tags.HasFlag(DescriptionTags.NotBuiltYet) ? RatingConfidence.Low
            : wetRooms == 2 && graded.Length >= 4 ? RatingConfidence.High
            : wetRooms > 0 ? RatingConfidence.Medium
            : RatingConfidence.Low;

        // most graded photos are design, and there are enough of them to say so
        var isDesign = graded.Length >= 3 && graded.Count(x => x.Grade == DesignGrade) * 2 > graded.Length;

        return new FlatRating((decimal)Math.Round(grade, 1), confidence, isDesign);
    }
}
