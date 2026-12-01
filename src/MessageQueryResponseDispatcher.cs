using Telegram.Bot;
using Telegram.Bot.Exceptions;
using Telegram.Bot.Types;

namespace InXeLaTeXbot;

/// <summary>
/// Handles direct messages: renders the expression and replies with a PDF and a preview image.
/// </summary>
public sealed class MessageQueryResponseDispatcher : IMessageQueryResponseDispatcher {
    private static readonly LoggingServer logger = LoggingServer.GetInstance();

    private readonly ITelegramBotClient _bot;
    private readonly ILatexConverter _latexConverter;
    private readonly IResourceManager _resourceManager;

    public MessageQueryResponseDispatcher(
        ITelegramBotClient bot,
        ILatexConverter latexConverter,
        IResourceManager resourceManager) {
        _bot = bot;
        _latexConverter = latexConverter;
        _resourceManager = resourceManager;
    }

    public void DispatchMessageQueryResponse(Message message) {
        logger.Debug("Received message: " + message.Text
                     + ", id: " + message.MessageId
                     + ", from: " + message.Chat.Id);

        _ = Task.Run(() => RespondToMessageQuery(message));
    }

    public async Task RespondToMessageQuery(Message message) {
        Int64 senderId = message.From!.Id;
        Int64 chatId = message.Chat.Id;
        Int32 messageId = message.MessageId;
        String expression = message.Text ?? String.Empty;

        String? errorMessage = null;
        try {
            (MemoryStream imageStream, MemoryStream? pdfStream) = _latexConverter.ConvertExpression(
                expression,
                senderId,
                messageId.ToString() + senderId.ToString(),
                returnPdf: true);
            await _bot.SendDocument(chatId: chatId, document: new InputFileStream(pdfStream!, "expression.pdf"));
            await _bot.SendPhoto(chatId: chatId, photo: new InputFileStream(imageStream));
        } catch (ValueException err) {
            errorMessage = GetWrongSyntaxResult(expression, err.Message);
        } catch (RequestException err) {
            errorMessage = _resourceManager.GetString("telegram_error") + err.Message;
            logger.Warn(errorMessage);
        } catch (Exception err) {
            logger.Warn("Uncaught exception: " + err.Message);
        } finally {
            if (errorMessage is not null) {
                await _bot.SendMessage(chatId: chatId, text: errorMessage);
            }

            logger.Debug($"Answered to message from {senderId}, chatId {chatId}, expression: {expression}");
        }
    }

    public String GetWrongSyntaxResult(String message, String latexError) {
        logger.Debug("Wrong syntax in the message");
        String errorMessage = _resourceManager.GetString("latex_syntax_error");
        return errorMessage + "\n" + latexError;
    }
}
