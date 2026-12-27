using System.Diagnostics.Metrics;
using Laraue.Apps.RealEstate.DataAccess;
using Laraue.Core.DateTime.Services.Abstractions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Laraue.Apps.RealEstate.Telegram.AppServices;

public enum NotificationResult
{
    Sent,

    /// <summary>There were no new flats for the search.</summary>
    NothingNew,

    /// <summary>The user blocked the bot, the notifications are turned off.</summary>
    Blocked,

    /// <summary>Telegram did not take the message.</summary>
    Failed,
}

/// <summary>
/// Metrics of the bot: how many people use it and how the notifications go. Register as a singleton.
/// </summary>
public sealed class BotMetrics : IDisposable
{
    public const string MeterName = "Laraue.Apps.RealEstate.Bot";

    private static readonly TimeSpan DatabaseReadInterval = TimeSpan.FromMinutes(1);

    private readonly Meter _meter;
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly IDateTimeProvider _dateTimeProvider;
    private readonly Counter<long> _notifications;

    private readonly Lock _lock = new();
    private UserCounts _users = new(All: 0, WithSearch: 0, WithNotifications: 0);
    private DateTime _usersReadAt = DateTime.MinValue;

    public BotMetrics(
        IMeterFactory meterFactory,
        IServiceScopeFactory scopeFactory,
        IDateTimeProvider dateTimeProvider)
    {
        _scopeFactory = scopeFactory;
        _dateTimeProvider = dateTimeProvider;
        _meter = meterFactory.Create(MeterName);

        _notifications = _meter.CreateCounter<long>(
            "realestate_bot.notifications", description: "Users checked for new flats, by result");
        _meter.CreateObservableGauge("realestate_bot.users", () =>
        {
            var users = ReadUsers();

            return new[]
            {
                Users("all", users.All),
                Users("with_search", users.WithSearch),
                Users("with_notifications", users.WithNotifications),
            };
        }, description: "Users of the bot by state");
    }

    public void UserChecked(NotificationResult result)
    {
        _notifications.Add(1, new KeyValuePair<string, object?>("result", result switch
        {
            NotificationResult.Sent => "sent",
            NotificationResult.NothingNew => "nothing_new",
            NotificationResult.Blocked => "blocked",
            NotificationResult.Failed => "failed",
            _ => throw new ArgumentOutOfRangeException(nameof(result), result, null),
        }));
    }

    public void Dispose() => _meter.Dispose();

    private static Measurement<long> Users(string state, long count)
    {
        return new Measurement<long>(count, new KeyValuePair<string, object?>("state", state));
    }

    private UserCounts ReadUsers()
    {
        lock (_lock)
        {
            if (_dateTimeProvider.UtcNow - _usersReadAt < DatabaseReadInterval)
            {
                return _users;
            }

            _usersReadAt = _dateTimeProvider.UtcNow;
        }

        try
        {
            using var scope = _scopeFactory.CreateScope();
            var dbContext = scope.ServiceProvider.GetRequiredService<AdvertisementsDbContext>();

            var users = new UserCounts(
                dbContext.Users.LongCount(),
                dbContext.FlatSearches.LongCount(),
                dbContext.FlatSearches.LongCount(x => x.NotificationsSince != null));

            lock (_lock)
            {
                _users = users;
            }
        }
        catch (Exception e) when (e is InvalidOperationException or Npgsql.NpgsqlException)
        {
            // the metrics keep the last known values, a scrape must not fail
        }

        lock (_lock)
        {
            return _users;
        }
    }

    private sealed record UserCounts(long All, long WithSearch, long WithNotifications);
}
