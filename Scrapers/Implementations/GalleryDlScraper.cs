using TelegramMediaGrabberBot.DataStructures;
using TelegramMediaGrabberBot.Utils;

namespace TelegramMediaGrabberBot.Scrapers.Implementations;

public class GalleryDlScraper(IHttpClientFactory httpClientFactory, ILoggerFactory loggerFactory)
    : ScraperBase(httpClientFactory, loggerFactory)
{
    public override async Task<ScrapedData?> ExtractContentAsync(Uri uri, bool forceDownload = false)
    {
        List<DataStructures.Medias.MediaDetails> medias = await GalleryDlDownloader.DownloadAsync(uri.AbsoluteUri);
        return medias.Count == 0
            ? null
            : new ScrapedData
            {
                Uri = uri,
                Content = new MediaContent([.. medias])
            };
    }
}
