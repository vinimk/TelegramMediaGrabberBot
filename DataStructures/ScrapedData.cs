using System.Text;
using System.Web;
using TelegramMediaGrabberBot.DataStructures.Medias;

namespace TelegramMediaGrabberBot.DataStructures;

public class ScrapedData : IDisposable
{
    public string? Content { get; set; }
    public List<Media> Medias { get; set; } = [];
    public string? Author { get; set; }
    public Uri? Uri { get; set; }
    public ScrapedDataType Type { get; set; }

    public void Dispose()
    {
        foreach (Media media in Medias)
        {
            media.Dispose();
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

        if (!string.IsNullOrWhiteSpace(Content))
        {
            _ = sb.Append(HttpUtility.HtmlEncode(Content.Trim())).Append('\n');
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

    public bool IsValid() => Type switch
    {
        ScrapedDataType.Media => Medias.Count > 0,
        ScrapedDataType.Text => !string.IsNullOrWhiteSpace(Content),
        _ => false
    };
}