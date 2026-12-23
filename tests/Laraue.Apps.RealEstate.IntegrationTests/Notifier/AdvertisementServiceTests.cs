using Laraue.Apps.RealEstate.AppServices.Services;
using Laraue.Apps.RealEstate.Contracts;
using Laraue.Apps.RealEstate.DataAccess.Models;
using Laraue.Core.DataAccess.Contracts;
using Xunit;
using Xunit.Categories;

namespace Laraue.Apps.RealEstate.IntegrationTests.Notifier;

[IntegrationTest]
public sealed class AdvertisementServiceTests : TestWithDatabase
{
    private readonly AdvertisementService _service;

    public AdvertisementServiceTests()
    {
        _service = new AdvertisementService(DbContext);
        
        DbContext.Advertisements.Add(new Advertisement
        {
            UpdatedAt = new DateTime(2022, 01, 01, 0, 0, 1, DateTimeKind.Utc),
            TotalPrice = 500_000,
            SourceId = "12",
            CityId = 1,
            FloorNumber = 1,
            RoomsCount = 2,
            Square = 30,
            TotalFloorsNumber = 5,
            RenovationRating = 5,
            ReadyAt = new DateTime(2022, 01, 01, 0, 0, 1, DateTimeKind.Utc),
        });
        
        DbContext.Advertisements.Add(new Advertisement
        {
            UpdatedAt = new DateTime(2022, 01, 02, 0, 0, 1, DateTimeKind.Utc),
            TotalPrice = 600_000,
            SourceId = "13",
            CityId = 1,
            FloorNumber = 3,
            RoomsCount = 2,
            Square = 35,
            TotalFloorsNumber = 5,
            RenovationRating = 6,
            ReadyAt = new DateTime(2022, 01, 01, 0, 0, 1, DateTimeKind.Utc),
        });

        DbContext.SaveChanges();
    }

    [Fact]
    public async Task Advertisements_ShouldHasCorrectedPredictedPriceAsync()
    {
        var results = await _service.GetAdvertisementsAsync(
            new AdvertisementsRequest
            {
                Filter = new Filter()
                {
                    MaxDate = new DateTime(2022, 01, 02, 0, 0, 0, DateTimeKind.Utc),
                    MinDate = new DateTime(2022, 01, 01, 0, 0, 0, DateTimeKind.Utc),
                    SortOrderBy = SortOrder.Ascending,
                    SortBy = AdvertisementsSort.UpdatedAt,
                },
                Pagination = new PaginationData
                {
                    PerPage = 5,
                }
            });
        
        Assert.Single(results.Data);
    }

    [Theory]
    [InlineData(SortOrder.Ascending, "12,13,14")]
    [InlineData(SortOrder.Descending, "13,12,14")]
    public async Task Advertisements_WithoutGrade_AreListedLastAsync(SortOrder order, string expected)
    {
        DbContext.Advertisements.Add(new Advertisement
        {
            UpdatedAt = new DateTime(2022, 01, 03, 0, 0, 0, DateTimeKind.Utc),
            SourceId = "14",
            CityId = 1,
            Square = 40,
            ReadyAt = new DateTime(2022, 01, 03, 0, 0, 0, DateTimeKind.Utc),
        });
        await DbContext.SaveChangesAsync();

        var results = await _service.GetAdvertisementsAsync(
            new AdvertisementsRequest
            {
                Filter = new Filter { SortBy = AdvertisementsSort.RenovationRating, SortOrderBy = order },
                Pagination = new PaginationData { PerPage = 5 },
            });

        Assert.Equal(expected.Split(','), results.Data.Select(x => x.SourceId));
    }

