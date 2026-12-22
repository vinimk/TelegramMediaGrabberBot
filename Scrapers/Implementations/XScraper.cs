using System.Net.Http.Json;
using TelegramMediaGrabberBot.DataStructures;
using TelegramMediaGrabberBot.DataStructures.Medias;
using TelegramMediaGrabberBot.Serialization;
using Media = TelegramMediaGrabberBot.DataStructures.Medias.Media;

namespace TelegramMediaGrabberBot.Scrapers.Implementations;

public class XScraper(IHttpClientFactory httpClientFactory) : ScraperBase(httpClientFactory)
{

    public override Task<ScrapedData?> ExtractContentAsync(Uri url, bool forceDownload = false) =>
        ExtractFromFxAsync(url);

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
                ScrapedData scraped = new()
                {
                    Uri = url,
                    Content = post.Text,
                    Type = ScrapedDataType.Text
                };

                if (post.Author != null)
                {
                    scraped.Author = post.Author.Name;
                }

                AddMedia(post.Media?.Videos, static video => video.Url, MediaType.Video, scraped);
                AddMedia(post.Media?.Photos, static photo => photo.Url, MediaType.Image, scraped);

                return scraped;
            }
        }
        catch (Exception ex)
        {
            _logger.LogInformation(ex, "Failed to extract content from Fx API");
        }

        return null;
    }

    private static void AddMedia<T>(IEnumerable<T>? items, Func<T, string?> getUrl, MediaType mediaType,
        ScrapedData scraped)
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

            scraped.Medias.Add(new Media { Type = mediaType, Uri = new Uri(url) });
            scraped.Type = ScrapedDataType.Media;
        }
    }
}
