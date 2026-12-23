using System.Net;
using System.Text.RegularExpressions;

namespace Laraue.Apps.RealEstate.Crawling.AppServices;

/// <summary>
/// Turns a description pasted as HTML into plain text. A site shows such a text with its formatting, here it would be
/// shown as code and read by the text model as words.
/// </summary>
public static partial class HtmlText
{
    /// <summary>
    /// The text without tags: paragraphs, line breaks and list items start a new line. A text without tags is returned as
    /// it is. Null when nothing is left, as in an empty paragraph.
    /// </summary>
    public static string? ToPlain(string? text)
    {
        if (text is null || !Markup().IsMatch(text))
        {
            return text;
        }

        text = Comment().Replace(text, "");
        // in HTML a line break of the source is a space, but a text that has only inline tags keeps its own lines
        if (Block().IsMatch(text))
        {
            text = Whitespace().Replace(text, " ");
        }

        text = LineBreak().Replace(text, "\n");
        text = ListItem().Replace(text, "\n- ");
        text = Block().Replace(text, "\n");
        text = Tag().Replace(text, "");
        text = WebUtility.HtmlDecode(text);
        text = Spaces().Replace(text, " ");
        text = LineEnds().Replace(text, "\n");
        // the text of an item may lie in a paragraph of its own
        text = EmptyItem().Replace(text, "$1- ").Trim();

        return text.Length == 0 ? null : text;
    }

    [GeneratedRegex("</?[a-zA-Z][^>]*>|<!--")]
    private static partial Regex Markup();

    [GeneratedRegex("<!--.*?-->", RegexOptions.Singleline)]
    private static partial Regex Comment();

    [GeneratedRegex(@"\s+")]
    private static partial Regex Whitespace();

    [GeneratedRegex(@"<br\b[^>]*>", RegexOptions.IgnoreCase)]
    private static partial Regex LineBreak();

    [GeneratedRegex(@"<li\b[^>]*>", RegexOptions.IgnoreCase)]
    private static partial Regex ListItem();

    [GeneratedRegex(@"</?(?:p|div|ul|ol|li|h[1-6]|table|tr)\b[^>]*>", RegexOptions.IgnoreCase)]
    private static partial Regex Block();

    [GeneratedRegex("</?[a-zA-Z][^>]*>")]
    private static partial Regex Tag();

    // the decoded &nbsp; is one of them
    [GeneratedRegex(@"[ \t\u00a0]+")]
    private static partial Regex Spaces();

    [GeneratedRegex(@" ?(?:\r?\n ?)+")]
    private static partial Regex LineEnds();

    [GeneratedRegex(@"(^|\n)-\s*\n")]
    private static partial Regex EmptyItem();
}
