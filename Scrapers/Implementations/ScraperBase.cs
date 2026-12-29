using TelegramMediaGrabberBot.DataStructures;

namespace TelegramMediaGrabberBot.Scrapers.Implementations;

public abstract class ScraperBase
{
    protected readonly IHttpClientFactory _httpClientFactory;
    protected readonly ILogger _logger;

    protected ScraperBase(IHttpClientFactory httpClientFactory, ILoggerFactory loggerFactory)
    {
        _httpClientFactory = httpClientFactory;
        _logger = loggerFactory.CreateLogger(GetType().FullName ?? GetType().Name);
    }

    public abstract Task<ScrapedData?> ExtractContentAsync(Uri uri, bool forceDownload = false);
}