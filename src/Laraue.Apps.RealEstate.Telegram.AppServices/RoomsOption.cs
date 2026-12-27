namespace Laraue.Apps.RealEstate.Telegram.AppServices;

/// <summary>
/// The numbers of rooms the bot offers, the same as on the site.
/// </summary>
public static class RoomsOption
{
    /// <summary>
    /// Stands for "any" in the data of the buttons.
    /// </summary>
    public const int Any = 0;

    /// <summary>
    /// The last option, it stands for that many rooms or more.
    /// </summary>
    public const int Max = 4;

    private const int MostRooms = 20;

    public static bool IsOffered(int rooms) => rooms is >= Any and <= Max;

    /// <summary>
    /// The numbers of rooms to filter by. Null for any.
    /// </summary>
    public static IList<int>? ToFilter(int? rooms)
    {
        return rooms switch
        {
            null => null,
            Max => Enumerable.Range(Max, MostRooms - Max + 1).ToArray(),
            _ => [rooms.Value],
        };
    }
}
