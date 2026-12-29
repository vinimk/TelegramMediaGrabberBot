using TelegramMediaGrabberBot.DataStructures;
using TelegramMediaGrabberBot.DataStructures.Medias;

namespace TelegramMediaGrabberBot.IntegrationTests;

public sealed class ScrapedDataTests
{
    [Fact]
    public void Text_content_is_valid_and_included_in_the_telegram_text()
    {
        ScrapedData data = new()
        {
            Content = new TextContent("A text post")
        };

        Assert.True(data.IsValid());
        Assert.Contains("A text post", data.GetTelegramFormattedText());
    }

    [Fact]
    public void Media_content_is_valid_and_preserves_its_caption_text()
    {
        ScrapedData data = new()
        {
            Uri = new Uri("https://example.com/post"),
            Content = new MediaContent(
                [new Media { Type = MediaType.Image, Uri = new Uri("https://example.com/image.jpg") }],
                "A media caption")
        };

        Assert.True(data.IsValid());
        Assert.Contains("A media caption", data.GetTelegramFormattedText());
    }

    [Fact]
    public void Media_content_without_media_is_invalid()
    {
        ScrapedData data = new()
        {
            Content = new MediaContent([], "Caption without media")
        };

        Assert.False(data.IsValid());
    }
}
