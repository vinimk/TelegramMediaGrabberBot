using CommunityToolkit.Diagnostics;
using TelegramMediaGrabberBot.Config;
using TelegramMediaGrabberBot.DataStructures;
using TelegramMediaGrabberBot.Scrapers.Implementations;

namespace TelegramMediaGrabberBot.Scrapers;

public class Scraper
{
    private readonly BlueSkyScraper? _blueSkyScraper;
    private readonly GenericScraper _genericScraper;
    private readonly InstagramScraper _instagramScraper;
    private readonly XScraper _xScraper;

    public Scraper(IHttpClientFactory httpClientFactory, AppSettings appSettings)
    {
        Guard.IsNotNull(appSettings);
        Guard.IsNotNull(appSettings.InstagramMetadataHosts);
        _xScraper = new XScraper(httpClientFactory);

        if (appSettings.InstagramAuth != null)
        {
            Guard.IsNotNullOrWhiteSpace(appSettings.InstagramAuth.UserName);
            Guard.IsNotNullOrWhiteSpace(appSettings.InstagramAuth.Password);
            _instagramScraper = new InstagramScraper(httpClientFactory, appSettings.InstagramMetadataHosts,
                appSettings.InstagramAuth.UserName, appSettings.InstagramAuth.Password);
        }
        else
        {
            _instagramScraper = new InstagramScraper(httpClientFactory, appSettings.InstagramMetadataHosts);
        }

        if (appSettings.BlueSkyAuth != null)
        {
            Guard.IsNotNullOrWhiteSpace(appSettings.BlueSkyAuth.UserName);
            Guard.IsNotNullOrWhiteSpace(appSettings.BlueSkyAuth.Password);
            _blueSkyScraper = new BlueSkyScraper(httpClientFactory, appSettings.BlueSkyAuth.UserName,
                appSettings.BlueSkyAuth.Password);
        }

        _genericScraper = new GenericScraper(httpClientFactory);
    }

    public Task<ScrapedData?> GetScrapedDataFromUrlAsync(Uri uri, bool forceDownload = false)
    {
        ScraperBase scraper = forceDownload ? _genericScraper : GetScraperForHost(uri.Host);
        return scraper.ExtractContentAsync(uri, forceDownload);
    }

    private ScraperBase GetScraperForHost(string host)
    {
        if (host.StartsWith("www.", StringComparison.OrdinalIgnoreCase))
        {
            host = host[4..];
        }

        return host switch
        {
            _ when IsHostOrSubdomain(host, "x.com") ||
                   IsHostOrSubdomain(host, "twitter.com") => _xScraper,
            _ when IsHostOrSubdomain(host, "bsky.app") && _blueSkyScraper is not null => _blueSkyScraper,
            _ when IsHostOrSubdomain(host, "instagram.com") ||
                   IsHostOrSubdomain(host, "ddinstagram.com") => _instagramScraper,
            _ => _genericScraper
        };
    }

    private static bool IsHostOrSubdomain(string host, string domain) =>
        host.Equals(domain, StringComparison.OrdinalIgnoreCase) ||
        host.EndsWith($".{domain}", StringComparison.OrdinalIgnoreCase);
}
