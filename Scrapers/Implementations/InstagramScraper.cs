using CommunityToolkit.Diagnostics;
using HtmlAgilityPack;
using System.Web;
using TelegramMediaGrabberBot.DataStructures;
using TelegramMediaGrabberBot.DataStructures.Medias;
using TelegramMediaGrabberBot.Utils;

namespace TelegramMediaGrabberBot.Scrapers.Implementations;

public class InstagramScraper : ScraperBase
{
    private readonly List<string> _metadataHosts;

    public InstagramScraper(IHttpClientFactory httpClientFactory, ILoggerFactory loggerFactory,
        List<string> metadataHosts)
        : base(httpClientFactory, loggerFactory)
    {
        Guard.IsNotNull(metadataHosts);
        _metadataHosts = metadataHosts;
    }

    public override async Task<ScrapedData?> ExtractContentAsync(Uri instagramUrl, bool forceDownload = false)
    {
        for (int attempt = 0; attempt < 3; attempt++)
        {
            for (int hostIndex = 0; hostIndex < _metadataHosts.Count; hostIndex++)
            {
                ScrapedData? scrapedData = await ExtractFromMetaInstagramAsync(
                    _metadataHosts[hostIndex], instagramUrl, attempt + 1);
                if (scrapedData?.IsValid() == true)
                {
                    _logger.LogInformation(
                        "Extracted Instagram content through metadata host {MetadataHost} on attempt {Attempt}",
                        _metadataHosts[hostIndex], attempt + 1);
                    return scrapedData;
                }

                if (hostIndex < _metadataHosts.Count - 1 || attempt < 2)
                {
                    await Task.Delay(TimeSpan.FromSeconds(2));
                }
            }
        }

        _logger.LogInformation(
            "Instagram metadata extraction failed across {MetadataHostCount} configured hosts; falling back to yt-dlp",
            _metadataHosts.Count);
        MediaDetails? video = await YtDownloader.DownloadVideoFromUrlAsync(instagramUrl.AbsoluteUri, _logger);
        return video is not null
            ? new ScrapedData
            {
                Uri = instagramUrl,
                Content = new MediaContent([video], video.Content),
                Author = video.Author
            }
            : null;
    }


    private async Task<ScrapedData?> ExtractFromMetaInstagramAsync(string hostUrl, Uri instagramUrl, int attempt)
    {
        UriBuilder newUriBuilder = new(instagramUrl.AbsoluteUri)
        {
            Scheme = Uri.UriSchemeHttps,
            Host = hostUrl,
            Port = -1 //defualt port for schema
        };

        string newUrl = newUriBuilder.Uri.AbsoluteUri;

        try
        {
            using HttpClient client = _httpClientFactory.CreateClient("default");
            client.DefaultRequestHeaders.UserAgent.Clear();
            client.DefaultRequestHeaders.UserAgent.ParseAdd("discordbot");
            client.DefaultRequestHeaders.Accept.ParseAdd("application/json");

            using HttpResponseMessage response = await client.GetAsync(newUrl);
            if (!response.IsSuccessStatusCode)
            {
                _logger.LogDebug(
                    "Instagram metadata host {MetadataHost} returned HTTP {StatusCode} on attempt {Attempt}",
                    hostUrl, (int)response.StatusCode, attempt);
                return null;
            }

            if (response.IsSuccessStatusCode)
            {
                HtmlDocument doc = new();
                using Stream responseStream = await response.Content.ReadAsStreamAsync();
                doc.Load(responseStream);
                IEnumerable<HtmlNode> metaNodes = doc.DocumentNode.SelectSingleNode("//head")!.Descendants("meta");

                ScrapedData scraped = new()
                {
                    Uri = instagramUrl
                };
                List<Media> medias = [];
                string? content = null;

                HtmlNode? contentNode = metaNodes
                    .Where(x => x.GetAttributeValue("property", string.Empty) == "og:description")
                    .FirstOrDefault();

                if (contentNode is not null)
                {
                    content = HttpUtility.HtmlDecode(contentNode.GetAttributeValue("content", ""));
                }

                HtmlNode? authorNode = metaNodes.Where(x => x.GetAttributeValue("name", string.Empty) == "twitter:title")
                    .FirstOrDefault();

                if (authorNode is not null)
                {
                    scraped.Author = HttpUtility.HtmlDecode(authorNode.GetAttributeValue("content", ""));
                }

                HtmlNode? videoNode = metaNodes
                    .Where(x => x.GetAttributeValue("property", string.Empty) is "og:video" or "og:video:url")
                    .FirstOrDefault();

                if (videoNode is not null)
                {
                    string videoUrl = videoNode.GetAttributeValue("content", "");
                    if (!videoUrl.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
                    {
                        videoUrl = $"https://{hostUrl}{videoUrl}";
                    }

                    medias.Add(new Media { Type = MediaType.Video, Uri = new Uri(videoUrl) });
                }
                else
                {
                    HtmlNode? imageNode = metaNodes
                        .Where(x => x.GetAttributeValue("property", string.Empty) is "og:image" or "og:image:url")
                        .FirstOrDefault();

                    if (imageNode is not null)
                    {
                        string imageUrl = imageNode.GetAttributeValue("content", "");
                        if (!imageUrl.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
                        {
                            imageUrl = $"https://{hostUrl}{imageUrl}";
                        }

                        medias.Add(new Media { Type = MediaType.Image, Uri = new Uri(imageUrl) });
                    }
                }


                scraped.Content = new MediaContent(medias, content);
                return scraped;
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Instagram metadata extraction failed for host {MetadataHost}", hostUrl);
        }

        return null;
    }
}