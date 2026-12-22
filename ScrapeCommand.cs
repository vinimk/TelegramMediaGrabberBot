using System.Diagnostics;
using System.Net;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using TelegramMediaGrabberBot.Config;
using TelegramMediaGrabberBot.DataStructures;
using TelegramMediaGrabberBot.DataStructures.Medias;
using TelegramMediaGrabberBot.Scrapers;
using TelegramMediaGrabberBot.Utils;

namespace TelegramMediaGrabberBot;

internal static class ScrapeCommand
{
    private const long MaximumMediaSize = 50 * 1024 * 1024;
    private const string MediaUserAgent = "facebookexternalhit/1.1";
    private static readonly HttpClient MediaHttpClient = CreateMediaHttpClient();

    public static async Task<int> RunAsync(string[] arguments)
    {
        if (arguments.Length != 1 ||
            !Uri.TryCreate(arguments[0], UriKind.Absolute, out Uri? uri) ||
            uri.Scheme is not ("http" or "https"))
        {
            await Console.Error.WriteLineAsync("Usage: TelegramMediaGrabberBot --scrape <http(s)-url>");
            return 2;
        }

        try
        {
            IConfiguration configuration = new ConfigurationBuilder()
                .SetBasePath(Directory.GetCurrentDirectory())
                .AddJsonFile("appsettings.json", optional: true)
                .AddEnvironmentVariables()
                .Build();

            AppSettings appSettings = configuration.Get<AppSettings>() ?? new AppSettings();
            (string? blueSkyUserName, string? blueSkyPassword) = ReadCredentials(configuration, "BlueSkyAuth",
                "BLUESKY_USERNAME", "BLUESKY_PASSWORD");
            appSettings.BlueSkyAuth = blueSkyUserName is null
                ? null
                : new BlueSkyAuth { UserName = blueSkyUserName, Password = blueSkyPassword };
            (string? instagramUserName, string? instagramPassword) = ReadCredentials(configuration, "InstagramAuth",
                "INSTAGRAM_USERNAME", "INSTAGRAM_PASSWORD");
            appSettings.InstagramAuth = instagramUserName is null
                ? null
                : new InstagramAuth { UserName = instagramUserName, Password = instagramPassword };
            appSettings.NitterInstances ??= [];
            appSettings.InstagramProxies ??= [];

            ApplicationLogging.LoggerFactory = NullLoggerFactory.Instance;
            ServiceCollection serviceCollection = new();
            _ = serviceCollection.AddHttpClient("default", client => client.DefaultRequestHeaders.UserAgent.ParseAdd(
                "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/107.0.0.0 Safari/537.36 Edg/107.0.1418.35"));
            using ServiceProvider services = serviceCollection.BuildServiceProvider();

            Scraper scraper = new(services.GetRequiredService<IHttpClientFactory>(), appSettings);
            using ScrapedData? data = await scraper.GetScrapedDataFromUrlAsync(uri);
            if (data is null)
            {
                await Console.Error.WriteLineAsync("Scraper returned no result.");
                return 1;
            }

            List<ScrapeCommandMedia> mediaResults = [];
            if (data.Medias is not null)
            {
                foreach (Media media in data.Medias)
                {
                    (long downloadedBytes, bool hasVideoStream) = await DownloadAndValidateMediaAsync(
                        media, uri, appSettings.InstagramAuth?.UserName, appSettings.InstagramAuth?.Password);
                    mediaResults.Add(new ScrapeCommandMedia(
                        media.Type?.ToString(),
                        downloadedBytes,
                        hasVideoStream));
                }
            }

            bool mediaValidationSucceeded = mediaResults.All(item =>
                item.DownloadedBytes > 0 && item.HasVideoStream);
            bool hasRequiredMedia = data.Type != ScrapedDataType.Media || mediaResults.Count > 0;
            ScrapeCommandResult result = new(
                uri.AbsoluteUri,
                data.IsValid() && mediaValidationSucceeded && hasRequiredMedia,
                data.Type.ToString(),
                data.Author,
                data.Content,
                data.GetTelegramFormatedText(isCaption: true),
                mediaResults.ToArray());

            await Console.Out.WriteLineAsync(JsonSerializer.Serialize(result, ScrapeCommandJsonContext.Default.ScrapeCommandResult));
            return result.IsValid ? 0 : 1;
        }
        catch (Exception exception)
        {
            await Console.Error.WriteLineAsync($"Scrape command failed: {exception.Message}");
            return 1;
        }
    }

    private static HttpClient CreateMediaHttpClient() => new() { Timeout = TimeSpan.FromMinutes(2) };

