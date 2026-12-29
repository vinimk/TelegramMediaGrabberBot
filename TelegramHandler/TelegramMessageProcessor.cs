using Telegram.Bot;
using Telegram.Bot.Types;
using Telegram.Bot.Types.Enums;
using TelegramMediaGrabberBot.DataStructures;
using TelegramMediaGrabberBot.DataStructures.Medias;
using TelegramMediaGrabberBot.Scrapers;
using TelegramMediaGrabberBot.Utils;

namespace TelegramMediaGrabberBot.TelegramHandler;

public static class TelegramMessageProcessor
{
    private const long MaximumMediaSize = 50 * 1024 * 1024;

    public static async Task ProcessMessage(Scraper scraper, Uri uri, Message message, ITelegramBotClient botClient,
        ILogger<TelegramUpdateHandler> logger, CancellationToken cancellationToken, bool forceDownload = false)
    {
        int? threadId = GetThreadId(message);
        List<IAlbumInputMedia> albumMedia = [];

        try
        {
            await botClient.SendChatAction(
                message.Chat,
                messageThreadId: threadId,
                action: ChatAction.Typing,
                cancellationToken: cancellationToken);

            using ScrapedData? scrapedData = await scraper.GetScrapedDataFromUrlAsync(uri, forceDownload);
            if (scrapedData is null)
            {
                throw new InvalidOperationException($"No scraped content was found for {uri}.");
            }

            bool isSpoiler = message.Entities?.Any(entity =>
                entity.Type == MessageEntityType.Spoiler) == true;

            switch (scrapedData.Content)
            {
                case MediaContent mediaContent:
                    await SendMediaAsync(
                        scrapedData,
                        mediaContent,
                        uri,
                        isSpoiler,
                        message,
                        threadId,
                        scraper,
                        botClient,
                        logger,
                        cancellationToken,
                        forceDownload,
                        albumMedia);
                    break;

                case TextContent:
                    await SendTextAsync(scrapedData, isSpoiler, message, threadId, botClient, cancellationToken);
                    break;
            }
        }
        catch (Exception exception) when (
            exception is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
        {
            logger.LogError(exception,
                "Failed to process source {SourceHost} for Telegram message {MessageId} in chat {ChatId} (thread {ThreadId})",
                uri.Host, message.MessageId, message.Chat.Id, threadId);
        }
        finally
        {
            DisposeAlbumStreams(albumMedia);
        }
    }

    private static int? GetThreadId(Message message)
    {
        return message.IsTopicMessage && message.MessageThreadId is > 0
            ? message.MessageThreadId
            : null;
    }

    private static async Task SendTextAsync(ScrapedData data, bool isSpoiler, Message message, int? threadId,
        ITelegramBotClient botClient, CancellationToken cancellationToken)
    {
        _ = await botClient.SendMessage(
            message.Chat,
            messageThreadId: threadId,
            text: data.GetTelegramFormattedText(isSpoiler),
            parseMode: ParseMode.Html,
            cancellationToken: cancellationToken);
    }

    private static async Task SendMediaAsync(ScrapedData data, MediaContent mediaContent, Uri sourceUri,
        bool isSpoiler, Message message, int? threadId, Scraper scraper, ITelegramBotClient botClient,
        ILogger<TelegramUpdateHandler> logger, CancellationToken cancellationToken, bool forceDownload,
        List<IAlbumInputMedia> albumMedia)
    {
        if (mediaContent.Items.Count == 0)
        {
            throw new InvalidOperationException("The scraper returned media data without media items.");
        }

        try
        {
            await AddMediaToAlbumAsync(
                data,
                mediaContent,
                isSpoiler,
                message,
                threadId,
                botClient,
                albumMedia,
                cancellationToken);
            _ = await botClient.SendMediaGroup(
                message.Chat,
                messageThreadId: threadId,
                media: albumMedia,
                cancellationToken: cancellationToken);
        }
        catch (Exception exception) when (
            exception is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
        {
            logger.LogWarning(exception,
                "Telegram could not fetch media from {SourceHost}; retrying with streamed downloads",
                sourceUri.Host);

            albumMedia.Clear();

            try
            {
                await AddDownloadedMediaToAlbumAsync(data, mediaContent, isSpoiler, cancellationToken, albumMedia);
                _ = await botClient.SendMediaGroup(
                    message.Chat,
                    messageThreadId: threadId,
                    media: albumMedia,
                    cancellationToken: cancellationToken);
            }
            catch (Exception retryException) when (
                retryException is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
            {
                logger.LogWarning(retryException,
                    "Streamed media upload failed for {SourceHost}; trying force-download extraction",
                    sourceUri.Host);

                if (!forceDownload)
                {
                    await ProcessMessage(
                        scraper,
                        sourceUri,
                        message,
                        botClient,
                        logger,
                        cancellationToken,
                        forceDownload: true);
                }
                else
                {
                    logger.LogError(retryException,
                        "All media delivery attempts failed for {SourceHost} and Telegram message {MessageId} in chat {ChatId}",
                        sourceUri.Host, message.MessageId, message.Chat.Id);
                }
            }
        }
    }

    private static async Task AddMediaToAlbumAsync(ScrapedData data, MediaContent mediaContent,
        bool isSpoiler, Message message, int? threadId, ITelegramBotClient botClient,
        List<IAlbumInputMedia> albumMedia, CancellationToken cancellationToken)
    {
        for (int index = 0; index < mediaContent.Items.Count; index++)
        {
            Media media = mediaContent.Items[index];
            ChatAction chatAction = media.Type == MediaType.Video
                ? ChatAction.UploadVideo
                : ChatAction.UploadPhoto;

            await botClient.SendChatAction(
                message.Chat,
                messageThreadId: threadId,
                action: chatAction,
                cancellationToken: cancellationToken);

            IAlbumInputMedia inputMedia = CreateAlbumMedia(media, data, isSpoiler, index == 0);
            albumMedia.Add(inputMedia);
        }
    }

    private static IAlbumInputMedia CreateAlbumMedia(Media media, ScrapedData data, bool isSpoiler,
        bool includeCaption)
    {
        InputFile inputFile = media.Uri is not null
            ? InputFile.FromUri(media.Uri)
            : media.Stream is { CanSeek: true } stream && stream.Length <= MaximumMediaSize
                ? (InputFile)InputFile.FromStream(stream, Guid.NewGuid().ToString())
                : throw new InvalidOperationException(
                "Media must have a URI or a seekable stream within Telegram's 50 MB limit.");
        string? caption = includeCaption
            ? data.GetTelegramFormattedText(isSpoiler, isCaption: true)
            : null;

        return media.Type == MediaType.Video
            ? new InputMediaVideo(inputFile)
            {
                HasSpoiler = isSpoiler,
                Caption = caption,
                ParseMode = ParseMode.Html
            }
            : new InputMediaPhoto(inputFile)
            {
                HasSpoiler = isSpoiler,
                Caption = caption,
                ParseMode = ParseMode.Html
            };
    }

    private static async Task AddDownloadedMediaToAlbumAsync(ScrapedData data, MediaContent mediaContent,
        bool isSpoiler, CancellationToken cancellationToken, List<IAlbumInputMedia> albumMedia)
    {
        for (int index = 0; index < mediaContent.Items.Count; index++)
        {
            Media media = mediaContent.Items[index];
            if (media.Uri is not { } mediaUri)
            {
                throw new InvalidOperationException("Cannot retry a media upload without a source URI.");
            }

            Stream stream = await HttpUtils.GetStreamFromUrlAsync(mediaUri, cancellationToken);
            InputFileStream inputFile = InputFile.FromStream(stream, Guid.NewGuid().ToString());
            string? caption = index == 0
                ? data.GetTelegramFormattedText(isSpoiler, isCaption: true)
                : null;

            IAlbumInputMedia inputMedia = media.Type == MediaType.Video
                ? new InputMediaVideo(inputFile)
                {
                    HasSpoiler = isSpoiler,
                    Caption = caption,
                    ParseMode = ParseMode.Html
                }
                : new InputMediaPhoto(inputFile)
                {
                    HasSpoiler = isSpoiler,
                    Caption = caption,
                    ParseMode = ParseMode.Html
                };

            albumMedia.Add(inputMedia);
        }
    }

    private static void DisposeAlbumStreams(IEnumerable<IAlbumInputMedia> albumMedia)
    {
        foreach (InputFileStream file in albumMedia
                     .OfType<InputMedia>()
                     .Select(media => media.Media)
                     .OfType<InputFileStream>())
        {
            file.Content.Dispose();
        }
    }
}
