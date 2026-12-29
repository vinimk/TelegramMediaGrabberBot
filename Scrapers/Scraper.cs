using CommunityToolkit.Diagnostics;
using TelegramMediaGrabberBot.Config;
using TelegramMediaGrabberBot.DataStructures;
using TelegramMediaGrabberBot.Scrapers.Implementations;

namespace TelegramMediaGrabberBot.Scrapers;

public sealed class Scraper
{
    private readonly ScraperBase _genericScraper;
    private readonly ScraperBase _instagramScraper;
    private readonly ScraperBase _xScraper;
    private readonly ScraperBase? _blueSkyScraper;

    public Scraper(IHttpClientFactory httpClientFactory, AppSettings appSettings, ILoggerFactory loggerFactory)
    {
        Guard.IsNotNull(appSettings);

        _genericScraper = new GenericScraper(httpClientFactory, loggerFactory);
        _xScraper = new XScraper(httpClientFactory, loggerFactory);
        _instagramScraper = new InstagramScraper(
            httpClientFactory,
            loggerFactory,
            appSettings.InstagramMetadataHosts ?? []);

        _blueSkyScraper = CreateBlueSkyScraper(httpClientFactory, loggerFactory, appSettings.BlueSkyAuth);
    }

    public Task<ScrapedData?> GetScrapedDataFromUrlAsync(Uri uri, bool forceDownload = false)
    {
        ScraperBase scraper = forceDownload ? _genericScraper : FindScraper(uri.Host);
        return scraper.ExtractContentAsync(uri, forceDownload);
    }

    private ScraperBase FindScraper(string host)
    {
        string normalizedHost = host.StartsWith("www.", StringComparison.OrdinalIgnoreCase)
            ? host[4..]
            : host;

        if (IsHostOrSubdomain(normalizedHost, "x.com") ||
            IsHostOrSubdomain(normalizedHost, "twitter.com"))
        {
            return _xScraper;
        }

        if (_blueSkyScraper is not null && IsHostOrSubdomain(normalizedHost, "bsky.app"))
        {
            return _blueSkyScraper;
        }

        if (IsHostOrSubdomain(normalizedHost, "instagram.com") ||
            IsHostOrSubdomain(normalizedHost, "ddinstagram.com"))
        {
            return _instagramScraper;
        }

        return _genericScraper;
    }

    private static BlueSkyScraper? CreateBlueSkyScraper(
        IHttpClientFactory httpClientFactory,
        ILoggerFactory loggerFactory,
        BlueSkyAuth? authentication)
    {
        if (authentication is null)
        {
            return null;
        }

        if (authentication.UserName is not { } userName || authentication.Password is not { } password)
        {
            throw new InvalidOperationException("Both Bluesky username and password must be configured together.");
        }

        return new BlueSkyScraper(httpClientFactory, loggerFactory, userName, password);
    }

    private static bool IsHostOrSubdomain(string host, string domain) =>
        host.Equals(domain, StringComparison.OrdinalIgnoreCase) ||
        host.EndsWith($".{domain}", StringComparison.OrdinalIgnoreCase);
}
