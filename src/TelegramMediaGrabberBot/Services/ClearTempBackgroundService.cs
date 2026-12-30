using CommunityToolkit.Diagnostics;
using TelegramMediaGrabberBot.Config;
using TelegramMediaGrabberBot.Utils;

namespace TelegramMediaGrabberBot.Services;

public class ClearTempBackgroundService : BackgroundService
{
    private readonly ILogger<ClearTempBackgroundService> _logger;

    private readonly PeriodicTimer _timer;

    public ClearTempBackgroundService(ILogger<ClearTempBackgroundService> logger, AppSettings appSettings)
    {
        Guard.IsNotNull(appSettings.HoursBetweenBackgroundTask);
        _logger = logger;
        _timer = new PeriodicTimer(TimeSpan.FromHours((double)appSettings.HoursBetweenBackgroundTask));
    }

    public override void Dispose()
    {
        _timer.Dispose();
        base.Dispose();
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (await _timer.WaitForNextTickAsync(stoppingToken))
        {
            try
            {
                Directory.CreateDirectory(TemporaryFileStorage.RootPath);
                DirectoryInfo temporaryDirectory = new(TemporaryFileStorage.RootPath);
                FileInfo[] files = temporaryDirectory.EnumerateFiles("*", SearchOption.AllDirectories).ToArray();
                DateTime cutoff = DateTime.UtcNow.AddMinutes(-5);
                int deletedFileCount = 0;
                foreach (FileInfo file in files)
                {
                    try
                    {
                        if (file.CreationTimeUtc < cutoff)
                        {
                            file.Delete();
                            deletedFileCount++;
                        }
                    }
                    catch (Exception ex)
                    {
                        _logger.LogError(ex, "Failed to delete expired temporary file {FileName}", file.Name);
                    }
                }

                foreach (DirectoryInfo directory in temporaryDirectory.EnumerateDirectories("*", SearchOption.AllDirectories)
                             .OrderByDescending(directory => directory.FullName.Length))
                {
                    try
                    {
                        if (!directory.EnumerateFileSystemInfos().Any())
                        {
                            directory.Delete();
                        }
                    }
                    catch (Exception ex)
                    {
                        _logger.LogError(ex, "Failed to remove empty temporary directory {DirectoryName}",
                            directory.Name);
                    }
                }

                _logger.LogInformation(
                    "Temporary-file cleanup scanned {FileCount} files and removed {DeletedFileCount} expired files",
                    files.Length, deletedFileCount);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Temporary-file cleanup failed");
            }
        }
    }
}