    [Theory]
    [InlineData(SortOrder.Descending, "15,16,17,13,12")]
    [InlineData(SortOrder.Ascending, "16,15,17,13,12")]
    public async Task Advertisements_WithoutValueScore_AreListedLastInBestValueOrderAsync(SortOrder order, string expected)
    {
        // 15 is the best, 16 the worst; 17, 13 and 12 are not ranked and go last, the freshest update first
        foreach (var (sourceId, score) in new[] { ("15", 0.9m), ("16", 0.2m), ("17", (decimal?)null) })
        {
            var flat = Flat(sourceId, pricePerMeter: 1000, grade: 4);
            flat.ValueScore = score;
            DbContext.Advertisements.Add(flat);
        }

        await DbContext.SaveChangesAsync();

        var results = await _service.GetAdvertisementsAsync(
            new AdvertisementsRequest
            {
                Filter = new Filter { SortBy = AdvertisementsSort.BestValue, SortOrderBy = order },
                Pagination = new PaginationData { PerPage = 10 },
            });

        Assert.Equal(expected.Split(','), results.Data.Select(x => x.SourceId));
    }

    [Fact]
    public async Task Advertisements_ShowTheValuePositionAsync()
    {
        var flat = Flat("18", pricePerMeter: 1000, grade: 4);
        flat.ValueScore = 0.7m;
        flat.ValuePercentile = 0.9m;
        flat.ValuePoolSize = 25;
        flat.ValueArea = "Saburtalo";
        DbContext.Advertisements.Add(flat);
        await DbContext.SaveChangesAsync();

        var results = await _service.GetAdvertisementsAsync(
            new AdvertisementsRequest
            {
                Filter = new Filter { SearchString = null, SortBy = AdvertisementsSort.BestValue, SortOrderBy = SortOrder.Descending },
                Pagination = new PaginationData { PerPage = 10 },
            });

        var ranked = Assert.Single(results.Data, x => x.SourceId == "18");
        Assert.Equal(0.9m, ranked.ValuePercentile);
        Assert.Equal(25, ranked.ValuePoolSize);
        Assert.Equal("Saburtalo", ranked.ValueArea);
        Assert.All(results.Data.Where(x => x.SourceId != "18"), x => Assert.Null(x.ValuePercentile));
    }

    [Theory]
    [InlineData("saburt", null, "20")]
    [InlineData("chavchavadze quiet", null, "20")]
    [InlineData("100%", null, "")]
    [InlineData(null, "Saburtalo", "20")]
    [InlineData(null, "Vake-Saburtalo", "20")]
    public async Task Advertisements_AreFoundByPlaceAsync(string? search, string? area, string expected)
    {
        var flat = Flat("20", pricePerMeter: 1000, grade: 4);
        flat.Street = "Chavchavadze Ave.";
        flat.ShortDescription = "A quiet flat";
        DbContext.Advertisements.Add(flat);
        await DbContext.SaveChangesAsync();

        var results = await _service.GetAdvertisementsAsync(
            new AdvertisementsRequest
            {
                Filter = new Filter { SearchString = search, Areas = area is null ? null : [area] },
                Pagination = new PaginationData { PerPage = 10 },
            });

        Assert.Equal(
            expected.Split(',', StringSplitOptions.RemoveEmptyEntries),
            results.Data.Select(x => x.SourceId));
    }

    [Fact]
    public async Task Advertisements_AreComparedWithFlatsOfSamePlaceAndFinishAsync()
    {
        for (var i = 0; i < 6; i++)
        {
            DbContext.Advertisements.Add(Flat($"3{i}", pricePerMeter: 1000 + i * 100, grade: 4));
        }

        // a finish too far to be compared
        DbContext.Advertisements.Add(Flat("40", pricePerMeter: 9000, grade: 1));
        await DbContext.SaveChangesAsync();

        var results = await _service.GetAdvertisementsAsync(
            new AdvertisementsRequest
            {
                Filter = new Filter { Areas = ["Saburtalo"] },
                Pagination = new PaginationData { PerPage = 10 },
            });

        var cheapest = results.Data.Single(x => x.SourceId == "30");
        Assert.Equal(5, cheapest.ComparedFlatsCount);
        Assert.Equal("Saburtalo", cheapest.ComparedArea);
        Assert.Equal(1300 * 50, cheapest.PredictedMarketPrice);
        Assert.Null(results.Data.Single(x => x.SourceId == "40").PredictedMarketPrice);
    }

