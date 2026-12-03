using System.Text;
using System.Text.RegularExpressions;

using InXeLaTeXbot.Data;
using InXeLaTeXbot.Infrastructure;
using InXeLaTeXbot.Resources;
using InXeLaTeXbot.TeX;

using Telegram.Bot;
using Telegram.Bot.Exceptions;
using Telegram.Bot.Types;
using Telegram.Bot.Types.Enums;
using Telegram.Bot.Types.InlineQueryResults;

namespace InXeLaTeXbot.Telegram;

/// <summary>
/// Handles inline queries: renders the expression, uploads the image to the dev-null chat
/// and answers with a cached photo. Obsolete queries are dropped when a newer query arrives.
/// </summary>
public sealed partial class InlineQueryResponseDispatcher : IInlineQueryResponseDispatcher {
    private static readonly LoggingServer logger = LoggingServer.GetInstance();

    private readonly ITelegramBotClient _bot;
    private readonly ITeXConverter _texConverter;
    private readonly IResourceManager _resourceManager;
    private readonly IUserOptionsManager _userOptionsManager;
    private readonly Int64 _devnullChatId;
    private readonly UserRequestQueue _requestQueue;

    public InlineQueryResponseDispatcher(
        ITelegramBotClient bot,
        ITeXConverter texConverter,
        IResourceManager resourceManager,
        IUserOptionsManager userOptionsManager,
        Int64 devnullChatId,
        UserRequestQueue? requestQueue = null) {
        _bot = bot;
        _texConverter = texConverter;
        _resourceManager = resourceManager;
        _userOptionsManager = userOptionsManager;
        _devnullChatId = devnullChatId;
        _requestQueue = requestQueue ?? new UserRequestQueue(
            TimeSpan.FromMilliseconds(400),
            new SemaphoreSlim(Math.Max(1, Environment.ProcessorCount)),
            latestOnly: true);
    }

    public void DispatchInlineQueryResponse(InlineQuery inlineQuery, CancellationToken cancellationToken = default) {
        logger.Debug("Received inline query: " + inlineQuery.Query
                     + ", id: " + inlineQuery.Id
                     + ", from user: " + inlineQuery.From!.Id);

        _requestQueue.Enqueue(
            inlineQuery.From.Id,
            token => this.RespondToInlineQuery(inlineQuery, token),
            cancellationToken);
    }

    public async Task RespondToInlineQuery(InlineQuery inlineQuery, CancellationToken cancellationToken = default) {
        Int64 senderId = inlineQuery.From!.Id;
        String queryId = inlineQuery.Id;
        String expression = inlineQuery.Query ?? String.Empty;

        expression = this.ProcessMultilineComments(senderId, expression);

        String caption = this.GenerateCaption(senderId, expression);

        InlineQueryResult? result = null;
        try {
            (MemoryStream expressionPngFileStream, _) = _texConverter.ConvertExpression(
                expression,
                senderId,
                queryId + "_" + senderId,
                cancellationToken: cancellationToken);
            using (expressionPngFileStream) {
                result = await this.UploadImage(
                    expressionPngFileStream,
                    expression,
                    caption,
                    _userOptionsManager.GetCodeInCaptionOption(senderId),
                    cancellationToken);
            }
        } catch (ValueException err) {
            result = this.GetWrongSyntaxResult(expression, err.Message);
        } catch (OperationCanceledException) {
            logger.Debug($"Cancelled inline query from {senderId}, expression: {expression}");
        } catch (RequestException err) {
            String errorMessage = _resourceManager.GetString("telegram_error") + err.Message;
            logger.Warn(errorMessage);
            result = new InlineQueryResultArticle("0", errorMessage, new InputTextMessageContent(expression));
        } finally {
            // A null result means the expression was not rendered (cancelled by a newer
            // query or the bot is stopping). Answering would send an invalid result.
            if (result is not null) {
                await TelegramRetry.ExecuteAsync<Boolean>(
                    async token => {
                        await _bot.AnswerInlineQuery(
                            queryId,
                            results: [result],
                            cacheTime: 0,
                            cancellationToken: token);
                        return true;
                    },
                    cancellationToken: cancellationToken);
                logger.Debug($"Answered to inline query from {senderId}, expression: {expression}");
            }
        }
    }

    public InlineQueryResult GetWrongSyntaxResult(String query, String texError) {
        String errorMessage;
        if (query.Length >= 250) {
            logger.Debug("Query may be too long");
            errorMessage = _resourceManager.GetString("inline_query_too_long");
        } else {
            logger.Debug("Wrong syntax in the query");
            errorMessage = _resourceManager.GetString("tex_syntax_error");
        }

        return new InlineQueryResultArticle("0", errorMessage, new InputTextMessageContent(query)) {
            Description = texError,
        };
    }

    public async Task<InlineQueryResult> UploadImage(
        Stream image,
        String expression,
        String caption,
        Boolean codeInCaption,
        CancellationToken cancellationToken = default) {
        try {
            Message uploadedMessage = await TelegramRetry.ExecuteAsync(
                token => {
                    if (image.CanSeek) {
                        image.Position = 0;
                    }

                    return _bot.SendPhoto(
                        chatId: _devnullChatId,
                        photo: new InputFileStream(image),
                        cancellationToken: token);
                },
                maxAttempts: 3,
                cancellationToken: cancellationToken);
            String latexPictureId = uploadedMessage.Photo![0].FileId;
            logger.Debug($"Image successfully uploaded for {expression}");

            return new InlineQueryResultCachedPhoto("0", latexPictureId) {
                Caption = caption,
                ParseMode = codeInCaption ? ParseMode.None : ParseMode.Markdown,
            };
        } catch (RequestException err) {
            String errorMessage = _resourceManager.GetString("telegram_error") + err.Message;
            logger.Warn(errorMessage);
            return new InlineQueryResultArticle("0", errorMessage, new InputTextMessageContent(expression));
        }
    }

    public String ProcessMultilineComments(Int64 senderId, String expression) {
        if (_userOptionsManager.GetCodeInCaptionOption(senderId) is true) {
            return expression;
        }

        expression = BotCommentsBeginRegex().Replace(expression, @"\iffalse inlatexbot");

        return BotCommentsEndRegex().Replace(expression, @"inlatexbot \fi");
    }

    public String GenerateCaption(Int64 senderId, String expression) {
        if (_userOptionsManager.GetCodeInCaptionOption(senderId) is true) {
            // no comments, return everything (max 4000 symbols)
            return expression[..Math.Min(4000, expression.Length)];
        }

        // searching for comments, which are then only included
        const String regex = @"^%( *\S+.*?)$|\\iffalse inlatexbot\n(.+?)inlatexbot \\fi";

        MatchCollection groups = TexCommentsBlockRegex().Matches(expression);

        if (groups.Count == 0) {
            return String.Empty;
        }

        StringBuilder caption = new();
        foreach (Match group in groups) {
            caption.Append(group.Groups[1].Value);
            caption.Append(group.Groups[2].Value);
            caption.Append('\n');
        }

        return caption.ToString()[..^1];
    }

    [GeneratedRegex(@"^%\*", RegexOptions.Multiline)]
    private static partial Regex BotCommentsBeginRegex();
    [GeneratedRegex(@"\*%", RegexOptions.Multiline)]
    private static partial Regex BotCommentsEndRegex();
    [GeneratedRegex(@"^%( *\S+.*?)$|\\iffalse inlatexbot\n(.+?)inlatexbot \\fi", RegexOptions.Multiline | RegexOptions.Singleline)]
    private static partial Regex TexCommentsBlockRegex();
}
