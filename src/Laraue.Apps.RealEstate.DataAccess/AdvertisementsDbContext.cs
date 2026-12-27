using Laraue.Apps.RealEstate.DataAccess.Models;
using Laraue.Core.Extensions.Hosting.EfCore;
using Laraue.Telegram.NET.Interceptors.EFCore;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using Advertisement = Laraue.Apps.RealEstate.DataAccess.Models.Advertisement;
using TransportStop = Laraue.Apps.RealEstate.DataAccess.Models.TransportStop;

namespace Laraue.Apps.RealEstate.DataAccess;

public sealed class AdvertisementsDbContext : DbContext, IJobsDbContext, IInterceptorsDbContext<Guid>
{
    public AdvertisementsDbContext(DbContextOptions options)
        : base(options)
    {
    }

    public DbSet<Advertisement> Advertisements { get; init; }
    
    public DbSet<AdvertisementTransportStop> AdvertisementTransportStops { get; init; }
    
    public DbSet<Image> Images { get; init; }
    public DbSet<AdvertisementImage> AdvertisementImages { get; init; }
    
    public DbSet<TransportStop> TransportStops { get; init; }
    
    public DbSet<JobStateEntity> JobStates { get; set; }
    
    public DbSet<City> Cities { get; set; }
    public DbSet<Street> Streets { get; set; }
    public DbSet<House> Houses { get; set; }
    public DbSet<CrawlingSession> CrawlingSessions { get; init; }
    
    public DbSet<CrawlingSessionAdvertisement> CrawlingSessionAdvertisements { get; init; }
    public DbSet<User> Users { get; init; }
    public DbSet<FlatSearch> FlatSearches { get; init; }
    public DbSet<SentFlat> SentFlats { get; init; }

    public DbSet<BotProfileState> BotProfileStates { get; set; }
    public DbSet<InterceptorStateModel<Guid>> InterceptorState { get; set; }
    
    protected override void ConfigureConventions(
        ModelConfigurationBuilder configurationBuilder)
    {
        configurationBuilder.Properties<decimal>()
            .HavePrecision(18, 4);
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasPostgresExtension("pg_trgm");
        
        modelBuilder.Entity<Image>(entity =>
        {
            entity.HasIndex(x => x.Url).IsUnique();
            entity.HasIndex(x => x.LastAvailableAt);
        });
        
        modelBuilder.Entity<AdvertisementImage>()
            .HasKey(x => new { x.AdvertisementId, x.ImageId });

        modelBuilder.Entity<AdvertisementTransportStop>()
            .HasIndex(x => new { x.TransportStopId, x.AdvertisementId })
            .IsUnique();
        
        modelBuilder.Entity<JobStateEntity>()
            .HasKey(x => x.JobName);

        modelBuilder.Entity<Advertisement>(entity =>
        {
            entity.HasIndex(x => new { x.SourceType, x.SourceId }).IsUnique();
            entity.HasIndex(x => x.CityId);
            entity.HasIndex(x => x.UpdatedAt);
            entity.HasIndex(x => x.Square);
            entity.HasIndex(x => x.RoomsCount);
            entity.HasIndex(x => x.FloorNumber);
            entity.HasIndex(x => x.PredictedAt);
            entity.HasIndex(x => x.ReadyAt);
            entity.HasIndex(x => x.TextAnalyzedAt);
            entity.HasIndex(x => x.SquareMeterPrice);
            entity.HasIndex(x => x.TotalPrice);
            entity.HasIndex(x => x.RenovationRating);
            entity.HasOne<Advertisement>()
                .WithMany()
                .HasForeignKey(x => x.DuplicateOfId)
                .OnDelete(DeleteBehavior.SetNull);
            // The score has no index on purpose: the order puts the flats without a score last, which no plain index
            // can serve, and an index on a column the worker rewrites every few minutes stops the cheap in-page
            // updates and rewrites the row in every other index, the trigram one included.

            entity
                .HasIndex(x => x.ShortDescription)
                .HasMethod("gin")
                .HasOperators("gin_trgm_ops");
        });
        
        modelBuilder.Entity<CrawlingSessionAdvertisement>()
            .HasKey(x => new { x.AdvertisementId, x.CrawlingSessionId });

        // two quick taps of a new user must not create two users
        modelBuilder.Entity<User>()
            .HasIndex(x => x.TelegramId)
            .IsUnique();

        modelBuilder.Entity<FlatSearch>(entity =>
        {
            entity.HasKey(x => x.UserId);
            entity.HasOne(x => x.User)
                .WithOne()
                .HasForeignKey<FlatSearch>(x => x.UserId);
            entity.HasIndex(x => x.NotifiedAt)
                .HasFilter("notifications_since is not null");
        });

        modelBuilder.Entity<SentFlat>()
            .HasKey(x => new { x.UserId, x.AdvertisementId });

        modelBuilder.Entity<BotProfileState>(entity =>
        {
            entity.HasKey(x => x.LanguageCode);
            entity.Property(x => x.LanguageCode).HasMaxLength(8);
            entity.Property(x => x.Name).HasMaxLength(64);
            entity.Property(x => x.ShortDescription).HasMaxLength(120);
            entity.Property(x => x.Description).HasMaxLength(512);
        });

        modelBuilder.Entity<TransportStop>()
            .HasIndex(x => new { x.CityId, x.Name })
            .IsUnique();

        modelBuilder.Entity<City>().HasData(new City { Id = 1, Name = "Tbilisi" });
        
        modelBuilder.Entity<Street>(builder =>
        {
            builder.HasIndex(x => new { x.CityId, x.Name }).IsUnique();
        });
        
        modelBuilder.Entity<House>(builder =>
        {
            builder.HasIndex(x => new { x.StreetId, x.Number }).IsUnique();
        });
    }
}

public class AdvertisementsDbContextFactory : IDesignTimeDbContextFactory<AdvertisementsDbContext>
{
    public AdvertisementsDbContext CreateDbContext(string[] args)
    {
        return new AdvertisementsDbContext(new DbContextOptionsBuilder()
            .UseNpgsql("User ID=postgres;Password=postgres;Host=localhost;Port=5432;Database=real_estate;Command Timeout=0")
            .UseSnakeCaseNamingConvention()
            .Options);
    }
}