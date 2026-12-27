namespace Laraue.Apps.RealEstate.Telegram.AppServices;

/// <summary>
/// A price range in USD that the bot offers. A null limit is open.
/// </summary>
/// <param name="Id">Stands for the budget in the data of the buttons: old messages keep it, so do not reuse one.</param>
public sealed record Budget(int Id, decimal? MinPrice, decimal? MaxPrice)
{
    public static readonly Budget Any = new(0, null, null);

    /// <summary>
    /// The budgets in the order of the buttons.
    /// </summary>
    public static readonly IReadOnlyList<Budget> All =
    [
        new(1, null, 50_000),
        new(2, 50_000, 80_000),
        new(3, 80_000, 120_000),
        new(4, 120_000, 200_000),
        new(5, 200_000, null),
        Any,
    ];

    /// <summary>
    /// Null for an id the bot does not offer.
    /// </summary>
    public static Budget? Find(int id) => All.FirstOrDefault(x => x.Id == id);
}
