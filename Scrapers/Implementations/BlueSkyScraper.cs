using CarpaNet;
using CarpaNet.Cbor;
using CarpaNet.Json;
using CommunityToolkit.Diagnostics;
using System.Text;
using System.Text.Json;
using TelegramMediaGrabberBot.DataStructures;
using TelegramMediaGrabberBot.DataStructures.Medias;
using TelegramMediaGrabberBot.Utils;

namespace TelegramMediaGrabberBot.Scrapers.Implementations;

public class BlueSkyScraper : ScraperBase
{
    private readonly string _userName;
    private readonly string _password;
    private readonly ILoggerFactory _loggerFactory;
    private readonly SemaphoreSlim _sessionLock = new(1, 1);
    private ATProtoClient? _atProtocol;

    public BlueSkyScraper(IHttpClientFactory httpClientFactory, ILoggerFactory loggerFactory,
        string userName, string password) : base(httpClientFactory, loggerFactory)
    {
        Guard.IsNotNullOrWhiteSpace(userName);
        Guard.IsNotNullOrWhiteSpace(password);
        _loggerFactory = loggerFactory;
        _userName = userName;
        _password = password;
    }

    public override async Task<ScrapedData?> ExtractContentAsync(Uri postUrl, bool forceDownload = false)
    {
        string[] pathSegments = postUrl.AbsolutePath.Split('/', StringSplitOptions.RemoveEmptyEntries);
        if (pathSegments.Length != 4 ||
            !pathSegments[0].Equals("profile", StringComparison.OrdinalIgnoreCase) ||
            !pathSegments[2].Equals("post", StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        string user = Uri.UnescapeDataString(pathSegments[1]);
        string rkey = Uri.UnescapeDataString(pathSegments[3]);
        ATUri atUri = new($"at://{user}/app.bsky.feed.post/{rkey}");
        ATProtoClient atProtocol = await GetAtProtoClientAsync();

        AppBsky.Feed.GetPostThreadOutput result = await atProtocol.AppBskyFeedGetPostThreadAsync(
            new AppBsky.Feed.GetPostThreadParameters
            {
                Uri = atUri,
                Depth = 0
            });

        if (result.Thread is not AppBsky.Feed.DefsThreadViewPost thread)
        {
            return null;
        }

        AppBsky.Feed.DefsPostView post = thread.Post;
        ScrapedData scrapedData = new()
        {
            Author = post.Author.DisplayName,
            Uri = postUrl
        };
        List<Media> medias = [];
        bool hasMediaEmbed = false;

        JsonElement postRecord = post.Record;
        string? postText = postRecord.ValueKind == JsonValueKind.Object &&
            postRecord.TryGetProperty("text", out JsonElement textElement)
                ? textElement.GetString()
                : null;

        if (postText is not null && postRecord.ValueKind == JsonValueKind.Object &&
            postRecord.TryGetProperty("facets", out JsonElement facetsElement) &&
            facetsElement.ValueKind == JsonValueKind.Array)
        {
            byte[] textBytes = Encoding.UTF8.GetBytes(postText);

            AppBsky.Richtext.Facet[] facets = facetsElement.EnumerateArray()
                .Select(AppBsky.Richtext.Facet.FromJson)
                .OfType<AppBsky.Richtext.Facet>()
                .OrderByDescending(x => x.Index.ByteStart)
                .ToArray();

            foreach (AppBsky.Richtext.Facet facet in facets)
            {
                if (facet.Features?.OfType<AppBsky.Richtext.FacetLink>().FirstOrDefault() is not { } link)
                {
                    continue;
                }

                long byteStart = facet.Index.ByteStart;
                long byteEnd = facet.Index.ByteEnd;
                if (byteStart < 0 || byteEnd < byteStart || byteEnd > textBytes.Length)
                {
                    continue;
                }

                int start = (int)byteStart;
                int end = (int)byteEnd;
                string firstPart = Encoding.UTF8.GetString(textBytes, 0, start);
                string secondPart = Encoding.UTF8.GetString(textBytes, end, textBytes.Length - end);
                textBytes = Encoding.UTF8.GetBytes($"{firstPart} {link.Uri}{secondPart}");
            }

            postText = Encoding.UTF8.GetString(textBytes);
        }

        if (post.Embed is AppBsky.Embed.ImagesView images)
        {
            hasMediaEmbed = true;
            foreach (AppBsky.Embed.ImagesViewImage image in images.Images)
            {
                Media media = new()
                {
                    Type = MediaType.Image,
                    Uri = new Uri(image.Fullsize)
                };
                medias.Add(media);
            }
        }
        else if (post.Embed is AppBsky.Embed.VideoView video)
        {
            hasMediaEmbed = true;
            MediaDetails? mediaDetails = await YtDownloader.DownloadVideoFromUrlAsync(video.Playlist, _logger,
                forceDownload: true);
            if (mediaDetails != null)
            {
                Media media = new()
                {
                    Type = MediaType.Video,
                    Stream = mediaDetails.Stream
                };
                medias.Add(media);
            }
        }
        else if (post.Embed is AppBsky.Embed.RecordWithMediaView record)
        {
            hasMediaEmbed = true;
            if (record.Media is AppBsky.Embed.ImagesView embedImages)
            {
                foreach (AppBsky.Embed.ImagesViewImage image in embedImages.Images)
                {
                    Media media = new()
                    {
                        Type = MediaType.Image,
                        Uri = new Uri(image.Fullsize)
                    };
                    medias.Add(media);
                }
            }
            else if (record.Media is AppBsky.Embed.VideoView embedVideo)
            {
                MediaDetails? mediaDetails = await YtDownloader.DownloadVideoFromUrlAsync(embedVideo.Playlist, _logger,
                    forceDownload: true);
                if (mediaDetails != null)
                {
                    Media media = new()
                    {
                        Type = MediaType.Video,
                        Stream = mediaDetails.Stream
                    };
                    medias.Add(media);
                }
            }
        }

        scrapedData.Content = hasMediaEmbed
            ? new MediaContent(medias, postText)
            : new TextContent(postText);
        return scrapedData;
    }

    private async Task<ATProtoClient> GetAtProtoClientAsync()
    {
        if (_atProtocol is not null)
        {
            return _atProtocol;
        }

        await _sessionLock.WaitAsync();
        try
        {
            _atProtocol ??= await ATProtoClient.CreateWithSessionAsync(
                identifier: _userName,
                password: _password,
                options: new ATProtoClientOptions
                {
                    JsonOptions = ATProtoJsonContext.DefaultOptions,
                    CborContext = ATProtoCborContext.Default,
                    LoggerFactory = _loggerFactory,
                    AutoRetryOnAuthFailure = true
                });

            return _atProtocol;
        }
        finally
        {
            _ = _sessionLock.Release();
        }
    }
}
