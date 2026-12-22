using Microsoft.Extensions.Configuration;
using TelegramMediaGrabberBot.Config;

namespace TelegramMediaGrabberBot.IntegrationTests;

public class DotEnvConfigurationTests
{
    [Fact]
    public void DotEnv_credentials_are_available_to_the_shared_settings_loader()
    {
        Dictionary<string, string?> originalValues = new(StringComparer.Ordinal)
        {
            ["TELEGRAM_BOT_TOKEN"] = Environment.GetEnvironmentVariable("TELEGRAM_BOT_TOKEN"),
            ["BLUESKY_USERNAME"] = Environment.GetEnvironmentVariable("BLUESKY_USERNAME"),
            ["BLUESKY_PASSWORD"] = Environment.GetEnvironmentVariable("BLUESKY_PASSWORD"),
            ["INSTAGRAM_USERNAME"] = Environment.GetEnvironmentVariable("INSTAGRAM_USERNAME"),
            ["INSTAGRAM_PASSWORD"] = Environment.GetEnvironmentVariable("INSTAGRAM_PASSWORD")
        };
        string directory = Path.Combine(Path.GetTempPath(), $"dotenv-test-{Guid.NewGuid():N}");
        Directory.CreateDirectory(directory);
        string envFile = Path.Combine(directory, ".env");
        File.WriteAllLines(envFile,
        [
            "TELEGRAM_BOT_TOKEN=test-token",
            "BLUESKY_USERNAME=test-bluesky-user",
            "BLUESKY_PASSWORD='test=bluesky$pass'",
            "INSTAGRAM_USERNAME=test-instagram-user",
            "INSTAGRAM_PASSWORD=\"test\\\"instagram\\\\pass\""
        ]);

        try
        {
            foreach (string key in originalValues.Keys)
            {
                Environment.SetEnvironmentVariable(key, null);
            }

            DotEnvConfiguration.Load(envFile);
            IConfiguration configuration = new ConfigurationBuilder()
                .AddEnvironmentVariables()
                .Build();
            AppSettings settings = AppSettingsLoader.Load(configuration);

            Assert.Equal("test-token", settings.TelegramBotConfig?.BotToken);
            Assert.Equal("test-bluesky-user", settings.BlueSkyAuth?.UserName);
            Assert.Equal("test=bluesky$pass", settings.BlueSkyAuth?.Password);
            Assert.Equal("test-instagram-user", settings.InstagramAuth?.UserName);
            Assert.Equal("test\"instagram\\pass", settings.InstagramAuth?.Password);
        }
        finally
        {
            foreach ((string key, string? value) in originalValues)
            {
                Environment.SetEnvironmentVariable(key, value);
            }

            File.Delete(envFile);
            Directory.Delete(directory);
        }
    }
}
