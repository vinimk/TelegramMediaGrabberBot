using CommunityToolkit.Diagnostics;
using System.Text.RegularExpressions;
using Telegram.Bot;
using Telegram.Bot.Exceptions;
using Telegram.Bot.Polling;
using Telegram.Bot.Types;
using TelegramMediaGrabberBot.Config;
using TelegramMediaGrabberBot.Scrapers;

namespace TelegramMediaGrabberBot.Telegram;

public partial class TelegramUpdateHandler : IUpdateHandler
{
    private readonly ILogger<TelegramUpdateHandler> _logger;
    private readonly Scraper _scraper;
    private readonly IReadOnlyList<string> _supportedWebSites;

    public TelegramUpdateHandler(ILogger<TelegramUpdateHandler> logger, AppSettings appSettings,
        Scraper scraper)
    {
        Guard.IsNotNull(appSettings);
        _logger = logger;
        _scraper = scraper;
        _supportedWebSites = appSettings.SupportedWebSites ?? [];
    }

    public Task HandleUpdateAsync(ITelegramBotClient botClient, Update update, CancellationToken cancellationToken)
    {
        if (update.Message is { Text: { } text } message)
        {
            DispatchMessage(botClient, message, text, cancellationToken);
        }

        return Task.CompletedTask;
    }

    public async Task HandlePollingErrorAsync(ITelegramBotClient botClient, Exception exception,
        CancellationToken cancellationToken)
    {
        if (exception is ApiRequestException apiException)
        {
            _logger.LogWarning(exception,
                "Telegram polling request failed with API error {ErrorCode}; polling will retry",
                apiException.ErrorCode);
        }
        else
        {
            _logger.LogWarning(exception, "Telegram polling failed; polling will retry");
        }

        if (exception is RequestException)
        {
            await Task.Delay(TimeSpan.FromSeconds(2), cancellationToken);
        }
    }

    public Task HandleErrorAsync(ITelegramBotClient botClient, Exception exception, HandleErrorSource source,
        CancellationToken cancellationToken)
    {
        _logger.LogError(exception, "Telegram update receiver reported an error (source: {Source})", source);
        return Task.CompletedTask;
    }

    // Starts the work for each message without awaiting it, so the receiver can pick up the next
    // update right away. The started tasks log their own failures (see HandleAcendeCommandAsync and
    // TelegramMessageProcessor.ProcessMessage). The try/catch below only covers the synchronous
    // dispatch (URL parsing and task start-up), not the background work.
    private void DispatchMessage(ITelegramBotClient botClient, Message message, string text,
        CancellationToken cancellationToken)
    {
        try
        {
            _ = HandleAcendeCommandAsync(botClient, message, text, cancellationToken);

            foreach (Match match in UrlRegex().Matches(text))
            {
                string url = match.Value.TrimEnd('.', ',', '!', '?', ')', ']', '}');
                if (!Uri.TryCreate(url, UriKind.Absolute, out Uri? uri) || !IsSupportedWebsite(uri))
                {
                    continue;
                }

                _logger.LogInformation(
                    "Processing link from {SourceHost} in Telegram message {MessageId} (chat {ChatId})",
                    uri.Host, message.MessageId, message.Chat.Id);
                _ = TelegramMessageProcessor.ProcessMessage(
                    _scraper, uri, message, botClient, _logger, cancellationToken);
            }
        }
        catch (Exception exception)
        {
            _logger.LogError(exception,
                "Failed to dispatch Telegram message {MessageId} in chat {ChatId} ({ChatType})",
                message.MessageId, message.Chat.Id, message.Chat.Type);
        }
    }

    private async Task HandleAcendeCommandAsync(ITelegramBotClient botClient, Message message,
        string text, CancellationToken cancellationToken)
    {
        if (text.Split('@', 2)[0] != "/acende")
        {
            return;
        }

        try
        {
            await SendRojaoAsync(botClient, message, cancellationToken);
        }
        catch (Exception exception) when (
            exception is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
        {
            _logger.LogError(exception,
                "Failed to handle /acende command for Telegram message {MessageId} in chat {ChatId}",
                message.MessageId, message.Chat.Id);
        }
    }

    private static async Task SendRojaoAsync(ITelegramBotClient botClient, Message message,
        CancellationToken cancellationToken)
    {
        await SendStepAsync(botClient, message, "pra pra", 200, cancellationToken);
        await SendStepAsync(botClient, message, "pra", 100, cancellationToken);
        await SendStepAsync(botClient, message, "pra", 100, cancellationToken);
        await SendStepAsync(botClient, message, "pra pra pra pra pra", 400, cancellationToken);
        await SendStepAsync(botClient, message, "POOOOOWW", 0, cancellationToken);
    }

    private static async Task SendStepAsync(ITelegramBotClient botClient, Message message, string text,
        int delayMilliseconds, CancellationToken cancellationToken)
    {
        _ = await botClient.SendMessage(message.Chat, text, cancellationToken: cancellationToken);
        if (delayMilliseconds > 0)
        {
            await Task.Delay(delayMilliseconds, cancellationToken);
        }
    }

    private bool IsSupportedWebsite(Uri uri)
    {
        return _supportedWebSites.Any(configuredSite => MatchesWebsite(uri, configuredSite));
    }

    private static bool MatchesWebsite(Uri uri, string configuredSite)
    {
        configuredSite = configuredSite.Trim();
        int pathStart = configuredSite.IndexOf('/');
        string configuredHost = pathStart < 0 ? configuredSite : configuredSite[..pathStart];

        bool hostMatches = uri.Host.Equals(configuredHost, StringComparison.OrdinalIgnoreCase) ||
                           uri.Host.EndsWith($".{configuredHost}", StringComparison.OrdinalIgnoreCase);
        if (!hostMatches || pathStart < 0)
        {
            return hostMatches;
        }

        string configuredPath = $"/{configuredSite[(pathStart + 1)..].Trim('/')}";
        return uri.AbsolutePath.Equals(configuredPath, StringComparison.OrdinalIgnoreCase) ||
               uri.AbsolutePath.StartsWith($"{configuredPath}/", StringComparison.OrdinalIgnoreCase);
    }

    [GeneratedRegex(@"https?://[^\s<>]+", RegexOptions.IgnoreCase, "en-GB")]
    private static partial Regex UrlRegex();
}
