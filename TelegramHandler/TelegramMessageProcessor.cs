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
        List<IAlbumInputMedia> albumMedia = [];
        try
        {
            int? messageThreadId = message.IsTopicMessage &&
                                  message.MessageThreadId is not null and > 0
                ? message.MessageThreadId
                : null;

            await botClient.SendChatAction(message.Chat, messageThreadId: messageThreadId, action: ChatAction.Typing,
                cancellationToken: cancellationToken);

            using ScrapedData? data = await scraper.GetScrapedDataFromUrlAsync(uri, forceDownload);

            if (data != null)
            {
                bool isSpoiler = message.Entities != null &&
                                message.Entities.Any(x => x.Type == MessageEntityType.Spoiler);

                switch (data.Type)
                {
                    case ScrapedDataType.Media:
                        try
                        {
                            if (data.Medias.Count != 0)
                            {
                                foreach (Media media in data.Medias)
                                {
                                    ChatAction chatAction = media.Type == MediaType.Video
                                        ? ChatAction.UploadVideo
                                        : ChatAction.UploadPhoto;

                                    await botClient.SendChatAction(message.Chat, messageThreadId: messageThreadId,
                                        action: chatAction, cancellationToken: cancellationToken);

                                    InputFile inputFile;
                                    if (media.Uri != null)
                                    {
                                        inputFile = InputFile.FromUri(media.Uri);
                                    }
                                    else if (media.Stream is { CanSeek: true } stream &&
                                             stream.Length <= MaximumMediaSize)
                                    {
                                        inputFile = InputFile.FromStream(stream, Guid.NewGuid().ToString());
                                    }
                                    else
                                    {
                                        throw new InvalidOperationException(
                                            "Media must have a URI or a seekable stream within Telegram's 50 MB limit.");
                                    }

                                    IAlbumInputMedia inputMedia = media.Type == MediaType.Video
                                        ? new InputMediaVideo(inputFile) { HasSpoiler = isSpoiler }
                                        : new InputMediaPhoto(inputFile) { HasSpoiler = isSpoiler };

                                    //workarround for showing the caption below the album, only add it to the first message.
                                    if (media == data.Medias.First())
                                    {
                                        ((InputMedia)inputMedia).Caption =
                                            data.GetTelegramFormattedText(isSpoiler, true);
                                        ((InputMedia)inputMedia).ParseMode = ParseMode.Html;
                                    }

                                    albumMedia.Add(inputMedia);
                                }

                                try
                                {
                                    _ = await botClient.SendMediaGroup(message.Chat, messageThreadId: messageThreadId,
                                        media: albumMedia, cancellationToken: cancellationToken);
                                }
                                catch (Exception ex) when (ex is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
                                {
                                    //workarround for telegram failing to download media directly
                                    logger.LogInformation(
                                        "Telegram download fail, trying direct download of media before sending to telegram url:{url}",
                                        uri);

                                    albumMedia = [];

                                    foreach (Media media in data.Medias)
                                    {
                                        if (media.Uri is not { } mediaUri)
                                        {
                                            throw new InvalidOperationException(
                                                "Cannot retry a media upload without a source URI.");
                                        }

                                        Stream stream = await HttpUtils.GetStreamFromUrlAsync(mediaUri, cancellationToken);
                                        InputFileStream inputFile = InputFile.FromStream(stream, Guid.NewGuid().ToString());

                                        if (media.Type == MediaType.Video)
                                        {
                                            InputMediaVideo inputMedia = new(inputFile)
                                            {
                                                HasSpoiler = isSpoiler,
                                                Caption = data.GetTelegramFormattedText(isSpoiler, true),
                                                ParseMode = ParseMode.Html
                                            };
                                            albumMedia.Add(inputMedia);
                                        }
                                        else if (media.Type == MediaType.Image)
                                        {
                                            InputMediaPhoto inputMedia = new(inputFile)
                                            {
                                                HasSpoiler = isSpoiler,
                                                Caption = data.GetTelegramFormattedText(isSpoiler, true),
                                                ParseMode = ParseMode.Html
                                            };
                                            albumMedia.Add(inputMedia);
                                        }
                                    }

                                    _ = await botClient.SendMediaGroup(message.Chat, messageThreadId: messageThreadId,
                                        media: albumMedia, cancellationToken: cancellationToken);
                                }
                            }
                            else
                            {
                                throw new InvalidOperationException("The scraper returned media data without media items.");
                            }
                        }
                        catch (Exception ex) when (ex is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
                        {
                            logger.LogInformation(ex, "{uri} error, trying forceDownload", uri.AbsoluteUri);

                            if (!forceDownload)
                            {
                                await ProcessMessage(scraper, uri, message, botClient, logger, cancellationToken, true);
                            }
                        }

                        break;
                    case ScrapedDataType.Text:
                        _ = await botClient.SendMessage(message.Chat, messageThreadId: messageThreadId,
                            text: data.GetTelegramFormattedText(isSpoiler), parseMode: ParseMode.Html,
                            cancellationToken: cancellationToken);
                        break;
                }
            }
            else
            {
                throw new InvalidOperationException($"No scraped content was found for {uri}.");
            }
        }
        catch (Exception ex) when (ex is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
        {
            logger.LogError(ex, "Failed for {Message} for chat {chatName}, {threadId}", message.Text,
                message.Chat.Title + message.Chat.Username, message.MessageThreadId);
        }
        finally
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
}