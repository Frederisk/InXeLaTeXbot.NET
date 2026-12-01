using System.Collections.Concurrent;
using System.Text;
using System.Text.RegularExpressions;

using Telegram.Bot;
using Telegram.Bot.Exceptions;
using Telegram.Bot.Types;
using Telegram.Bot.Types.Enums;
using Telegram.Bot.Types.InlineQueryResults;

namespace InXeLaTeXbot;

/// <summary>
/// Handles inline queries: renders the expression, uploads the image to the dev-null chat
/// and answers with a cached photo. Obsolete queries are dropped when a newer query arrives.
/// </summary>
public sealed class InlineQueryResponseDispatcher : IInlineQueryResponseDispatcher {
    private static readonly LoggingServer logger = LoggingServer.GetInstance();

    private readonly ITelegramBotClient _bot;
    private readonly ILatexConverter _latexConverter;
    private readonly IResourceManager _resourceManager;
    private readonly IUserOptionsManager _userOptionsManager;
    private readonly Int64 _devnullChatId;
    private readonly ConcurrentDictionary<Int64, ManualResetEventSlim> _nextQueryArrivedEvents = new();

    public InlineQueryResponseDispatcher(
        ITelegramBotClient bot,
        ILatexConverter latexConverter,
        IResourceManager resourceManager,
        IUserOptionsManager userOptionsManager,
        Int64 devnullChatId) {
        _bot = bot;
        _latexConverter = latexConverter;
        _resourceManager = resourceManager;
        _userOptionsManager = userOptionsManager;
        _devnullChatId = devnullChatId;
    }

    public void DispatchInlineQueryResponse(InlineQuery inlineQuery) {
        logger.Debug("Received inline query: " + inlineQuery.Query
                     + ", id: " + inlineQuery.Id
                     + ", from user: " + inlineQuery.From!.Id);

        if (_nextQueryArrivedEvents.TryGetValue(inlineQuery.From.Id, out ManualResetEventSlim? previousEvent)) {
            previousEvent.Set();
        }

        ManualResetEventSlim nextQueryArrivedEvent = new(false);
        _nextQueryArrivedEvents[inlineQuery.From.Id] = nextQueryArrivedEvent;

        // Python spawned a Process and joined it on a thread; the C# port runs the same
        // work on the thread pool (decision confirmed with the user).
        _ = Task.Run(() => RespondToInlineQuery(inlineQuery, nextQueryArrivedEvent));
    }

    public async Task RespondToInlineQuery(InlineQuery inlineQuery, ManualResetEventSlim nextQueryArrivedEvent) {
        Int64 senderId = inlineQuery.From!.Id;
        String queryId = inlineQuery.Id;
        String expression = inlineQuery.Query ?? String.Empty;

        expression = ProcessMultilineComments(senderId, expression);

        String caption = GenerateCaption(senderId, expression);

        InlineQueryResult? result = null;
        try {
            (MemoryStream expressionPngFileStream, _) = _latexConverter.ConvertExpression(
                expression,
                senderId,
                queryId + "_" + senderId);
            if (!nextQueryArrivedEvent.IsSet) {
                result = await UploadImage(
                    expressionPngFileStream,
                    expression,
                    caption,
                    _userOptionsManager.GetCodeInCaptionOption(senderId));
            }
        } catch (ValueException err) {
            result = GetWrongSyntaxResult(expression, err.Message);
        } catch (RequestException err) {
            String errorMessage = _resourceManager.GetString("telegram_error") + err.Message;
            logger.Warn(errorMessage);
            result = new InlineQueryResultArticle("0", errorMessage, new InputTextMessageContent(expression));
        } finally {
            Boolean skippedForNewerQuery = SkipForNewerQuery(nextQueryArrivedEvent, senderId, expression);
            // A null result means the expression was not rendered (for example because the
            // query became obsolete). Answering would send an invalid result, so skip it.
            if (result is not null && !skippedForNewerQuery) {
                await _bot.AnswerInlineQuery(queryId, results: [result], cacheTime: 0);
                logger.Debug($"Answered to inline query from {senderId}, expression: {expression}");
            }
        }
    }

    public Boolean SkipForNewerQuery(ManualResetEventSlim nextQueryArrivedEvent, Int64 senderId, String expression) {
        if (nextQueryArrivedEvent.IsSet) {
            logger.Debug($"Skipped answering query from {senderId}, expression: {expression}; newer query arrived");
            return true;
        }

        return false;
    }

    public InlineQueryResult GetWrongSyntaxResult(String query, String latexError) {
        String errorMessage;
        if (query.Length >= 250) {
            logger.Debug("Query may be too long");
            errorMessage = _resourceManager.GetString("inline_query_too_long");
        } else {
            logger.Debug("Wrong syntax in the query");
            errorMessage = _resourceManager.GetString("latex_syntax_error");
        }

        return new InlineQueryResultArticle("0", errorMessage, new InputTextMessageContent(query)) {
            Description = latexError,
        };
    }

    public async Task<InlineQueryResult> UploadImage(Stream image, String expression, String caption, Boolean codeInCaption) {
        Int32 attempts = 0;
        String? errorMessage = null;

        while (attempts < 3) {
            try {
                if (image.CanSeek) {
                    image.Position = 0;
                }

                Message uploadedMessage = await _bot.SendPhoto(
                    chatId: _devnullChatId,
                    photo: new InputFileStream(image));
                String latexPictureId = uploadedMessage.Photo![0].FileId;
                logger.Debug($"Image successfully uploaded for {expression}");

                return new InlineQueryResultCachedPhoto("0", latexPictureId) {
                    Caption = caption,
                    ParseMode = codeInCaption ? ParseMode.None : ParseMode.Markdown,
                };
            } catch (RequestException err) {
                errorMessage = _resourceManager.GetString("telegram_error") + err.Message;
                logger.Warn(errorMessage);
                attempts++;
            }
        }

        return new InlineQueryResultArticle("0", errorMessage!, new InputTextMessageContent(expression));
    }

    public String ProcessMultilineComments(Int64 senderId, String expression) {
        if (_userOptionsManager.GetCodeInCaptionOption(senderId) is true) {
            return expression;
        }

        expression = Regex.Replace(expression, @"^%\*", @"\iffalse inlatexbot", RegexOptions.Multiline);

        return Regex.Replace(expression, @"\*%", @"inlatexbot \fi", RegexOptions.Multiline);
    }

    public String GenerateCaption(Int64 senderId, String expression) {
        if (_userOptionsManager.GetCodeInCaptionOption(senderId) is true) {
            // no comments, return everything (max 4000 symbols)
            return expression[..Math.Min(4000, expression.Length)];
        }

        // searching for comments, which are then only included
        const String regex = @"^%( *\S+.*?)$|\\iffalse inlatexbot\n(.+?)inlatexbot \\fi";

        MatchCollection groups = Regex.Matches(expression, regex, RegexOptions.Multiline | RegexOptions.Singleline);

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
}
