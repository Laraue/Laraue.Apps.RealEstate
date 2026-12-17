namespace Laraue.Apps.RealEstate.Contracts.Extensions;

public static class AdvertisementSourceExtensions
{
    public static string GetAbsoluteUrl(this AdvertisementSource source)
    {
        return source switch
        {
            AdvertisementSource.SsGe => "https://home.ss.ge",
            _ => throw new InvalidOperationException(),
        };
    }
    
    public static string GetAdvertisementUrl(this AdvertisementSource source, string relativeUrl)
    {
        return $"{source.GetAbsoluteUrl()}{relativeUrl}";
    }
}