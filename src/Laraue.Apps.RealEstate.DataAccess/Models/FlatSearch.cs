namespace Laraue.Apps.RealEstate.DataAccess.Models;

/// <summary>
/// What a user of the Telegram bot looks for. A user has one search, a new one replaces it.
/// </summary>
public sealed class FlatSearch
{
    public Guid UserId { get; set; }

    public User? User { get; set; }

    /// <summary>
    /// The number of rooms, 4 stands for 4 or more. Null for any.
    /// </summary>
    public int? RoomsCount { get; set; }

    /// <summary>
    /// The lowest price in USD, null for no limit.
    /// </summary>
    public decimal? MinPrice { get; set; }

    /// <summary>
    /// The highest price in USD, null for no limit.
    /// </summary>
    public decimal? MaxPrice { get; set; }

    /// <summary>
    /// The user asked to be told about the flats found after this time. Null when notifications are off.
    /// </summary>
    public DateTime? NotificationsSince { get; set; }

    /// <summary>
    /// When new flats were last looked up for the user, also when there was nothing to send. Null until the first time.
    /// </summary>
    public DateTime? NotifiedAt { get; set; }
}
