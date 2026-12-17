using Laraue.Apps.RealEstate.Crawling.AppServices;

namespace Laraue.Apps.RealEstate.UnitTests;

public class AddressNormalizerTests
{
    [Theory]
    [InlineData("3-4А21", "3-4а21")]
    public void NormalizeHouseNumber_Always_Success(string actual, string excepted)
    {
        var normalized = AddressNormalizer.NormalizeHouseNumber(actual);
        
        Assert.Equal(excepted, normalized);
    }
    
    [Theory]
    [InlineData("123-125", "123,125")]
    [InlineData("125бВ", "125")]
    [InlineData("Новая улица", "новая улица")]
    public void SplitHouseNumber_Always_Success(string actual, string excepted)
    {
        var normalized = AddressNormalizer.NormalizeForSearch(actual);
        
        var exceptedArray = excepted.Split(',');
        
        Assert.Equal(exceptedArray, normalized);
    }
}