    private static async Task<(long DownloadedBytes, bool HasVideoStream)> DownloadAndValidateMediaAsync(
        Media media, Uri sourceUrl, string? instagramUserName, string? instagramPassword)
    {
        string filePath = Path.Combine(Path.GetTempPath(), $"scraper-media-{Guid.NewGuid():N}");
        try
        {
            await using (FileStream destination = File.Create(filePath))
            {
                if (media.Stream is not null)
                {
                    if (media.Stream.CanSeek)
                    {
                        media.Stream.Position = 0;
                    }

                    await CopyBoundedAsync(media.Stream, destination);
                }
                else if (media.Uri is not null)
                {
                    try
                    {
                        using HttpRequestMessage request = new(HttpMethod.Get, media.Uri);
                        request.Headers.UserAgent.ParseAdd(MediaUserAgent);
                        request.Headers.Referrer = sourceUrl;
                        request.Headers.Accept.ParseAdd("*/*");
                        using HttpResponseMessage response = await MediaHttpClient.SendAsync(request,
                            HttpCompletionOption.ResponseHeadersRead);
                        response.EnsureSuccessStatusCode();
                        if (response.Content.Headers.ContentLength > MaximumMediaSize)
                        {
                            throw new InvalidOperationException("Extracted media exceeds the 50 MB Telegram bot limit.");
                        }

                        await using Stream source = await response.Content.ReadAsStreamAsync();
                        await CopyBoundedAsync(source, destination);
                    }
                    catch (HttpRequestException exception) when (exception.StatusCode is
                        HttpStatusCode.Forbidden or HttpStatusCode.Unauthorized)
                    {
                        using MediaDetails? downloadedMedia = await YtDownloader.DownloadVideoFromUrlAsync(
                            sourceUrl.AbsoluteUri, forceDownload: true, username: instagramUserName,
                            password: instagramPassword);
                        if (downloadedMedia?.Stream is null)
                        {
                            throw new InvalidOperationException(
                                "The provider denied direct media download and yt-dlp could not download the source.");
                        }

                        if (downloadedMedia.Stream.CanSeek)
                        {
                            downloadedMedia.Stream.Position = 0;
                        }

                        await CopyBoundedAsync(downloadedMedia.Stream, destination);
                    }
                }
                else
                {
                    throw new InvalidOperationException("Extracted media has neither a downloadable URI nor a stream.");
                }
            }

            long downloadedBytes = new FileInfo(filePath).Length;
            if (downloadedBytes == 0)
            {
                throw new InvalidOperationException("Extracted media download returned an empty file.");
            }

            ProcessStartInfo startInfo = new()
            {
                FileName = "ffprobe",
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false
            };
            startInfo.ArgumentList.Add("-v");
            startInfo.ArgumentList.Add("error");
            startInfo.ArgumentList.Add("-show_entries");
            startInfo.ArgumentList.Add("stream=codec_type");
            startInfo.ArgumentList.Add("-of");
            startInfo.ArgumentList.Add("default=noprint_wrappers=1:nokey=1");
            startInfo.ArgumentList.Add(filePath);

            using Process process = Process.Start(startInfo)
                ?? throw new InvalidOperationException("Could not start ffprobe to validate downloaded media.");
            Task<string> outputTask = process.StandardOutput.ReadToEndAsync();
            Task<string> errorTask = process.StandardError.ReadToEndAsync();
            await process.WaitForExitAsync();
            string output = await outputTask;
            string error = await errorTask;
            if (process.ExitCode != 0)
            {
                throw new InvalidOperationException($"Downloaded media could not be decoded by ffprobe: {error}");
            }

            bool hasVideoStream = output.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries)
                .Any(streamType => streamType == "video");
            if (!hasVideoStream)
            {
                throw new InvalidOperationException("Downloaded media does not contain a decodable image or video stream.");
            }

            return (downloadedBytes, hasVideoStream);
        }
        finally
        {
            File.Delete(filePath);
        }
    }

    private static async Task CopyBoundedAsync(Stream source, Stream destination)
    {
        byte[] buffer = new byte[81920];
        long totalBytes = 0;
        int bytesRead;
        while ((bytesRead = await source.ReadAsync(buffer)) > 0)
        {
            totalBytes += bytesRead;
            if (totalBytes > MaximumMediaSize)
            {
                throw new InvalidOperationException("Extracted media exceeds the 50 MB Telegram bot limit.");
            }

            await destination.WriteAsync(buffer.AsMemory(0, bytesRead));
        }
    }

    private static (string? UserName, string? Password) ReadCredentials(IConfiguration configuration, string section,
        string userNameVariable, string passwordVariable)
    {
        string? userName = configuration[userNameVariable] ?? configuration[$"{section}:UserName"];
        string? password = configuration[passwordVariable] ?? configuration[$"{section}:Password"];
        bool hasUserName = !string.IsNullOrWhiteSpace(userName);
        bool hasPassword = !string.IsNullOrWhiteSpace(password);
        if (hasUserName != hasPassword)
        {
            throw new InvalidOperationException($"Both {userNameVariable} and {passwordVariable} must be provided together.");
        }

        return hasUserName ? (userName, password) : (null, null);
    }
}

internal sealed record ScrapeCommandResult(
    string SourceUrl,
    bool IsValid,
    string Type,
    string? Author,
    string? Content,
    string Caption,
    ScrapeCommandMedia[] Media);

internal sealed record ScrapeCommandMedia(string? Type, long DownloadedBytes, bool HasVideoStream);

[JsonSourceGenerationOptions(JsonSerializerDefaults.Web)]
[JsonSerializable(typeof(ScrapeCommandResult))]
[JsonSerializable(typeof(ScrapeCommandMedia[]))]
internal partial class ScrapeCommandJsonContext : JsonSerializerContext
{
}
