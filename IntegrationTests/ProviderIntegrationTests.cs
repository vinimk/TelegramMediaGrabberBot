using System.Diagnostics;
using System.Text.Json;

namespace TelegramMediaGrabberBot.IntegrationTests;

public class ProviderIntegrationTests
{
    public static TheoryData<string, string> ProviderFixtures => GetConfiguredProviderFixtures();

    [Theory]
    [MemberData(nameof(ProviderFixtures))]
    public async Task Provider_extracts_media_and_telegram_caption(string provider, string fixtureVariable)
    {
        (string envFilePath, Dictionary<string, string> fixtures) = ReadFixtureFile();
        if (!fixtures.TryGetValue(fixtureVariable, out string? fixtureValue) || string.IsNullOrWhiteSpace(fixtureValue))
        {
            throw new InvalidOperationException($"Set {fixtureVariable} to a public {provider} media-post URL in provider-urls.env.");
        }
        if (!Uri.TryCreate(fixtureValue, UriKind.Absolute, out Uri? uri) ||
            uri.Scheme is not ("http" or "https"))
        {
            throw new InvalidOperationException($"{fixtureVariable} must be an absolute HTTP(S) URL.");
        }

        ValidateProviderUrl(provider, uri);
        ScrapeResult result = await RunScraperAsync(uri, envFilePath);

        Assert.True(result.IsValid, $"{provider} returned invalid scraped data.");
        Assert.Equal(uri.AbsoluteUri, result.SourceUrl);
        Assert.Equal("Media", result.Type);
        Assert.NotEmpty(result.Media);
        Assert.False(string.IsNullOrWhiteSpace(result.Caption), $"{provider} returned an empty Telegram caption.");
        Assert.InRange(result.Caption.Length, 1, 1024);
        Assert.Contains(uri.AbsoluteUri, result.Caption, StringComparison.OrdinalIgnoreCase);

        foreach (ScrapeMediaResult media in result.Media)
        {
            Assert.True(media.Type is "Image" or "Video", $"{provider} returned unexpected media type '{media.Type}'.");
            Assert.True(media.DownloadedBytes > 0, $"{provider} did not download any media bytes inside the Docker container.");
            Assert.True(media.HasVideoStream,
                $"{provider} media did not contain a decodable image or video stream inside the Docker container.");
        }
    }

    [Fact(Skip = "Gfycat shut down; there is no supported live media fixture to validate.")]
    public void Gfycat_provider_is_decommissioned()
    {
    }

private static async Task<ScrapeResult> RunScraperAsync(Uri uri, string envFilePath)
{
    string image = Environment.GetEnvironmentVariable("SCRAPER_DOCKER_IMAGE")
        ?? "telegram-media-grabber-test:local";
    ProcessStartInfo startInfo = new()
    {
        FileName = "docker",
        RedirectStandardOutput = true,
        RedirectStandardError = true,
        UseShellExecute = false
    };
    startInfo.ArgumentList.Add("run");
    startInfo.ArgumentList.Add("--rm");
    startInfo.ArgumentList.Add("--env-file");
    startInfo.ArgumentList.Add(envFilePath);
    startInfo.ArgumentList.Add(image);
    startInfo.ArgumentList.Add("--scrape");
    startInfo.ArgumentList.Add(uri.AbsoluteUri);

    using Process process = Process.Start(startInfo)
        ?? throw new InvalidOperationException("Could not start Docker. Install Docker and ensure it is available on PATH.");
    Task<string> outputTask = process.StandardOutput.ReadToEndAsync();
    Task<string> errorTask = process.StandardError.ReadToEndAsync();
    using CancellationTokenSource timeout = new(TimeSpan.FromMinutes(5));
    try
    {
        await process.WaitForExitAsync(timeout.Token);
    }
    catch (OperationCanceledException)
    {
        process.Kill(entireProcessTree: true);
        throw new TimeoutException("The Docker scraper command exceeded the five-minute test timeout.");
    }

    string output = await outputTask;
    string error = await errorTask;
    if (process.ExitCode != 0)
    {
        throw new InvalidOperationException($"Docker scraper exited with code {process.ExitCode}: {error}");
    }

    return JsonSerializer.Deserialize<ScrapeResult>(output, new JsonSerializerOptions(JsonSerializerDefaults.Web))
        ?? throw new InvalidOperationException("The Docker scraper returned no structured JSON result.");
}

private static (string Path, Dictionary<string, string> Values) ReadFixtureFile()
{
    string? envFilePath = Environment.GetEnvironmentVariable("PROVIDER_TEST_ENV_FILE");
    if (string.IsNullOrWhiteSpace(envFilePath))
    {
        DirectoryInfo? directory = new(AppContext.BaseDirectory);
        while (directory is not null)
        {
            string candidate = Path.Combine(directory.FullName, "IntegrationTests", "provider-urls.env");
            if (File.Exists(candidate))
            {
                envFilePath = candidate;
                break;
            }

            directory = directory.Parent;
        }
    }

    if (string.IsNullOrWhiteSpace(envFilePath) || !File.Exists(envFilePath))
    {
        throw new FileNotFoundException("Create IntegrationTests/provider-urls.env from the example or set PROVIDER_TEST_ENV_FILE.");
    }

    envFilePath = Path.GetFullPath(envFilePath);
    Dictionary<string, string> values = new(StringComparer.OrdinalIgnoreCase);
    foreach (string line in File.ReadLines(envFilePath))
    {
        string trimmedLine = line.Trim();
        if (trimmedLine.Length == 0 || trimmedLine.StartsWith('#'))
        {
            continue;
        }

        int separator = trimmedLine.IndexOf('=');
        if (separator <= 0)
        {
            throw new InvalidDataException("Invalid provider env file line; expected KEY=VALUE.");
        }

        values[trimmedLine[..separator]] = trimmedLine[(separator + 1)..];
    }

        return (envFilePath, values);
    }