    [Theory]
    [InlineData(DescriptionTags.RentedOut)]
    [InlineData(DescriptionTags.NotAFlat)]
    [InlineData(DescriptionTags.AreaNotAllLiving)]
    [InlineData(DescriptionTags.DeveloperListing)]
    public async Task Advertisements_WhenPriceOfAFlatIsNotComparable_AreNotComparedWithItAsync(DescriptionTags tag)
    {
        for (var i = 0; i < 6; i++)
        {
            DbContext.Advertisements.Add(Flat($"3{i}", pricePerMeter: 1000, grade: 4));
        }

        DbContext.Advertisements.Add(Flat("39", pricePerMeter: 5000, grade: 4, tag));
        await DbContext.SaveChangesAsync();

        var results = await _service.GetAdvertisementsAsync(Everything());

        var flat = results.Data.Single(x => x.SourceId == "30");
        Assert.Equal(1000 * 50, flat.PredictedMarketPrice);
        Assert.Equal(5, flat.ComparedFlatsCount);
    }

    [Fact]
    public async Task Advertisements_OfOneFlat_AreComparedWithAsOneFlatAsync()
    {
        for (var i = 0; i < 7; i++)
        {
            DbContext.Advertisements.Add(Flat($"3{i}", pricePerMeter: 1000, grade: 4));
        }

        await DbContext.SaveChangesAsync();
        var main = DbContext.Advertisements.Single(x => x.SourceId == "30");
        var duplicate = Flat("38", pricePerMeter: 5000, grade: 4);
        duplicate.DuplicateOfId = main.Id;
        // the risky tag comes from another advertisement of this flat
        var rented = Flat("39", pricePerMeter: 5000, grade: 4);
        rented.FlatRiskTags = DescriptionTags.RentedOut;
        DbContext.Advertisements.AddRange(duplicate, rented);
        await DbContext.SaveChangesAsync();

        var results = await _service.GetAdvertisementsAsync(Everything());

        Assert.Equal(6, results.Data.Single(x => x.SourceId == "30").ComparedFlatsCount);
        Assert.Equal(6, results.Data.Single(x => x.SourceId == "31").ComparedFlatsCount);

        // the page of a flat says the same as the list, the page of its other advertisement leaves the main one out
        var ofMain = (await _service.FindAdvertisementAsync(main.Id)).Advertisement!;
        Assert.Equal(6, ofMain.ComparedFlatsCount);
        Assert.Equal("Saburtalo", ofMain.ComparedArea);
        Assert.Equal(1000 * 50, ofMain.PredictedMarketPrice);
        var ofDuplicate = (await _service.FindAdvertisementAsync(duplicate.Id)).Advertisement!;
        Assert.Equal(6, ofDuplicate.ComparedFlatsCount);
        Assert.Equal(1000 * 50, ofDuplicate.PredictedMarketPrice);
    }

    /// <summary>
    /// One flat with three shown advertisements and an archived one: "30" is the main, "31" says it is rented out.
    /// </summary>
    private async Task<Advertisement> AddFlatWithSeveralAdvertisementsAsync()
    {
        var main = Flat("30", 1000, 4, DescriptionTags.FurnitureIncluded);
        DbContext.Advertisements.Add(main);
        await DbContext.SaveChangesAsync();

        var rented = Flat("31", 1200, 4, DescriptionTags.RentedOut);
        var cheaper = Flat("32", 1100, 4, DescriptionTags.None);
        var archived = Flat("33", 900, 4, DescriptionTags.None);
        archived.DeletedAt = archived.UpdatedAt;
        foreach (var duplicate in new[] { rented, cheaper, archived })
        {
            duplicate.DuplicateOfId = main.Id;
            DbContext.Advertisements.Add(duplicate);
        }

        main.FlatRiskTags = rented.FlatRiskTags = cheaper.FlatRiskTags = DescriptionTags.RentedOut;
        await DbContext.SaveChangesAsync();

        return main;
    }

