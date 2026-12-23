using Laraue.Apps.RealEstate.Contracts;
using Laraue.Apps.RealEstate.Crawling.Contracts;
using Laraue.Apps.RealEstate.DataAccess;
using Laraue.Apps.RealEstate.DataAccess.Models;
using Laraue.Core.DateTime.Services.Abstractions;
using Microsoft.EntityFrameworkCore;
using Advertisement = Laraue.Apps.RealEstate.Crawling.Contracts.Advertisement;
using TransportStop = Laraue.Apps.RealEstate.DataAccess.Models.TransportStop;

namespace Laraue.Apps.RealEstate.Crawling.AppServices;

public interface IAdvertisementProcessor
{
    /// <summary>
    /// Insert the new advertisements and update the existing ones.
    /// </summary>
    /// <returns>Identifiers of the saved advertisements.</returns>
    Task<long[]> ProcessAsync(
        IReadOnlyCollection<Advertisement> advertisements,
        AdvertisementSource source,
        long cityId,
        CancellationToken ct = default);
}

public sealed class AdvertisementProcessor(
    AdvertisementsDbContext dbContext,
    IDateTimeProvider dateTimeProvider) : IAdvertisementProcessor
{
    public async Task<long[]> ProcessAsync(
        IReadOnlyCollection<Advertisement> advertisements,
        AdvertisementSource source,
        long cityId,
        CancellationToken ct = default)
    {
        if (advertisements.Count == 0)
        {
            return [];
        }

        await using var transaction = await dbContext.Database.BeginTransactionAsync(ct);

        // the job keeps one context for the whole session
        dbContext.ChangeTracker.Clear();

        var parsed = advertisements.DistinctBy(x => x.Id).ToArray();
        var sourceIds = parsed.Select(x => x.Id).ToArray();

        var existing = await dbContext.Advertisements
            .Include(x => x.LinkedImages)
            .Include(x => x.TransportStops)
            .Where(x => x.SourceType == source && sourceIds.Contains(x.SourceId))
            .ToDictionaryAsync(x => x.SourceId, ct);

        var images = await GetImagesAsync(parsed, ct);
        var stops = await GetStopsAsync(parsed, cityId, ct);
        var houses = await GetHousesAsync(parsed, cityId, ct);

        var saved = new List<DataAccess.Models.Advertisement>();
        foreach (var item in parsed)
        {
            var now = dateTimeProvider.UtcNow;
            if (!existing.TryGetValue(item.Id, out var model))
            {
                model = new DataAccess.Models.Advertisement { FirstTimeCrawledAt = now };
                dbContext.Add(model);
            }

            Fill(model, item, source, cityId, now);

            model.House = item.Street is not null && item.HouseNumber is not null
                ? houses[(item.Street, AddressNormalizer.NormalizeHouseNumber(item.HouseNumber))]
                : null;
            if (model.House is null)
            {
                model.HouseId = null;
            }

            SetImages(model, item, images);
            SetStops(model, item, stops);
            saved.Add(model);
        }

        await dbContext.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);

        return saved.Select(x => x.Id).ToArray();
    }

    private static void Fill(
        DataAccess.Models.Advertisement model,
        Advertisement parsed,
        AdvertisementSource source,
        long cityId,
        DateTime now)
    {
        model.SourceType = source;
        model.SourceId = parsed.Id;
        model.Link = parsed.Link;
        model.CityId = cityId;
        model.TotalPrice = parsed.TotalPrice;
        model.ListedPrice = parsed.ListedPrice;
        model.Currency = parsed.Currency;
        model.RoomsCount = parsed.RoomsCount;
        model.TotalFloorsNumber = parsed.TotalFloorsNumber;
        // the tags come from these fields, so a change of any needs new ones
        if (model.ShortDescription != parsed.ShortDescription
            || model.Square != parsed.Square
            || model.FloorNumber != parsed.FloorNumber
            || model.Condition != parsed.Condition
            || model.BuildingStatus != parsed.BuildingStatus)
        {
            model.TextTags = DescriptionTags.None;
            model.TextAnalyzedAt = null;
            model.TextModelVersion = null;
        }

        model.FloorNumber = parsed.FloorNumber;
        model.Square = parsed.Square;
        model.ShortDescription = parsed.ShortDescription;
        model.UpdatedAt = parsed.UpdatedAt;
        model.PublishedAt = parsed.PublishedAt;
        model.FlatType = parsed.FlatType;
        var area = AreaNames.Normalize(parsed.District, parsed.Subdistrict);
        model.District = area.District;
        model.Subdistrict = area.Subdistrict;
        model.Street = parsed.Street;
        model.Latitude = parsed.Latitude;
        model.Longitude = parsed.Longitude;
        model.Condition = parsed.Condition;
        model.BuildingStatus = parsed.BuildingStatus;
        model.CrawledAt = now;
        // the listing changed, so it has to be scored again
        model.PredictedAt = null;
        model.ReadyAt = null;
        model.DeletedAt = null;
    }

    private async Task<Dictionary<string, Image>> GetImagesAsync(Advertisement[] advertisements, CancellationToken ct)
    {
        var urls = advertisements.SelectMany(x => x.ImageLinks).Distinct().ToArray();

        var images = await dbContext.Images
            .Where(x => urls.Contains(x.Url))
            .ToDictionaryAsync(x => x.Url, ct);

        foreach (var url in urls.Where(url => !images.ContainsKey(url)))
        {
            images[url] = new Image { Url = url, LastAvailableAt = dateTimeProvider.UtcNow };
            dbContext.Add(images[url]);
        }

        return images;
    }

    private async Task<Dictionary<string, TransportStop>> GetStopsAsync(
        Advertisement[] advertisements,
        long cityId,
        CancellationToken ct)
    {
        var names = advertisements.SelectMany(x => x.TransportStops).Select(x => x.Name).Distinct().ToArray();

        var stops = await dbContext.TransportStops
            .Where(x => x.CityId == cityId && names.Contains(x.Name))
            .ToDictionaryAsync(x => x.Name, ct);

        foreach (var name in names.Where(name => !stops.ContainsKey(name)))
        {
            stops[name] = new TransportStop { CityId = cityId, Name = name, Color = string.Empty };
            dbContext.Add(stops[name]);
        }

        return stops;
    }

    private async Task<Dictionary<(string Street, string Number), House>> GetHousesAsync(
        Advertisement[] advertisements,
        long cityId,
        CancellationToken ct)
    {
        var addresses = advertisements
            .Where(x => x.Street is not null && x.HouseNumber is not null)
            .Select(x => (Street: x.Street!, Number: AddressNormalizer.NormalizeHouseNumber(x.HouseNumber!)))
            .Distinct()
            .ToArray();

        var streetNames = addresses.Select(x => x.Street).Distinct().ToArray();

        var streets = await dbContext.Streets
            .Where(x => x.CityId == cityId && streetNames.Contains(x.Name))
            .ToDictionaryAsync(x => x.Name, ct);

        var numbers = addresses.Select(x => x.Number).Distinct().ToArray();
        var known = await dbContext.Houses
            .Include(x => x.Street)
            .Where(x => x.Street.CityId == cityId
                && streetNames.Contains(x.Street.Name)
                && numbers.Contains(x.Number))
            .ToListAsync(ct);

        var houses = known.ToDictionary(x => (x.Street.Name, x.Number));

        foreach (var address in addresses.Where(address => !houses.ContainsKey(address)))
        {
            if (!streets.TryGetValue(address.Street, out var street))
            {
                street = new Street { CityId = cityId, Name = address.Street };
                streets[address.Street] = street;
            }

            var house = new House
            {
                Street = street,
                Number = address.Number,
                NumberNormalized = AddressNormalizer.NormalizeForSearch(address.Number),
            };

            houses[address] = house;
            dbContext.Add(house);
        }

        return houses;
    }

    private void SetImages(
        DataAccess.Models.Advertisement model,
        Advertisement parsed,
        Dictionary<string, Image> images)
    {
        var wanted = parsed.ImageLinks.Distinct().Select(url => images[url]).ToArray();
        var wantedIds = wanted.Where(x => x.Id != 0).Select(x => x.Id).ToHashSet();

        foreach (var link in model.LinkedImages.Where(x => !wantedIds.Contains(x.ImageId)).ToArray())
        {
            dbContext.Remove(link);
        }

        var linked = model.LinkedImages.Select(x => x.ImageId).ToHashSet();
        foreach (var image in wanted.Where(x => x.Id == 0 || !linked.Contains(x.Id)))
        {
            dbContext.Add(new AdvertisementImage { Advertisement = model, Image = image });
        }
    }

    private void SetStops(
        DataAccess.Models.Advertisement model,
        Advertisement parsed,
        Dictionary<string, TransportStop> stops)
    {
        dbContext.RemoveRange(model.TransportStops.ToArray());

        foreach (var stop in parsed.TransportStops)
        {
            dbContext.Add(new AdvertisementTransportStop
            {
                Advertisement = model,
                TransportStop = stops[stop.Name],
                DistanceInMinutes = stop.Minutes,
                DistanceType = stop.DistanceType,
            });
        }
    }
}
