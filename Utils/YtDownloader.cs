using CliWrap;
using CliWrap.Buffered;
using System.Text;
using TagLib;
using TagLib.Matroska;
using TelegramMediaGrabberBot.DataStructures.Medias;
using File = System.IO.File;
using Tag = TagLib.Matroska.Tag;

namespace TelegramMediaGrabberBot.Utils;

public static class YtDownloader
{
    private static DateTime LastUpdateOfYtDlp;
    private static readonly ILogger log = ApplicationLogging.CreateLogger("YtDownloader");

    private static readonly string[] updateArguments =
    [
        "-m", "pip", "install", "--upgrade", "yt-dlp[default,curl-cffi]"
    ];

    private static readonly int
        _maxFileSize =
            52428800; //about 50MB, current filesize limit for telegram bots https://core.telegram.org/bots/faq#how-do-i-upload-a-large-file

    private static readonly string _ytdlpFormat =
        "bv*[filesize<=45M]+ba[filesize<=5M]/bv*[filesize_approx<=45M]+ba[filesize_approx<=5M]/bv*[vbr<=700]+ba/b*[filesize<50M]/b*[filesize_approx<50M]/b";

    private static readonly SemaphoreSlim _semaphore = new(3);

    static YtDownloader()
    {
        LastUpdateOfYtDlp = new DateTime();
    }

    public static Task<MediaDetails?> DownloadVideoFromUrlAsync(string url, bool forceDownload = false,
        bool updatedYtDl = false, string? username = null, string? password = null)
    {
        return DownloadVideoFromUrlInternalAsync(url, forceDownload, updatedYtDl, username, password,
            semaphoreAlreadyAcquired: false);
    }