    [Fact]
    public async Task Advertisements_OfOneFlat_AreListedOnceWithTheirNumberAndRiskyTagsAsync()
    {
        await AddFlatWithSeveralAdvertisementsAsync();
        DbContext.Advertisements.Add(Flat("40", 1000, 4));
        await DbContext.SaveChangesAsync();

        var results = await _service.GetAdvertisementsAsync(Everything());

        Assert.Equal(["30", "40"], results.Data.Select(x => x.SourceId).Order());
        var flat = results.Data.Single(x => x.SourceId == "30");
        Assert.Equal(2, flat.OtherAdvertisementsCount);
        Assert.Equal(["rented_out", "furniture_included"], flat.Tags);
        Assert.Null(flat.OtherAdvertisements);
        Assert.Equal(0, results.Data.Single(x => x.SourceId == "40").OtherAdvertisementsCount);
    }

    [Fact]
    public async Task Advertisements_WhenTrusted_LeaveOutAFlatWithARiskyAdvertisementAsync()
    {
        await AddFlatWithSeveralAdvertisementsAsync();

        var trusted = await _service.GetAdvertisementsAsync(
            Everything(new Filter { Trusted = true, Areas = ["Saburtalo"] }));
        var rented = await _service.GetAdvertisementsAsync(
            Everything(new Filter { Tags = DescriptionTags.RentedOut }));

        Assert.Empty(trusted.Data);
        Assert.Equal("30", Assert.Single(rented.Data).SourceId);
    }

    [Fact]
    public async Task FindAdvertisement_OfAFlatWithSeveral_CarriesTheOtherOnesAsync()
    {
        var main = await AddFlatWithSeveralAdvertisementsAsync();
        var rentedId = DbContext.Advertisements.Single(x => x.SourceId == "31").Id;
        var cheaperId = DbContext.Advertisements.Single(x => x.SourceId == "32").Id;

        var ofMain = (await _service.FindAdvertisementAsync(main.Id)).Advertisement!;
        var ofDuplicate = (await _service.FindAdvertisementAsync(cheaperId)).Advertisement!;

        Assert.Equal([cheaperId, rentedId], ofMain.OtherAdvertisements!.Select(x => x.Id));
        Assert.Null(ofMain.DuplicateOfId);
        Assert.Equal([main.Id, rentedId], ofDuplicate.OtherAdvertisements!.Select(x => x.Id));
        Assert.Equal(main.Id, ofDuplicate.DuplicateOfId);
        Assert.Equal(["rented_out"], ofDuplicate.Tags);
    }

    [Fact]
    public async Task SitemapAndAreas_CountAFlatWithSeveralAdvertisementsOnceAsync()
    {
        var main = await AddFlatWithSeveralAdvertisementsAsync();

        var sitemap = await _service.GetSitemapAsync();
        var area = Assert.Single(await _service.GetAreasAsync());

        Assert.Equal(3, sitemap.Count);
        Assert.Contains(sitemap, x => x.Id == main.Id);
        Assert.Equal(1, area.Count);
    }

    [Fact]
    public async Task Advertisements_AreShownWithTheTagsOfTheirDescriptionAsync()
    {
        DbContext.Advertisements.Add(Flat("30", 1000, 4, DescriptionTags.UrgentSale | DescriptionTags.RentedOut));
        DbContext.Advertisements.Add(Flat("31", 1000, 4, analyzed: false));
        await DbContext.SaveChangesAsync();

        var results = await _service.GetAdvertisementsAsync(Everything());

        var tagged = results.Data.Single(x => x.SourceId == "30");
        Assert.Equal(["urgent_sale", "rented_out"], tagged.Tags.Order().Reverse());
        Assert.True(tagged.IsTextAnalyzed);
        Assert.False(results.Data.Single(x => x.SourceId == "31").IsTextAnalyzed);
    }

