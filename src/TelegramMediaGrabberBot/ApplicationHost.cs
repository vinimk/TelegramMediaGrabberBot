using Microsoft.Extensions.Options;
using Telegram.Bot;
using TelegramMediaGrabberBot.Config;
using TelegramMediaGrabberBot.Scrapers;
using TelegramMediaGrabberBot.Services;
using TelegramMediaGrabberBot.Telegram;

namespace TelegramMediaGrabberBot;

internal static class ApplicationHost
{
    public static IHost Create(string[] args)
    {
        return Host.CreateDefaultBuilder(args)
            .ConfigureLogging(logging =>
            {
                logging.ClearProviders();
                _ = logging.AddSimpleConsole(options =>
                {
                    options.SingleLine = true;
                    options.TimestampFormat = "yyyy-MM-dd HH:mm:ss.fff 'UTC' ";
                    options.UseUtcTimestamp = true;
                });
            })
            .ConfigureServices((context, services) =>
            {
                AppSettings settings = AppSettingsLoader.Load(context.Configuration);
                ValidateSettings(settings);

                _ = services.AddSingleton(settings);
                _ = services.AddSingleton<IValidateOptions<AppSettings>, AppSettingsValidator>();
                _ = services.AddSingleton<Scraper>();
                _ = services.AddHostedService<ClearTempBackgroundService>();
                _ = services.AddSingleton<TelegramUpdateHandler>();
                _ = services.AddSingleton<TelegramReceiverService>();
                _ = services.AddHostedService<TelegramPollingService>();

                ConfigureTelegramClient(services, settings.TelegramBotConfig);
                ConfigureHttpClients(services);
            })
            .Build();
    }

    private static void ValidateSettings(AppSettings settings)
    {
        ValidateOptionsResult result = new AppSettingsValidator().Validate(Options.DefaultName, settings);
        if (result.Failed)
        {
            throw new OptionsValidationException(nameof(AppSettings), typeof(AppSettings), result.Failures);
        }
    }

    private static void ConfigureTelegramClient(IServiceCollection services, TelegramBotConfig? config)
    {
        _ = services.AddHttpClient("telegram_bot_client")
            .AddTypedClient<ITelegramBotClient>((httpClient, _) =>
            {
                if (string.IsNullOrWhiteSpace(config?.BotToken))
                {
                    throw new InvalidOperationException(
                        "Set TELEGRAM_BOT_TOKEN in .env or the process environment before starting the bot.");
                }

                TelegramBotClientOptions options = new(config.BotToken);
                return new TelegramBotClient(options, httpClient);
            });
    }

    private static void ConfigureHttpClients(IServiceCollection services)
    {
        _ = services.AddHttpClient("default", client =>
        {
            client.DefaultRequestHeaders.UserAgent.ParseAdd(
                "Mozilla/5.0 (Windows NT 10.0; Win64; x64) " +
                "AppleWebKit/537.36 (KHTML, like Gecko) Chrome/107.0.0.0 Safari/537.36 Edg/107.0.1418.35");
        });
    }
}