    private static async Task<MediaDetails?> DownloadVideoFromUrlInternalAsync(string url, bool forceDownload,
        bool updatedYtDl, string? username, string? password, bool semaphoreAlreadyAcquired)
    {
        if (!semaphoreAlreadyAcquired)
        {
            await _semaphore.WaitAsync();
        }

        try
        {
            YtDlpProviderOptions provider = YtDlpProviderOptions.ForUrl(url);
            bool hasCredentials = !string.IsNullOrEmpty(username) && !string.IsNullOrEmpty(password);
            string[] argumentsAuth = [];
            if (provider.SupportsUsernamePasswordAuthentication &&
                username is { Length: > 0 } userName && password is { Length: > 0 } userPassword)
            {
                argumentsAuth = ["--username", userName, "--password", userPassword];
            }

            if (provider.SkipsUsernamePasswordAuthentication && hasCredentials)
            {
                log.LogInformation("Skipping Instagram username/password auth; yt-dlp Instagram extraction requires session cookies.");
            }

            string[] userAgentArguments = provider.UserAgentArguments;
            string[] continueOnErrorArguments = provider.ContinueOnErrorArguments;

            if (!forceDownload) //only use the getURL method if ForceDownload is disabled
            {
                string[] argumentsGetUrl =
                [
                    ..argumentsAuth,
                    "--get-url", url, "-f", _ytdlpFormat
                ];

                BufferedCommandResult urlResult = await Cli.Wrap("yt-dlp")
                    .WithArguments(argumentsGetUrl)
                    .WithValidation(CommandResultValidation.None)
                    .ExecuteBufferedAsync();


                if (urlResult.StandardOutput.Length > 0 &&
                    urlResult.StandardOutput.Split("\n").Length <=
                    2) //workarround for some providers (youtube shorts for ex) that has different tracks for video/sound, we need to force
                {
                    return new MediaDetails
                    { Uri = new Uri(urlResult.StandardOutput.Replace("\n", "")), Type = MediaType.Video };
                }
            }


            //first check for the filesize 

            List<string> argumentsFileSize =
            [ //"-vU"
                ..argumentsAuth, ..userAgentArguments, ..continueOnErrorArguments, "-O",
                "%(filesize,filesize_approx)s", "-f", _ytdlpFormat,
                "--embed-metadata", "--exec", "echo", url
            ];

            BufferedCommandResult dlFileSize = await Cli.Wrap("yt-dlp")
                .WithArguments(argumentsFileSize)
                .WithValidation(CommandResultValidation.None)
                .ExecuteBufferedAsync();

            if (dlFileSize.StandardOutput.Length >
                0) //workarround for some providers (ie tiktok that return weird separated filenames)
            {
                if (int.TryParse(dlFileSize.StandardOutput.Trim(), out int fileSize) &&
                    fileSize > _maxFileSize)
                {
                    throw new InvalidOperationException("File too big");
                }
            }

            _ = Directory.CreateDirectory("tmp");
            string fileNamePrefix = Path.Combine("tmp", Guid.NewGuid().ToString("N"));
            string fileName = provider.UsesPlaylistOutputTemplate
                ? $"{fileNamePrefix}-%(playlist_index)s-%(id)s.%(ext)s"
                : $"{fileNamePrefix}.mp4";
            string[] executeArguments = provider.UsesPlaylistOutputTemplate ? [] : ["--exec", "echo"];

            IEnumerable<string> arguments =
            [
                ..argumentsAuth,
                ..userAgentArguments,
                ..continueOnErrorArguments,
                //"-vU"
                "-o", fileName, "-f", _ytdlpFormat
                //,"--ppa", $"FFmpeg:-max_muxing_queue_size 9999 -c:v libx264 -crf 23 -maxrate 4.5M -preset faster -flags +global_header -pix_fmt yuv420p -profile:v baseline -movflags +faststart -c:a aac -ac 2"
                ,
                "--embed-metadata",
                ..executeArguments,
                url
            ];

            BufferedCommandResult dlResult = await Cli.Wrap("yt-dlp")
                .WithArguments(arguments).WithValidation(CommandResultValidation.None)
                .ExecuteBufferedAsync();

            if (provider.UsesPlaylistOutputTemplate)
            {
                FileInfo? downloadedVideo = Directory.EnumerateFiles("tmp", $"{Path.GetFileName(fileNamePrefix)}-*")
                    .Select(path => new FileInfo(path))
                    .Where(file => file.Extension.Equals(".mp4", StringComparison.OrdinalIgnoreCase) ||
                                   file.Extension.Equals(".m4v", StringComparison.OrdinalIgnoreCase) ||
                                   file.Extension.Equals(".mov", StringComparison.OrdinalIgnoreCase) ||
                                   file.Extension.Equals(".mkv", StringComparison.OrdinalIgnoreCase) ||
                                   file.Extension.Equals(".webm", StringComparison.OrdinalIgnoreCase))
                    .OrderBy(file => GetPlaylistIndex(file.Name))
                    .FirstOrDefault();
                fileName = downloadedVideo?.FullName ?? string.Empty;
                if (downloadedVideo is null)
                {
                    throw new InvalidOperationException(
                        $"yt-dlp did not produce an Instagram video (exit code {dlResult.ExitCode}): {dlResult.StandardError.Trim()}");
                }
            }
            else if (dlResult.StandardOutput.Length >
                     0) //workarround for some providers (ie tiktok that return weird separated filenames)
            {
                log.LogInformation("Info: {buffer}", dlResult.StandardOutput);

                string[] output = dlResult.StandardOutput.Split(Environment.NewLine);

                fileName = output[^2];
            }

            if (File.Exists(fileName))
            {
                FileInfo fi = new(fileName);
                if (fi.Length > _maxFileSize)
                {
                    throw new InvalidOperationException("File too big");
                }

                Stream stream = File.OpenRead(fileName);
                log.LogInformation("Downloaded video for URL {Url}, size: {Size} MB", url,
                    fi.Length / 1024.0f / 1024.0f);

                try
                {
                    using TagLib.File tfile = TagLib.File.Create(fileName, $"video/{fi.Extension.Replace(".", string.Empty)}",
                        ReadStyle.Average);
                    string? description, author;
                    if (tfile.TagTypes == TagTypes.Matroska)
                    {
                        Dictionary<string, List<SimpleTag>> simpleTags =
                            ((Tag)tfile.GetTag(TagTypes.Matroska)).SimpleTags;
                        description = simpleTags["DESCRIPTION"]?.FirstOrDefault()?.Value?.ToString();
                        author = simpleTags["ARTIST"]?.FirstOrDefault()?.Value?.ToString();
                    }
                    else
                    {
                        description = tfile.Tag?.Description;
                        author = tfile.Tag?.FirstPerformer;
                    }

                    return new MediaDetails
                    {
                        Stream = stream,
                        Content = description,
                        Author = author,
                        Type = MediaType.Video
                    };
                }
                catch (Exception ex)
                {
                    log.LogInformation(ex, "metadata extraction for {url}", url);
                    return new MediaDetails
                    {
                        Stream = stream,
                        Type = MediaType.Video
                    };
                }
            }
            else
            {
                if (dlResult.StandardError.Length > 0) // if there is an error try and update yt-dl
                {
                    log.LogInformation("Error downloading: {buffer}", dlResult.StandardError);

                    if (DateTime.Compare(LastUpdateOfYtDlp, DateTime.Now.AddDays(-1)) < 0) //update only once a day
                    {
                        LastUpdateOfYtDlp = DateTime.Now;

                        await UpdateYtDlpAsync();

                        if (!updatedYtDl)
                        {
                            return await DownloadVideoFromUrlInternalAsync(url, forceDownload, true, username, password,
                                semaphoreAlreadyAcquired: true);
                        }
                    }
                }
            }
        }
        finally
        {
            if (!semaphoreAlreadyAcquired)
            {
                _ = _semaphore.Release();
            }
        }

        return null;
    }

    private static int GetPlaylistIndex(string fileName)
    {
        int firstSeparator = fileName.IndexOf('-');
        int secondSeparator = firstSeparator < 0 ? -1 : fileName.IndexOf('-', firstSeparator + 1);
        return secondSeparator > firstSeparator + 1 &&
               int.TryParse(fileName.AsSpan(firstSeparator + 1, secondSeparator - firstSeparator - 1), out int index)
            ? index
            : int.MaxValue;
    }

    public static async Task UpdateYtDlpAsync()
    {
        log.LogInformation("Updating yt-dlp");

        StringBuilder stdOutBufferUpdate = new();

        _ = await Cli.Wrap("/opt/yt-dlp/bin/python")
            .WithArguments(updateArguments)
            .WithValidation(CommandResultValidation.None)
            .WithStandardOutputPipe(PipeTarget.ToStringBuilder(stdOutBufferUpdate))
            .ExecuteBufferedAsync();

        log.LogInformation("Info: {buffer}", stdOutBufferUpdate.ToString());
    }
}