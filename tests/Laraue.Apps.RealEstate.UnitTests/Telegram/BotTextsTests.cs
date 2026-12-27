using System.Text.RegularExpressions;
using Laraue.Apps.RealEstate.Telegram.AppServices;
using Laraue.Apps.RealEstate.Telegram.AppServices.BotProfile;
using Xunit;

namespace Laraue.Apps.RealEstate.UnitTests.Telegram;

public class BotTextsTests
{
    [Theory]
    [InlineData("en", BotLanguage.English)]
    [InlineData("ru", BotLanguage.Russian)]
    [InlineData("ru-RU", BotLanguage.Russian)]
    [InlineData("ka", BotLanguage.Georgian)]
    [InlineData("de", BotLanguage.English)]
    [InlineData(null, BotLanguage.English)]
    public void ToBotLanguage_ShouldFallBackToEnglish_WhenLanguageIsNotSpoken(string? code, BotLanguage expected)
    {
        Assert.Equal(expected, code.ToBotLanguage());
    }

    [Theory]
    [InlineData(BotLanguage.Russian)]
    [InlineData(BotLanguage.Georgian)]
    public void For_ShouldHaveTheSamePlaceholdersAsEnglish_WhenTextIsTranslated(BotLanguage language)
    {
        foreach (var property in typeof(BotTexts).GetProperties().Where(x => x.PropertyType == typeof(string)))
        {
            var english = (string)property.GetValue(BotTexts.For(BotLanguage.English))!;
            var translated = (string)property.GetValue(BotTexts.For(language))!;

            Assert.False(string.IsNullOrWhiteSpace(translated), property.Name);
            Assert.True(GetPlaceholders(english).SequenceEqual(GetPlaceholders(translated)), property.Name);
        }
    }

    [Fact]
    public void Profile_ShouldFitTheLimitsOfTelegram_WhenTextsAreChanged()
    {
        Assert.Equal(["", "ka", "ru"], BotProfileTexts.All.Select(x => x.LanguageCode).Order());
        Assert.All(BotProfileTexts.All, x =>
        {
            Assert.InRange(x.Name.Length, 1, 64);
            Assert.InRange(x.ShortDescription.Length, 1, 120);
            Assert.InRange(x.Description.Length, 1, 512);
        });
    }

    [Fact]
    public void Profile_ShouldHaveTheSiteAsTheOnlyLink_WhenTelegramLooksForDomains()
    {
        Assert.All(BotProfileTexts.All, x =>
        {
            foreach (var text in new[] { x.ShortDescription, x.Description })
            {
                var domain = Assert.Single(Regex.Matches(text, @"[a-z][a-z.-]*\.[a-z]{2,}"));
                Assert.Equal("apartments.laraue.com", domain.Value);
            }
        });
    }

    private static IEnumerable<string> GetPlaceholders(string text)
    {
        return Regex.Matches(text, @"\{\d\}").Select(x => x.Value).Order();
    }
}
