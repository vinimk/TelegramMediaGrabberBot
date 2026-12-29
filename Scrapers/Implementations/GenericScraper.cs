using TelegramMediaGrabberBot.DataStructures;
using TelegramMediaGrabberBot.DataStructures.Medias;
using TelegramMediaGrabberBot.Utils;

namespace TelegramMediaGrabberBot.Scrapers.Implementations;

public class GenericScraper(IHttpClientFactory httpClientFactory) : ScraperBase(httpClientFactory)
{
    public override async Task<ScrapedData?> ExtractContentAsync(Uri uri, bool forceDownload = false)
    {
        MediaDetails? media = await YtDownloader.DownloadVideoFromUrlAsync(uri.AbsoluteUri, forceDownload);
        if (media != null)
        {
            ScrapedData scraped = new()
            {
                Uri = uri,
                Content = new MediaContent([media], media.Content),
                Author = media.Author
            };
            return scraped;
        }

        return null;
    }
}
