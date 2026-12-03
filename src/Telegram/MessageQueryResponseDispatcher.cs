using InXeLaTeXbot.Infrastructure;
using InXeLaTeXbot.Resources;
using InXeLaTeXbot.TeX;

using Telegram.Bot;
using Telegram.Bot.Exceptions;
using Telegram.Bot.Types;

namespace InXeLaTeXbot.Telegram;

/// <summary>
/// Handles direct messages: renders the expression and replies with a PDF and a preview image.
/// </summary>
public sealed class MessageQueryResponseDispatcher : IMessageQueryResponseDispatcher {
    private static readonly LoggingServer logger = LoggingServer.GetInstance();

    private readonly ITelegramBotClient _bot;
    private readonly ITeXConverter _texConverter;
    private readonly IResourceManager _resourceManager;
    private readonly UserRequestQueue _requestQueue;

    public MessageQueryResponseDispatcher(
        ITelegramBotClient bot,
        ITeXConverter texConverter,
        IResourceManager resourceManager,
        UserRequestQueue? requestQueue = null) {
        _bot = bot;
        _texConverter = texConverter;
        _resourceManager = resourceManager;
        _requestQueue = requestQueue ?? new UserRequestQueue(
            TimeSpan.Zero,
            new SemaphoreSlim(Math.Max(1, Environment.ProcessorCount)),
            latestOnly: false);
    }

    public void DispatchMessageQueryResponse(Message message, CancellationToken cancellationToken = default) {
        logger.Debug("Received message: " + message.Text
                     + ", id: " + message.MessageId
                     + ", from: " + message.Chat.Id);

        _requestQueue.Enqueue(
            message.From!.Id,
            token => this.RespondToMessageQuery(message, token),
            cancellationToken);
    }

    public async Task RespondToMessageQuery(Message message, CancellationToken cancellationToken = default) {
        Int64 senderId = message.From!.Id;
        Int64 chatId = message.Chat.Id;
        Int32 messageId = message.MessageId;
        String expression = message.Text ?? String.Empty;

        String? errorMessage = null;
        try {
            (MemoryStream imageStream, MemoryStream? pdfStream) = _texConverter.ConvertExpression(
                expression,
                senderId,
                messageId.ToString() + senderId.ToString(),
                returnPdf: true,
                cancellationToken: cancellationToken);
            using (imageStream)
            using (pdfStream) {
                await TelegramRetry.ExecuteAsync(
                    token => {
                        pdfStream!.Position = 0;
                        return _bot.SendDocument(
                            chatId: chatId,
                            document: new InputFileStream(pdfStream, "expression.pdf"),
                            cancellationToken: token);
                    },
                    cancellationToken: cancellationToken);
                await TelegramRetry.ExecuteAsync(
                    token => {
                        imageStream.Position = 0;
                        return _bot.SendPhoto(
                            chatId: chatId,
                            photo: new InputFileStream(imageStream),
                            cancellationToken: token);
                    },
                    cancellationToken: cancellationToken);
            }
        } catch (ValueException err) {
            errorMessage = this.GetWrongSyntaxResult(expression, err.Message);
        } catch (OperationCanceledException) {
            logger.Debug($"Cancelled message from {senderId}, expression: {expression}");
        } catch (RequestException err) {
            errorMessage = _resourceManager.GetString("telegram_error") + err.Message;
            logger.Warn(errorMessage);
        } catch (Exception err) {
            logger.Warn("Uncaught exception: " + err.Message);
        } finally {
            if (errorMessage is not null) {
                await TelegramRetry.ExecuteAsync(
                    token => _bot.SendMessage(
                        chatId: chatId,
                        text: errorMessage,
                        cancellationToken: token),
                    cancellationToken: cancellationToken);
            }

            logger.Debug($"Answered to message from {senderId}, chatId {chatId}, expression: {expression}");
        }
    }

    public String GetWrongSyntaxResult(String message, String texError) {
        logger.Debug("Wrong syntax in the message");
        String errorMessage = _resourceManager.GetString("tex_syntax_error");
        return errorMessage + "\n" + texError;
    }
}