    [Fact]
    public async Task Advertisements_WhenTrusted_LeaveOutRiskyAndUnanalyzedFlatsAsync()
    {
        DbContext.Advertisements.AddRange(
            Flat("30", 1000, 4, DescriptionTags.None),
            Flat("31", 1000, 4, DescriptionTags.UrgentSale | DescriptionTags.OwnerDirect),
            Flat("32", 1000, 4, DescriptionTags.RentedOut),
            Flat("33", 1000, 4, DescriptionTags.FurnitureIncluded | DescriptionTags.NotBuiltYet),
            Flat("34", 1000, 4, DescriptionTags.InstallmentPlan),
            Flat("35", 1000, 4, DescriptionTags.ExtrasPricedSeparately),
            Flat("36", 1000, 4, analyzed: false),
            Flat("37", 1000, 4, DescriptionTags.NotAFlat),
            Flat("38", 1000, 4, DescriptionTags.AreaNotAllLiving),
            Flat("39", 1000, 4, DescriptionTags.NoFlatInfo),
            Flat("40", 1000, 4, DescriptionTags.NoFlatInfo | DescriptionTags.DeveloperListing));
        await DbContext.SaveChangesAsync();

        var results = await _service.GetAdvertisementsAsync(Everything(new Filter { Trusted = true, Areas = ["Saburtalo"] }));

        Assert.Equal(["30", "31", "39"], results.Data.Select(x => x.SourceId).Order());
    }

    [Fact]
    public async Task Advertisements_WhenTagsAreAsked_HaveAllOfThemAsync()
    {
        DbContext.Advertisements.AddRange(
            Flat("30", 1000, 4, DescriptionTags.OwnerDirect),
            Flat("31", 1000, 4, DescriptionTags.OwnerDirect | DescriptionTags.FurnitureIncluded),
            Flat("32", 1000, 4, DescriptionTags.FurnitureIncluded));
        await DbContext.SaveChangesAsync();

        var results = await _service.GetAdvertisementsAsync(Everything(new Filter
        {
            Areas = ["Saburtalo"],
            Tags = DescriptionTags.OwnerDirect | DescriptionTags.FurnitureIncluded,
        }));

        Assert.Equal("31", Assert.Single(results.Data).SourceId);
    }

    private static AdvertisementsRequest Everything(Filter? filter = null)
    {
        return new AdvertisementsRequest
        {
            Filter = filter ?? new Filter { Areas = ["Saburtalo"] },
            Pagination = new PaginationData { PerPage = 20 },
        };
    }

    private static Advertisement Flat(
        string sourceId,
        decimal pricePerMeter,
        decimal grade,
        DescriptionTags tags = DescriptionTags.None,
        bool analyzed = true)
    {
        var flat = Flat(sourceId, pricePerMeter, grade);
        flat.TextTags = tags;
        flat.TextAnalyzedAt = analyzed ? flat.UpdatedAt : null;

        return flat;
    }

    private static Advertisement Flat(string sourceId, decimal pricePerMeter, decimal grade)
    {
        var date = new DateTime(2022, 01, 05, 0, 0, 0, DateTimeKind.Utc);

        return new Advertisement
        {
            SourceId = sourceId,
            CityId = 1,
            District = "Vake-Saburtalo",
            Subdistrict = "Saburtalo",
            Square = 50,
            TotalPrice = pricePerMeter * 50,
            RenovationRating = grade,
            UpdatedAt = date,
            ReadyAt = date,
        };
    }

    [Fact]
    public async Task FindAdvertisement_ShownFlat_IsFoundAsync()
    {
        var id = await AddAsync("20", readyAt: Ready, deletedAt: null);

        var result = await _service.FindAdvertisementAsync(id);

        Assert.Equal(AdvertisementLookupStatus.Found, result.Status);
        Assert.Equal(id, result.Advertisement?.Id);
    }

    [Fact]
    public async Task FindAdvertisement_RemovedFlat_IsGoneAsync()
    {
        var id = await AddAsync("21", readyAt: Ready, deletedAt: Ready.AddDays(1));

        var result = await _service.FindAdvertisementAsync(id);

        Assert.Equal(AdvertisementLookupStatus.Gone, result.Status);
        Assert.Null(result.Advertisement);
    }

    [Fact]
    public async Task FindAdvertisement_FlatNotGradedYet_IsNotFoundAsync()
    {
        var id = await AddAsync("22", readyAt: null, deletedAt: null);

        var result = await _service.FindAdvertisementAsync(id);

        Assert.Equal(AdvertisementLookupStatus.NotFound, result.Status);
    }

