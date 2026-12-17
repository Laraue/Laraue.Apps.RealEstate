namespace Laraue.Apps.RealEstate.Contracts;

/// <summary>
/// A place that has flats on sale.
/// </summary>
public sealed record AreaDto(string District, string? Subdistrict, int Count);
