using Laraue.Apps.RealEstate.AppServices.TransportStops;
using Laraue.Apps.RealEstate.DataAccess;
using Laraue.Core.DataAccess.Linq2DB.Extensions;
using LinqToDB;
using LinqToDB.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Laraue.Apps.RealEstate.IntegrationTests;

[Collection("Database Tests")]
public abstract class TestWithDatabase : IDisposable
{
    protected static readonly string ConnectionString = Environment.GetEnvironmentVariable("REAL_ESTATE_TEST_DB")
        ?? "User ID=postgres;Password=postgres;Host=localhost;Port=5432;Database=test_real_estate;Command Timeout=0";

    protected readonly AdvertisementsDbContext DbContext;
    
    protected TestWithDatabase()
    {
        DbContext = new AdvertisementsDbContext(new DbContextOptionsBuilder()
            .UseNpgsql(ConnectionString,
                // as in the hosts
                npgsql => npgsql.UseQuerySplittingBehavior(QuerySplittingBehavior.SplitQuery))
            .UseSnakeCaseNamingConvention()
            .Options);
        
        LinqToDBForEFTools.Initialize();
        DbContext.Database.Migrate();
        ClearDb();
        SeedDb();
    }

    /// <summary>
    /// Closes the connection of the test, otherwise a run of all tests takes every connection the server allows.
    /// </summary>
    public virtual void Dispose() => DbContext.Dispose();

    private void ClearDb()
    {
        DbContext.BotProfileStates.Delete();
        DbContext.Users.Delete();
        DbContext.Advertisements.Delete();
        DbContext.CrawlingSessions.Delete();
        DbContext.Images.Delete();
        DbContext.Houses.Delete();
        DbContext.Streets.Delete();
        DbContext.TransportStops.Delete();
    }
    
    private void SeedDb()
    {
        DbContext.SaveChanges();
    }

    protected IServiceCollection ServiceCollection
    {
        get
        {
            var sc = new ServiceCollection()
                .AddSingleton<AdvertisementsDbContext>(_ => DbContext)
                .AddSingleton<IMetroStationsStorage, MetroStationsStorage>()
                .AddLinq2Db();

            return sc;
        }
    }
}