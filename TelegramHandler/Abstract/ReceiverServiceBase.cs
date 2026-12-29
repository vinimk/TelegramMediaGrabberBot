using Telegram.Bot;
using Telegram.Bot.Polling;
using Telegram.Bot.Types;

namespace TelegramMediaGrabberBot.TelegramHandler.Abstract;

/// <summary>
///     An abstract class to compose Receiver Service and Update Handler classes
/// </summary>
/// <typeparam name="TUpdateHandler">Update Handler to use in Update Receiver</typeparam>
public abstract class ReceiverServiceBase<TUpdateHandler>(
    ITelegramBotClient botClient,
    TUpdateHandler updateHandler,
    ILogger<ReceiverServiceBase<TUpdateHandler>> logger) : IReceiverService
    where TUpdateHandler : IUpdateHandler
{
    private readonly ITelegramBotClient _botClient = botClient;
    private readonly ILogger<ReceiverServiceBase<TUpdateHandler>> _logger = logger;
    private readonly IUpdateHandler _updateHandlers = updateHandler;

    /// <summary>
    ///     Start to service Updates with provided Update Handler class
    /// </summary>
    /// <param name="stoppingToken"></param>
    /// <returns></returns>
    public async Task ReceiveAsync(CancellationToken stoppingToken)
    {
        ReceiverOptions receiverOptions = new()
        {
            AllowedUpdates = [],
            DropPendingUpdates = true
        };

        User me = await _botClient.GetMe(stoppingToken);
        _logger.LogInformation("Started receiving Telegram updates for bot {BotName}", me.Username ?? "unknown");

        await _botClient.ReceiveAsync(_updateHandlers, receiverOptions, stoppingToken);
    }
}