    [Fact]
    public async Task FindAdvertisement_UnknownId_IsNotFoundAsync()
    {
        var result = await _service.FindAdvertisementAsync(long.MaxValue);

        Assert.Equal(AdvertisementLookupStatus.NotFound, result.Status);
        Assert.Null(result.Advertisement);
    }

    [Fact]
    public async Task FindAdvertisement_ShownFlat_CarriesWhatTheModelSawOnEachPhotoAsync()
    {
        var id = await AddWithPhotosAsync(
            "23",
            (PhotoType.Kitchen, 5),
            (PhotoType.FloorPlan, null),
            (null, null));

        var result = await _service.FindAdvertisementAsync(id);

        var photos = result.Advertisement!.Images.ToArray();
        Assert.Equal(
            [(PhotoType.Kitchen, 5), (PhotoType.FloorPlan, null), (null, null)],
            photos.Select(x => (x.Type, x.Grade)).ToArray());
        Assert.Equal(
            ["https://photos/23/0", "https://photos/23/1", "https://photos/23/2"],
            photos.Select(x => x.Url).ToArray());
    }

    [Fact]
    public async Task GetAdvertisements_PhotosDoNotCarryWhatTheModelSawAsync()
    {
        await AddWithPhotosAsync("24", (PhotoType.Kitchen, 5), (PhotoType.Bathroom, 4));

        var result = await _service.GetAdvertisementsAsync(
            Everything(new Filter { Areas = ["Vake"] }));

        var photos = result.Data.Single().Images.ToArray();
        Assert.Equal(2, photos.Length);
        Assert.All(photos, x =>
        {
            Assert.Null(x.Type);
            Assert.Null(x.Grade);
        });
    }

    [Fact]
    public async Task Sitemap_ListsShownFlatsOnly_InIdOrderAsync()
    {
        var removed = await AddAsync("30", readyAt: Ready, deletedAt: Ready.AddDays(1));
        var notReady = await AddAsync("31", readyAt: null, deletedAt: null);
        var shown = await AddAsync("32", readyAt: Ready, deletedAt: null, district: "Vake", square: 64.46m);

        var result = await _service.GetSitemapAsync();

        Assert.DoesNotContain(result, x => x.Id == removed || x.Id == notReady);
        Assert.Equal(result.Select(x => x.Id).Order().ToArray(), result.Select(x => x.Id).ToArray());
        var item = Assert.Single(result, x => x.Id == shown);
        Assert.Equal("Vake", item.District);
        Assert.Equal(64.5m, item.Square);
        Assert.Equal(3, result.Count);
    }

    private static readonly DateTime Ready = new(2022, 01, 05, 0, 0, 0, DateTimeKind.Utc);

    private async Task<long> AddWithPhotosAsync(
        string sourceId,
        params (PhotoType? Type, int? Grade)[] photos)
    {
        var advertisement = new Advertisement
        {
            UpdatedAt = Ready,
            SourceId = sourceId,
            CityId = 1,
            Square = 40,
            District = "Vake",
            ReadyAt = Ready,
            LinkedImages = photos
                .Select((x, index) => new AdvertisementImage
                {
                    Image = new Image
                    {
                        Url = $"https://photos/{sourceId}/{index}",
                        PhotoType = x.Type,
                        Grade = x.Grade,
                    },
                })
                .ToList(),
        };
        DbContext.Advertisements.Add(advertisement);
        await DbContext.SaveChangesAsync();
        DbContext.ChangeTracker.Clear();

        return advertisement.Id;
    }

    private async Task<long> AddAsync(
        string sourceId,
        DateTime? readyAt,
        DateTime? deletedAt,
        string? district = null,
        decimal square = 40)
    {
        var advertisement = new Advertisement
        {
            UpdatedAt = Ready,
            SourceId = sourceId,
            CityId = 1,
            Square = square,
            District = district,
            ReadyAt = readyAt,
            DeletedAt = deletedAt,
        };
        DbContext.Advertisements.Add(advertisement);
        await DbContext.SaveChangesAsync();

        return advertisement.Id;
    }
}