    private static TheoryData<string, string> GetConfiguredProviderFixtures()
    {
        (string _, Dictionary<string, string> fixtures) = ReadFixtureFile();
        (string Provider, string Variable)[] configuredProviders =
        [
            ("Twitter", "TWITTER_TEST_URL"),
            ("X", "X_TEST_URL"),
            ("Instagram post", "INSTAGRAM_TEST_POST_URL"),
            ("Instagram reel", "INSTAGRAM_TEST_REELS_URL"),
            ("TikTok", "TIKTOK_TEST_URL"),
            ("YouTube Shorts", "YOUTUBE_SHORTS_TEST_URL"),
            ("Twitch clips", "TWITCH_CLIP_TEST_URL"),
            ("Facebook", "FACEBOOK_TEST_URL"),
            ("Bluesky", "BLUESKY_TEST_URL"),
            ("Threads", "THREADS_TEST_URL")
        ];

        TheoryData<string, string> data = new();
        foreach ((string provider, string variable) in configuredProviders)
        {
            if (fixtures.TryGetValue(variable, out string? url) && !string.IsNullOrWhiteSpace(url))
            {
                data.Add(provider, variable);
            }
        }

        return data;
    }

    private static void ValidateProviderUrl(string provider, Uri uri)
    {
        string host = uri.Host.ToLowerInvariant();
        bool valid = provider switch
        {
            "Twitter" => host is "twitter.com" or "www.twitter.com" or "x.com" or "www.x.com",
            "X" => host is "x.com" or "www.x.com",
            "Instagram post" or "Instagram reel" => host is "instagram.com" or "www.instagram.com",
            "TikTok" => host is "tiktok.com" or "www.tiktok.com" or "vm.tiktok.com",
            "YouTube Shorts" => (host is "youtube.com" or "www.youtube.com") &&
                                 uri.AbsolutePath.StartsWith("/shorts/", StringComparison.OrdinalIgnoreCase),
            "Twitch clips" => host is "clips.twitch.tv" or "twitch.tv" or "www.twitch.tv",
            "Facebook" => host is "facebook.com" or "www.facebook.com" or "fb.watch" or "m.facebook.com",
            "Bluesky" => host is "bsky.app" or "www.bsky.app",
            "Threads" => host is "threads.net" or "www.threads.net" or "threads.com" or "www.threads.com",
            _ => false
        };

        if (!valid)
        {
            throw new InvalidOperationException($"The URL for {provider} does not match that provider or supported format: {uri}");
        }
    }

    private sealed record ScrapeResult(
        string SourceUrl,
        bool IsValid,
        string Type,
        string? Author,
        string? Content,
        string Caption,
        ScrapeMediaResult[] Media);

    private sealed record ScrapeMediaResult(string? Type, long DownloadedBytes, bool HasVideoStream);
}
