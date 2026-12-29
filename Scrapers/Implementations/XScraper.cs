using TelegramMediaGrabberBot.DataStructures;
using TelegramMediaGrabberBot.DataStructures.Medias;
using TelegramMediaGrabberBot.Serialization;
using Media = TelegramMediaGrabberBot.DataStructures.Medias.Media;

namespace TelegramMediaGrabberBot.Scrapers.Implementations;

public class XScraper(IHttpClientFactory httpClientFactory, ILoggerFactory loggerFactory)
    : ScraperBase(httpClientFactory, loggerFactory)
{

    public override Task<ScrapedData?> ExtractContentAsync(Uri url, bool forceDownload = false)
    {
        return ExtractFromFxAsync(url);
    }

    private async Task<ScrapedData?> ExtractFromFxAsync(Uri url)
    {
        UriBuilder apiUriBuilder = new(url)
        {
            Scheme = Uri.UriSchemeHttps,
            Host = "api.fxtwitter.com",
            Port = -1
        };

        string apiUrl = apiUriBuilder.Uri.AbsoluteUri;

        try
        {
            using HttpClient client = _httpClientFactory.CreateClient("default");
            client.DefaultRequestHeaders.UserAgent.ParseAdd("TelegramMediaGrabberBot");

            FxApiResponse? response = await client.GetFromJsonAsync(apiUrl, FxApiJsonContext.Default.FxApiResponse);

            if (response != null &&
                response.Post != null)
            {
                XPost post = response.Post;
                List<Media> medias = [];
                ScrapedData scraped = new()
                {
                    Uri = url
                };

                if (post.Author != null)
                {
                    scraped.Author = post.Author.Name;
                }

                AddMedia(post.Media?.Videos, static video => video.Url, MediaType.Video, medias);
                AddMedia(post.Media?.Photos, static photo => photo.Url, MediaType.Image, medias);

                scraped.Content = medias.Count > 0
                    ? new MediaContent(medias, post.Text)
                    : new TextContent(post.Text);
                return scraped;
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to extract content from the X API for {SourceHost}", url.Host);
        }

        return null;
    }

    private static void AddMedia<T>(IEnumerable<T>? items, Func<T, string?> getUrl, MediaType mediaType,
        List<Media> medias)
    {
        if (items is null)
        {
            return;
        }

        foreach (T item in items)
        {
            string? url = getUrl(item);
            if (string.IsNullOrWhiteSpace(url))
            {
                continue;
            }

            medias.Add(new Media { Type = mediaType, Uri = new Uri(url) });
        }
    }
}
