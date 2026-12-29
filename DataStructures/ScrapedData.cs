using System.Text;
using System.Web;
using TelegramMediaGrabberBot.DataStructures.Medias;

namespace TelegramMediaGrabberBot.DataStructures;

public union ScrapedContent(TextContent, MediaContent);

public sealed record TextContent(string? Text);

public sealed record MediaContent(List<Media> Items, string? Text = null);

public sealed class ScrapedData : IDisposable
{
    public ScrapedContent Content { get; set; } = new TextContent(null);
    public string? Author { get; set; }
    public Uri? Uri { get; set; }

    public void Dispose()
    {
        if (Content is MediaContent mediaContent)
        {
            foreach (Media media in mediaContent.Items)
            {
                media.Dispose();
            }
        }
    }

    public string GetTelegramFormattedText(bool isSpoiler = false, bool isCaption = false)
    {
        StringBuilder sb = new();
        if (isSpoiler)
        {
            _ = sb.Append("<span class='tg-spoiler'>");
        }

        if (!string.IsNullOrWhiteSpace(Author))
        {
            _ = sb.Append("<b>").Append(HttpUtility.HtmlEncode(Author.Trim())).Append("</b>:\n");
        }

        string? text = Content switch
        {
            TextContent textContent => textContent.Text,
            MediaContent mediaContent => mediaContent.Text
        };
        if (!string.IsNullOrWhiteSpace(text))
        {
            _ = sb.Append(HttpUtility.HtmlEncode(text.Trim())).Append('\n');
        }

        if (Uri is not null)
        {
            _ = sb.Append("<a href='").Append(HttpUtility.HtmlAttributeEncode(Uri.AbsoluteUri.Trim()))
                .Append("'><i>Link</i></a>");
        }

        if (isSpoiler)
        {
            _ = sb.Append("</span>");
        }

        int maxLength = isCaption ? 1024 : 4096;
        string formattedText = sb.ToString();

        return formattedText.Length > maxLength
            ? formattedText[..(maxLength - 1)]
            : formattedText;
    }

    public bool IsValid() => Content switch
    {
        TextContent textContent => !string.IsNullOrWhiteSpace(textContent.Text),
        MediaContent mediaContent => mediaContent.Items.Count > 0
    };
}