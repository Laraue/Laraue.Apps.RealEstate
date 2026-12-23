namespace Laraue.Apps.RealEstate.Contracts;

/// <summary>
/// Another advertisement of the same flat: what is needed to show it and to build the address of its page.
/// </summary>
public sealed record OtherAdvertisementDto
{
    public required long Id { get; init; }

    public required string SourceName { get; init; }

    public required string Link { get; init; }

    public required decimal TotalPrice { get; init; }

    public required decimal Square { get; init; }

    public required int RoomsCount { get; init; }

    public required string? District { get; init; }

    public required DateTime UpdatedAt { get; init; }
}
