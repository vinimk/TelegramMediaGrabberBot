using CommunityToolkit.Diagnostics;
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
    public Task HandleErrorAsync(ITelegramBotClient botClient, Exception exception, HandleErrorSource source,
        CancellationToken cancellationToken)
    {
        _logger.LogError(exception, "Telegram update handling failed from {Source}", source);
        return Task.CompletedTask;
    }

    private async Task BotOnMessageReceived(ITelegramBotClient botClient, Message message,
        CancellationToken cancellationToken)
    {
        try
        {
            if (message.Text is not { } messageText)
            {
                return;
            }

            if (messageText.Contains('@'))
            {
                string command = messageText.Split('@', 2)[0];
                if (command == "/acende")
                {
                    await SendRojao(botClient, message, cancellationToken);
                }
            }

            foreach (Match match in LinkParser.Matches(messageText))
            {
                string url = match.Value.TrimEnd('.', ',', '!', '?', ')', ']', '}');
                if (!Uri.TryCreate(url, UriKind.Absolute, out Uri? uri) || !IsSupportedWebsite(uri))
                {
                    continue;
                }

                await TelegramMessageProcessor.ProcessMessage(_scraper, uri, message, botClient, _logger,
                    cancellationToken);
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "{Message} {ChatName}", message.Text, message.Chat.Title + message.Chat.Username);
        }
    }

    private static async Task SendRojao(ITelegramBotClient botClient, Message message,
        CancellationToken cancellationToken)
    {
        _ = await botClient.SendMessage(message.Chat, "pra pra", cancellationToken: cancellationToken);
        await Task.Delay(200, cancellationToken);
        _ = await botClient.SendMessage(message.Chat, "pra", cancellationToken: cancellationToken);
        await Task.Delay(100, cancellationToken);
        _ = await botClient.SendMessage(message.Chat, "pra", cancellationToken: cancellationToken);
        await Task.Delay(100, cancellationToken);
        _ = await botClient.SendMessage(message.Chat, "pra pra pra pra pra", cancellationToken: cancellationToken);
        await Task.Delay(400, cancellationToken);
        _ = await botClient.SendMessage(message.Chat, "POOOOOWW", cancellationToken: cancellationToken);
    }

    #region variables

    private readonly ILogger<TelegramUpdateHandler> _logger;
    private readonly Scraper _scraper;

    private static readonly Regex LinkParser = UrlRegex();
    private readonly List<string> _supportedWebSites;

    private bool IsSupportedWebsite(Uri uri) => _supportedWebSites.Any(site =>
    {
        string configuredSite = site.Trim();
        int pathStart = configuredSite.IndexOf('/');
        string configuredHost = pathStart < 0 ? configuredSite : configuredSite[..pathStart];
        bool hostMatches = uri.Host.Equals(configuredHost, StringComparison.OrdinalIgnoreCase) ||
                           uri.Host.EndsWith($".{configuredHost}", StringComparison.OrdinalIgnoreCase);
        if (!hostMatches)
        {
            return false;
        }

        if (pathStart < 0)
        {
            return true;
        }

        string configuredPath = $"/{configuredSite[(pathStart + 1)..].Trim('/')}";
        return uri.AbsolutePath.Equals(configuredPath, StringComparison.OrdinalIgnoreCase) ||
               uri.AbsolutePath.StartsWith($"{configuredPath}/", StringComparison.OrdinalIgnoreCase);
    });

    #endregion

    #region Construtors and handlers

    public TelegramUpdateHandler(ITelegramBotClient botClient, ILogger<TelegramUpdateHandler> logger,
        AppSettings appSettings, IHttpClientFactory httpClientFactory)
    {
        Guard.IsNotNull(appSettings);
        Guard.IsNotNull(appSettings.SupportedWebSites);
        _logger = logger;
        _scraper = new Scraper(httpClientFactory, appSettings);
        _supportedWebSites = appSettings.SupportedWebSites;
    }

    public Task HandleUpdateAsync(ITelegramBotClient botClient, Update update, CancellationToken cancellationToken)
    {
        return update.Message is { } message
            ? BotOnMessageReceived(botClient, message, cancellationToken)
            : Task.CompletedTask;
    }


    public async Task HandlePollingErrorAsync(ITelegramBotClient botClient, Exception exception,
        CancellationToken cancellationToken)
    {
        string errorMessage = exception switch
        {
            ApiRequestException apiRequestException =>
                $"Telegram API Error:\n[{apiRequestException.ErrorCode}]\n{apiRequestException.Message}",
            _ => exception.ToString()
        };

        _logger.LogInformation("HandleError: {ErrorMessage}", errorMessage);

        // Cooldown in case of network connection error
        if (exception is RequestException)
        {
            await Task.Delay(TimeSpan.FromSeconds(2), cancellationToken);
        }
    }

    [GeneratedRegex(@"https?://[^\s<>]+", RegexOptions.IgnoreCase, "en-GB")]
    private static partial Regex UrlRegex();

    #endregion
}