using TelegramMediaGrabberBot.Models;
using TelegramMediaGrabberBot.Utils;

namespace TelegramMediaGrabberBot.Scrapers.Providers;

public class GalleryDlScraper(IHttpClientFactory httpClientFactory, ILoggerFactory loggerFactory)
    : ScraperBase(httpClientFactory, loggerFactory)
{
    public override async Task<ScrapedData?> ExtractContentAsync(Uri uri, bool forceDownload = false)
    {
        List<Models.Medias.MediaDetails> medias = await GalleryDlDownloader.DownloadAsync(uri.AbsoluteUri);
        return medias.Count == 0
            ? null
            : new ScrapedData
            {
                Uri = uri,
                Content = new MediaContent([.. medias])
            };
    }
}
