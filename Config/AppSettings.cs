namespace TelegramMediaGrabberBot.Config;

public record AppSettings
{
    public TelegramBotConfig? TelegramBotConfig { get; set; }
    public List<string>? SupportedWebSites { get; set; }
    public List<string>? InstagramMetadataHosts { get; set; }
    public int? HoursBetweenBackgroundTask { get; set; }
    public BlueSkyAuth? BlueSkyAuth { get; set; }
    public InstagramAuth? InstagramAuth { get; set; }
}