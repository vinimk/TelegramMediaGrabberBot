using TelegramMediaGrabberBot.Config;
using TelegramMediaGrabberBot.Telegram.Abstract;

namespace TelegramMediaGrabberBot.Telegram;

// Compose Polling and ReceiverService implementations
public class TelegramPollingService(
    ILogger<TelegramPollingService> logger,
    ILoggerFactory loggerFactory,
    IServiceProvider serviceProvider,
    AppSettings appSettings)
    : PollingServiceBase<TelegramReceiverService>(logger, loggerFactory, serviceProvider, appSettings)
{
}