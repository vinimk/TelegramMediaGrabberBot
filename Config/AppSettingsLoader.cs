using Microsoft.Extensions.Configuration;

namespace TelegramMediaGrabberBot.Config;

public static class AppSettingsLoader
{
    public static AppSettings Load(IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);

        TelegramBotConfig telegramBotConfig = new()
        {
            BotToken = configuration["TELEGRAM_BOT_TOKEN"]
        };

        (string? blueSkyUserName, string? blueSkyPassword) = ReadCredentials(configuration,
            "BLUESKY_USERNAME", "BLUESKY_PASSWORD");
        (string? instagramUserName, string? instagramPassword) = ReadCredentials(configuration,
            "INSTAGRAM_USERNAME", "INSTAGRAM_PASSWORD");

        return new AppSettings
        {
            TelegramBotConfig = telegramBotConfig,
            InstagramMetadataHosts = configuration.GetSection("InstagramMetadataHosts").Get<List<string>>() ?? [],
            SupportedWebSites = configuration.GetSection("SupportedWebSites").Get<List<string>>(),
            HoursBetweenBackgroundTask = configuration.GetValue<int?>("HoursBetweenBackgroundTask"),
            BlueSkyAuth = blueSkyUserName is null
                ? null
                : new BlueSkyAuth { UserName = blueSkyUserName, Password = blueSkyPassword },
            InstagramAuth = instagramUserName is null
                ? null
                : new InstagramAuth { UserName = instagramUserName, Password = instagramPassword }
        };
    }

    private static (string? UserName, string? Password) ReadCredentials(IConfiguration configuration,
        string userNameVariable, string passwordVariable)
    {
        string? userName = configuration[userNameVariable];
        string? password = configuration[passwordVariable];
        bool hasUserName = !string.IsNullOrWhiteSpace(userName);
        bool hasPassword = !string.IsNullOrWhiteSpace(password);
        if (hasUserName != hasPassword)
        {
            throw new InvalidOperationException($"Both {userNameVariable} and {passwordVariable} must be provided together.");
        }

        return hasUserName ? (userName, password) : (null, null);
    }
}
