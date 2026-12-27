namespace Laraue.Apps.RealEstate.DataAccess.Models;

/// <summary>
/// A flat the Telegram bot has already shown to a user, so a notification does not repeat it.
/// </summary>
public sealed class SentFlat
{
    public Guid UserId { get; set; }

    public User? User { get; set; }

    /// <summary>
    /// The advertisement that was shown. It was the main one of its flat then, another one can be the main one later.
    /// </summary>
    public long AdvertisementId { get; set; }

    public Advertisement? Advertisement { get; set; }

    public DateTime SentAt { get; set; }
}
