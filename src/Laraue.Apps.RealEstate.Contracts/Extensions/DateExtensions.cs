namespace Laraue.Apps.RealEstate.Contracts.Extensions;

public static class DateExtensions
{
    public static string ToHumanReadableString(this DateTime value)
    {
        return value.ToString(Constants.RusDateTimeDateFormat);
    }
    
    public static DateTime ToTbilisiDateTime(this DateTime value)
    {
        return value.AddHours(4);
    }
}