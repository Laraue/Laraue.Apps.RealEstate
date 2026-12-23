namespace Laraue.Apps.RealEstate.Contracts;

/// <summary>
/// How much the site has looked at: the numbers shown under the list.
/// </summary>
/// <param name="Flats">Flats that are shown.</param>
/// <param name="PhotosAnalyzed">Photos of the shown flats that the photo model has recognized.</param>
/// <param name="DescriptionsRead">Shown flats whose description the text model has read.</param>
/// <param name="FlatsWithRiskFlags">
/// Shown flats that a "trusted" search leaves out: with a risk flag, or with a description not read yet.
/// </param>
public sealed record AdvertisementStatsDto(int Flats, int PhotosAnalyzed, int DescriptionsRead, int FlatsWithRiskFlags);
