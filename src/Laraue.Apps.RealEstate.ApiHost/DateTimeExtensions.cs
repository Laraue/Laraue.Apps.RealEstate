namespace Laraue.Apps.RealEstate.ApiHost;

public static class DateTimeExtensions
{
    /// <summary>
    /// The date of a request in UTC: PostgreSQL's <c>timestamp with time zone</c> accepts no other kind, the query
    /// throws. A date sent without a time zone is taken as UTC, one with an offset is converted.
    /// </summary>
    public static DateTime? ToUtc(this DateTime? date)
    {
        return date switch
        {
            null => null,
            { Kind: DateTimeKind.Unspecified } value => DateTime.SpecifyKind(value, DateTimeKind.Utc),
            { } value => value.ToUniversalTime(),
        };
    }
}
