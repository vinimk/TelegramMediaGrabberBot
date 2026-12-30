using System.Diagnostics;
using System.Text.Json;

namespace TelegramMediaGrabberBot.IntegrationTests;

internal static class ProviderIntegrationTestSupport
{
    public static TheoryData<string, string> GetConfiguredFixtures(params (string Provider, string Variable)[] configuredProviders)
    {
        (string _, Dictionary<string, string> fixtures) = ReadFixtureFile();
        TheoryData<string, string> data = [];

        foreach ((string provider, string variable) in configuredProviders)
        {
            if (fixtures.TryGetValue(variable, out string? url) && !string.IsNullOrWhiteSpace(url))
            {
                data.Add(provider, variable);
            }
        }

        return data;
    }

    public static bool IsFixtureConfigured(string fixtureVariable)
    {
        (string _, Dictionary<string, string> fixtures) = ReadFixtureFile();
        return fixtures.TryGetValue(fixtureVariable, out string? url) && !string.IsNullOrWhiteSpace(url);
    }

    public static (string EnvFilePath, Uri Uri) GetFixture(string provider, string fixtureVariable)
    {
        (string envFilePath, Dictionary<string, string> fixtures) = ReadFixtureFile();
        if (!fixtures.TryGetValue(fixtureVariable, out string? fixtureValue) ||
            string.IsNullOrWhiteSpace(fixtureValue))
        {
            throw new InvalidOperationException(
                $"Set {fixtureVariable} to a public {provider} media-post URL in provider-urls.env.");
        }

        if (!Uri.TryCreate(fixtureValue, UriKind.Absolute, out Uri? uri) ||
            uri.Scheme is not ("http" or "https"))
        {
            throw new InvalidOperationException($"{fixtureVariable} must be an absolute HTTP(S) URL.");
        }

        return (envFilePath, uri);
    }

    public static void ValidateHost(string provider, Uri uri, params string[] hosts)
    {
        if (!hosts.Contains(uri.Host, StringComparer.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException($"The URL for {provider} does not match that provider or supported format: {uri}");
        }
    }

    public static async Task AssertMediaResultAsync(string provider, string fixtureVariable, params string[] hosts)
    {
        (string envFilePath, Uri uri) = GetFixture(provider, fixtureVariable);
        ValidateHost(provider, uri, hosts);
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
            Assert.True(media.HasVideoStream, $"{provider} media did not contain a decodable image or video stream inside the Docker container.");
        }
    }

    public static async Task AssertTextResultAsync(string provider, string fixtureVariable, params string[] hosts)
    {
        (string envFilePath, Uri uri) = GetFixture(provider, fixtureVariable);
        ValidateHost(provider, uri, hosts);
        ScrapeResult result = await RunScraperAsync(uri, envFilePath);

        Assert.True(result.IsValid, $"{provider} returned invalid scraped data.");
        Assert.Equal(uri.AbsoluteUri, result.SourceUrl);
        Assert.Equal("Text", result.Type);
        Assert.Empty(result.Media);
        Assert.False(string.IsNullOrWhiteSpace(result.Caption), $"{provider} returned an empty Telegram caption.");
        Assert.InRange(result.Caption.Length, 1, 1024);
        Assert.Contains(uri.AbsoluteUri, result.Caption, StringComparison.OrdinalIgnoreCase);
    }

    public static async Task<ScrapeResult> RunScraperAsync(Uri uri, string envFilePath)
    {
        bool useLocalSdkImage = string.Equals(Environment.GetEnvironmentVariable("SCRAPER_DOCKER_LOCAL"), "true",
            StringComparison.OrdinalIgnoreCase);
        string image = Environment.GetEnvironmentVariable("SCRAPER_DOCKER_IMAGE")
            ?? (useLocalSdkImage ? "telegram-media-grabber:local" : "telegram-media-grabber-test:local");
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
        startInfo.ArgumentList.Add("--volume");
        startInfo.ArgumentList.Add(
            $"{Environment.GetEnvironmentVariable("SCRAPER_DOCKER_DATA_VOLUME") ?? "telegram-media-grabber-test-data"}:/app/data");
        if (useLocalSdkImage)
        {
            startInfo.ArgumentList.Add("--entrypoint");
            startInfo.ArgumentList.Add("/usr/share/dotnet/dotnet");
            startInfo.ArgumentList.Add(image);
            startInfo.ArgumentList.Add("run");
            startInfo.ArgumentList.Add("--project");
            startInfo.ArgumentList.Add("/src/TelegramMediaGrabberBot/TelegramMediaGrabberBot.csproj");
            startInfo.ArgumentList.Add("--no-launch-profile");
            startInfo.ArgumentList.Add("--verbosity");
            startInfo.ArgumentList.Add("quiet");
            startInfo.ArgumentList.Add("--");
        }
        else
        {
            startInfo.ArgumentList.Add(image);
        }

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

        return JsonSerializer.Deserialize<ScrapeResult>(
                   output,
                   new JsonSerializerOptions(JsonSerializerDefaults.Web))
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
                string[] candidates =
                [
                    Path.Combine(directory.FullName, "tests", "TelegramMediaGrabberBot.IntegrationTests", "provider-urls.env"),
                    Path.Combine(directory.FullName, "IntegrationTests", "provider-urls.env")
                ];
                string? candidate = candidates.FirstOrDefault(File.Exists);
                if (candidate is not null)
                {
                    envFilePath = candidate;
                    break;
                }

                directory = directory.Parent;
            }
        }

        if (string.IsNullOrWhiteSpace(envFilePath) || !File.Exists(envFilePath))
        {
            throw new FileNotFoundException("Create tests/TelegramMediaGrabberBot.IntegrationTests/provider-urls.env from the example or set PROVIDER_TEST_ENV_FILE.");
        }

        envFilePath = Path.GetFullPath(envFilePath);
        Dictionary<string, string> values = [with(StringComparer.OrdinalIgnoreCase)];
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

    internal sealed record ScrapeResult(
        string SourceUrl,
        bool IsValid,
        string Type,
        string? Author,
        string? Content,
        string Caption,
        ScrapeMediaResult[] Media);

    internal sealed record ScrapeMediaResult(string? Type, long DownloadedBytes, bool HasVideoStream);
}

public sealed class SkipIfFixtureMissingAttribute : FactAttribute
{
    public SkipIfFixtureMissingAttribute(string fixtureVariable)
    {
        if (!ProviderIntegrationTestSupport.IsFixtureConfigured(fixtureVariable))
        {
            Skip = $"Set {fixtureVariable} in provider-urls.env to run this integration test.";
        }
    }
}
