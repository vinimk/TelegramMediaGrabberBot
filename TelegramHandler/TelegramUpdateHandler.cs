using System.Text.RegularExpressions;
using Telegram.Bot;
using Telegram.Bot.Exceptions;
using Telegram.Bot.Polling;
using Telegram.Bot.Types;
using TelegramMediaGrabberBot.Config;
using TelegramMediaGrabberBot.Scrapers;

namespace TelegramMediaGrabberBot.TelegramHandler;

public partial class TelegramUpdateHandler : IUpdateHandler
{
    private readonly ILogger<TelegramUpdateHandler> _logger;
    private readonly Scraper _scraper;
    private readonly IReadOnlyList<string> _supportedWebSites;

    public TelegramUpdateHandler(ILogger<TelegramUpdateHandler> logger, AppSettings appSettings,
        IHttpClientFactory httpClientFactory)
    {
        ArgumentNullException.ThrowIfNull(appSettings);
        _logger = logger;
        _scraper = new Scraper(httpClientFactory, appSettings);
        _supportedWebSites = appSettings.SupportedWebSites ?? [];
    }

    public Task HandleUpdateAsync(ITelegramBotClient botClient, Update update, CancellationToken cancellationToken)
    {
        return update.Message is { } message
            ? HandleMessageAsync(botClient, message, cancellationToken)
            : Task.CompletedTask;
    }

    public async Task HandlePollingErrorAsync(ITelegramBotClient botClient, Exception exception,
        CancellationToken cancellationToken)
    {
        string errorMessage = exception switch
        {
            ApiRequestException apiException =>
                $"Telegram API Error:\n[{apiException.ErrorCode}]\n{apiException.Message}",
            _ => exception.ToString()
        };

        _logger.LogInformation("Telegram polling error: {ErrorMessage}", errorMessage);

        if (exception is RequestException)
        {
            await Task.Delay(TimeSpan.FromSeconds(2), cancellationToken);
        }
    }

    public Task HandleErrorAsync(ITelegramBotClient botClient, Exception exception, HandleErrorSource source,
        CancellationToken cancellationToken)
    {
        _logger.LogError(exception, "Telegram update handling failed from {Source}", source);
        return Task.CompletedTask;
    }

    private async Task HandleMessageAsync(ITelegramBotClient botClient, Message message,
        CancellationToken cancellationToken)
    {
        try
        {
            if (message.Text is not { } text)
            {
                return;
            }

            await HandleAcendeCommandAsync(botClient, message, text, cancellationToken);

            foreach (Match match in UrlRegex().Matches(text))
            {
                string url = match.Value.TrimEnd('.', ',', '!', '?', ')', ']', '}');
                if (!Uri.TryCreate(url, UriKind.Absolute, out Uri? uri) || !IsSupportedWebsite(uri))
                {
                    continue;
                }

                await TelegramMessageProcessor.ProcessMessage(
                    _scraper, uri, message, botClient, _logger, cancellationToken);
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            _logger.LogError(exception, "Failed to process message {Message} in chat {ChatName}",
                message.Text, message.Chat.Title + message.Chat.Username);
        }
    }

    private static async Task HandleAcendeCommandAsync(ITelegramBotClient botClient, Message message,
        string text, CancellationToken cancellationToken)
    {
        if (text.Split('@', 2)[0] != "/acende")
        {
            return;
        }

        await SendRojaoAsync(botClient, message, cancellationToken);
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
