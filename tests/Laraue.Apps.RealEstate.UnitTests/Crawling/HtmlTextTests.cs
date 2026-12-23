using Laraue.Apps.RealEstate.Crawling.AppServices;
using Xunit;

namespace Laraue.Apps.RealEstate.UnitTests.Crawling;

public class HtmlTextTests
{
    [Theory]
    [InlineData("Two  rooms,\n\n price < 100 & > 50 &amp;")]
    [InlineData("")]
    [InlineData(null)]
    public void ToPlain_ShouldKeepTheText_WhenItHasNoTags(string? text)
    {
        Assert.Equal(text, HtmlText.ToPlain(text));
    }

    [Theory]
    [InlineData("<p>One</p><p>Two</p>", "One\nTwo")]
    [InlineData("<div>One<br>Two<BR/>Three</div>", "One\nTwo\nThree")]
    [InlineData("<p>One\r\nline</p>\r\n\r\n<p>Two</p>", "One line\nTwo")]
    [InlineData("Rooms:<ul><li>one</li><li><p>two</p></li></ul>", "Rooms:\n- one\n- two")]
    [InlineData("<p><span style=\"font-family: &quot;Arial&quot;;\">Big</span> flat</p>", "Big flat")]
    [InlineData("<p>70&nbsp;m&sup2; &amp; a balcony</p>", "70 m² & a balcony")]
    [InlineData("<p><!--[if !supportLists]-->1.<o:p></o:p><!--[endif]--> Lift</p>", "1. Lift")]
    [InlineData("One\nTwo <b>bold</b>", "One\nTwo bold")]
    public void ToPlain_ShouldLeaveOnlyTheText_WhenItIsHtml(string html, string expected)
    {
        Assert.Equal(expected, HtmlText.ToPlain(html));
    }

    [Theory]
    [InlineData("<br>")]
    [InlineData("<p class=\"MsoNormal\"><br></p>")]
    [InlineData("<p>&nbsp;<o:p></o:p></p>")]
    public void ToPlain_ShouldBeNull_WhenHtmlHasNoText(string html)
    {
        Assert.Null(HtmlText.ToPlain(html));
    }
}
