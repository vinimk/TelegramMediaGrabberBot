using TelegramMediaGrabberBot;
using TelegramMediaGrabberBot.Config;

DotEnvConfiguration.Load();

if (args.Length > 0 && args[0] == "--scrape")
{
    Environment.ExitCode = await ScrapeCommand.RunAsync(args[1..]);
    return;
}

IHost host = ApplicationHost.Create(args);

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
