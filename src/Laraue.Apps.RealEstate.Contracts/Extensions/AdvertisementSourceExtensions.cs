namespace Laraue.Apps.RealEstate.Contracts.Extensions;

public static class AdvertisementSourceExtensions
{
    public static string GetAbsoluteUrl(this AdvertisementSource source)
    {
        return source switch
        {
            AdvertisementSource.SsGe => "https://home.ss.ge",
            AdvertisementSource.TbilisiRent => "https://tbilisi-rent.ge",
            _ => throw new InvalidOperationException(),
        };
    }
    
    /// <summary>
    /// The name of the site, as it is shown to users.
    /// </summary>
    public static string GetDisplayName(this AdvertisementSource source)
    {
        return source switch
        {
            AdvertisementSource.SsGe => "ss.ge",
            AdvertisementSource.TbilisiRent => "tbilisi-rent.ge",
            _ => throw new InvalidOperationException(),
        };
    }

    public static string GetAdvertisementUrl(this AdvertisementSource source, string relativeUrl)
    {
        return $"{source.GetAbsoluteUrl()}{relativeUrl}";
    }
}