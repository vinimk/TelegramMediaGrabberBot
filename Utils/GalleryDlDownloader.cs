using CliWrap;
using CliWrap.Buffered;
using TelegramMediaGrabberBot.DataStructures.Medias;

namespace TelegramMediaGrabberBot.Utils;

public static class GalleryDlDownloader
{
    private const long MaximumFileSize = 50 * 1024 * 1024;
    private static readonly SemaphoreSlim Semaphore = new(3);
    private static readonly string InstagramCookieFile =
        Environment.GetEnvironmentVariable("INSTAGRAM_COOKIE_FILE") ?? "/app/data/instagram-cookies.txt";
    private static readonly HashSet<string> ImageExtensions =
    [
        with(StringComparer.OrdinalIgnoreCase),
        ".avif",
        ".bmp",
        ".gif",
        ".heic",
        ".heif",
        ".jpeg",
        ".jpg",
        ".png",
        ".tif",
        ".tiff",
        ".webp"
    ];

    public static async Task<List<MediaDetails>> DownloadAsync(string url)
    {
        await Semaphore.WaitAsync();
        try
        {
            _ = Directory.CreateDirectory("tmp");
            string destination = Path.GetFullPath(Path.Combine("tmp", $"gallery-dl-{Guid.NewGuid():N}"));
            _ = Directory.CreateDirectory(destination);
            bool isInstagramUrl = IsInstagramUrl(url);
            bool hasInstagramCookies = isInstagramUrl && File.Exists(InstagramCookieFile);

            List<string> arguments =
            [
                "--config-ignore",
                "--no-input",
                "--quiet",
                "--filesize-max", MaximumFileSize.ToString(),
                "--directory", destination,
                "--option", "extractor.ytdl.enabled=true",
                "--option", "extractor.ytdl.module=yt_dlp",
                "--option", "downloader.ytdl.module=yt_dlp"
            ];
            if (hasInstagramCookies)
            {
                arguments.Add("--cookies");
                arguments.Add(InstagramCookieFile);
            }

            arguments.Add(url);

            BufferedCommandResult result = await ExecuteGalleryDlAsync(arguments);
            if (result.ExitCode != 0)
            {
                string error = result.StandardError.Trim();
                if (isInstagramUrl && IsAuthenticationFailure(error + Environment.NewLine + result.StandardOutput))
                {
                    string cookieHint = hasInstagramCookies
                        ? $"Refresh the exported cookie file at {InstagramCookieFile}."
                        : $"Export a Netscape-format Instagram cookie file to {InstagramCookieFile}.";
                    error = $"{error} {cookieHint}";
                }

                throw new InvalidOperationException(
                    $"gallery-dl failed for {url} (exit code {result.ExitCode}): {error}");
            }

            List<MediaDetails> media = [];
            try
            {
                foreach (string filePath in Directory.EnumerateFiles(destination, "*", SearchOption.AllDirectories))
                {
                    string extension = Path.GetExtension(filePath);
                    MediaType? mediaType = GetMediaType(extension);
                    if (mediaType is null)
                    {
                        continue;
                    }

                    FileInfo file = new(filePath);
                    if (file.Length > MaximumFileSize)
                    {
                        throw new InvalidOperationException("Downloaded media exceeds Telegram's 50 MB limit.");
                    }

                    media.Add(new MediaDetails
                    {
                        Stream = File.OpenRead(filePath),
                        Type = mediaType
                    });
                }
            }
            catch
            {
                foreach (MediaDetails item in media)
                {
                    item.Dispose();
                }

                throw;
            }

            return media;
        }
        finally
        {
            _ = Semaphore.Release();
        }
    }

    public static async Task<MediaDetails?> DownloadFirstAsync(string url)
    {
        List<MediaDetails> media = await DownloadAsync(url);
        if (media.Count == 0)
        {
            return null;
        }

        foreach (MediaDetails item in media.Skip(1))
        {
            item.Dispose();
        }

        return media[0];
    }

    private static Task<BufferedCommandResult> ExecuteGalleryDlAsync(IEnumerable<string> arguments)
    {
        return Cli.Wrap("gallery-dl")
            .WithArguments(arguments)
            .WithValidation(CommandResultValidation.None)
            .ExecuteBufferedAsync();
    }

    private static bool IsAuthenticationFailure(string output)
    {
        return output.Contains("401 Unauthorized", StringComparison.OrdinalIgnoreCase) ||
        output.Contains("login required", StringComparison.OrdinalIgnoreCase) ||
        output.Contains("login to view", StringComparison.OrdinalIgnoreCase) ||
        output.Contains("checkpoint_required", StringComparison.OrdinalIgnoreCase) ||
        output.Contains("challenge_required", StringComparison.OrdinalIgnoreCase) ||
        output.Contains("session has expired", StringComparison.OrdinalIgnoreCase);
    }

    private static bool IsInstagramUrl(string url)
    {
        return Uri.TryCreate(url, UriKind.Absolute, out Uri? uri) &&
        (uri.Host.Equals("instagram.com", StringComparison.OrdinalIgnoreCase) ||
         uri.Host.EndsWith(".instagram.com", StringComparison.OrdinalIgnoreCase) ||
         uri.Host.Equals("ddinstagram.com", StringComparison.OrdinalIgnoreCase) ||
         uri.Host.EndsWith(".ddinstagram.com", StringComparison.OrdinalIgnoreCase));
    }

    private static MediaType? GetMediaType(string extension)
    {
        return ImageExtensions.Contains(extension)
            ? MediaType.Image
            : extension.ToLowerInvariant() switch
            {
                ".m4v" or ".mkv" or ".mov" or ".mp4" or ".mpeg" or ".mpg" or ".webm" => MediaType.Video,
                _ => null
            };
    }
}
