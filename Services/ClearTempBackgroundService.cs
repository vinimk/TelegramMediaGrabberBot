using CommunityToolkit.Diagnostics;
using TelegramMediaGrabberBot.Config;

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
                _ = Directory.CreateDirectory("tmp");
                DirectoryInfo temporaryDirectory = new("tmp");
                FileInfo[] files = temporaryDirectory.EnumerateFiles("*", SearchOption.AllDirectories).ToArray();
                _logger.LogInformation("Found {FileCount} temporary files", files.Length);
                DateTime cutoff = DateTime.UtcNow.AddMinutes(-5);
                foreach (FileInfo file in files)
                {
                    try
                    {
                        if (file.CreationTimeUtc < cutoff)
                        {
                            file.Delete();
                            _logger.LogInformation("Deleted {File}", file.FullName);
                        }
                    }
                    catch (Exception ex)
                    {
                        _logger.LogError(ex, "Failed to delete {file}", file.FullName);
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
                        _logger.LogError(ex, "Failed to delete {directory}", directory.FullName);
                    }
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed");
            }
        }
    }
}