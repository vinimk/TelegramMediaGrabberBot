using Telegram.Bot;
using TelegramMediaGrabberBot;
using TelegramMediaGrabberBot.Config;
using TelegramMediaGrabberBot.Services;
using TelegramMediaGrabberBot.TelegramHandler;

DotEnvConfiguration.Load();

if (args.Length > 0 && args[0] == "--scrape")
{
    Environment.ExitCode = await ScrapeCommand.RunAsync(args[1..]);
    return;
}

IHost host = Host.CreateDefaultBuilder(args)
    .ConfigureServices((hostContext, services) =>
    {
        IConfiguration configuration = hostContext.Configuration;

        AppSettings appSettings = AppSettingsLoader.Load(configuration);
        TelegramBotConfig? telegramBotConfig = appSettings.TelegramBotConfig;

        _ = services.AddSingleton(appSettings);

        _ = services.AddHostedService<ClearTempBackgroundService>();

        _ = services.AddHttpClient("telegram_bot_client")
            .AddTypedClient<ITelegramBotClient>((httpClient, _) =>
            {
                if (string.IsNullOrWhiteSpace(telegramBotConfig?.BotToken))
                {
                    throw new InvalidOperationException("Set TELEGRAM_BOT_TOKEN in .env or the process environment before starting the bot.");
                }

                TelegramBotClientOptions options = new(telegramBotConfig.BotToken);
                return new TelegramBotClient(options, httpClient);
            });
        _ = services.AddHttpClient("default",
            client =>
            {
                client.DefaultRequestHeaders.UserAgent.ParseAdd(
                    "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/107.0.0.0 Safari/537.36 Edg/107.0.1418.35");
            }
        );

        _ = services.AddSingleton<TelegramUpdateHandler>();
        _ = services.AddSingleton<TelegramReceiverService>();

        _ = services.AddHostedService<TelegramPollingService>();
    })
    .Build();

try
{
    await host.RunAsync();
}
catch (Exception ex)
{
    Console.Error.WriteLine($"Application failed: {ex}");
}
