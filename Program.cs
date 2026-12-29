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

IHost host = CreateHost(args);

try
{
    await host.RunAsync();
}
catch (Exception exception)
{
    host.Services.GetRequiredService<ILoggerFactory>()
        .CreateLogger("Application")
        .LogCritical(exception, "The application terminated unexpectedly");
    Environment.ExitCode = 1;
}

static IHost CreateHost(string[] args)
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

            _ = services.AddSingleton(settings);
            _ = services.AddHostedService<ClearTempBackgroundService>();
            _ = services.AddSingleton<TelegramUpdateHandler>();
            _ = services.AddSingleton<TelegramReceiverService>();
            _ = services.AddHostedService<TelegramPollingService>();

            ConfigureTelegramClient(services, settings.TelegramBotConfig);
            ConfigureHttpClients(services);
        })
        .Build();
}

static void ConfigureTelegramClient(IServiceCollection services, TelegramBotConfig? config)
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

static void ConfigureHttpClients(IServiceCollection services)
{
    _ = services.AddHttpClient("default", client =>
    {
        client.DefaultRequestHeaders.UserAgent.ParseAdd(
            "Mozilla/5.0 (Windows NT 10.0; Win64; x64) " +
            "AppleWebKit/537.36 (KHTML, like Gecko) Chrome/107.0.0.0 Safari/537.36 Edg/107.0.1418.35");
    });
}
