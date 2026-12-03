using InXeLaTeXbot.Infrastructure;

using Telegram.Bot;
using Telegram.Bot.Exceptions;
using Telegram.Bot.Types.Enums;

namespace InXeLaTeXbot.Telegram;

/// <summary>
/// Sends administrative broadcast messages to a list of users with a bounded number of
/// concurrent requests.
/// </summary>
public sealed class BroadcastService {
    private static readonly LoggingServer logger = LoggingServer.GetInstance();

    private readonly ITelegramBotClient _bot;
    private readonly CancellationToken _shutdownToken;
    private readonly SemaphoreSlim _executor;

    public BroadcastService(ITelegramBotClient bot, CancellationToken shutdownToken, Int32 maxConcurrency = 32) {
        ArgumentOutOfRangeException.ThrowIfLessThan(maxConcurrency, 1);

        _bot = bot;
        _shutdownToken = shutdownToken;
        _executor = new SemaphoreSlim(maxConcurrency, maxConcurrency);
    }

    public async Task BroadcastHtmlMessageAsync(
        String message,
        IEnumerable<Int64> userIds,
        ParseMode? parseMode = ParseMode.Html,
        Boolean force = false,
        CancellationToken cancellationToken = default) {
        ArgumentNullException.ThrowIfNull(userIds);

        // Link the bot lifetime token with the per-call token so a broadcast can be
        // aborted on demand without stopping the bot, and still stops on shutdown.
        using CancellationTokenSource linkedSource =
            CancellationTokenSource.CreateLinkedTokenSource(_shutdownToken, cancellationToken);
        CancellationToken token = linkedSource.Token;

        if (!force) {
            Console.WriteLine(message);
            Console.Write("Are you sure? yes/[no]: ");
            String? answer = Console.ReadLine();
            if (answer != "yes") {
                Console.WriteLine("Aborting!");
                return;
            }
        }

        token.ThrowIfCancellationRequested();

        List<Int64> users = userIds.ToList();
        List<Task<Int64>> sendTasks = users
            .Select(userId => this.SendMessageToUserWithLimit(userId, message, parseMode, token))
            .ToList();

        Int32 completed = 0;
        try {
            while (sendTasks.Count > 0) {
                Task<Int64> finishedTask = await Task.WhenAny(sendTasks);
                sendTasks.Remove(finishedTask);
                Int64 userId = await finishedTask;
                if (userId > 0) {
                    logger.Debug($"Broadcast message successfully for user {userId}");
                } else {
                    logger.Debug($"Failed to broadcast message for user {-userId}");
                }

                completed++;
                Console.Write($"\r{completed}/{users.Count}");
            }

            Console.WriteLine();
        } catch (OperationCanceledException) when (token.IsCancellationRequested) {
            Console.WriteLine();
            logger.Warn($"Broadcast cancelled after {completed}/{users.Count} users.");
            // Observe the still-pending sends so their cancellation does not surface as
            // unobserved task exceptions, then report the cancellation to the caller.
            await ObserveRemainingAsync(sendTasks);
            throw;
        }
    }

    private static async Task ObserveRemainingAsync(IEnumerable<Task> tasks) {
        try {
            await Task.WhenAll(tasks);
        } catch (Exception err) {
            // Expected for cancelled sends; logged so the original cancellation wins.
            logger.Debug("A cancelled broadcast left an unfinished send behind: " + err.Message);
        }
    }

    private async Task<Int64> SendMessageToUserWithLimit(
        Int64 userId,
        String message,
        ParseMode? parseMode,
        CancellationToken cancellationToken) {
        await _executor.WaitAsync(cancellationToken);
        try {
            return await this.SendMessageToUser(userId, message, parseMode, cancellationToken);
        } finally {
            _executor.Release();
        }
    }

    private async Task<Int64> SendMessageToUser(
        Int64 userId,
        String message,
        ParseMode? parseMode = ParseMode.Html,
        CancellationToken cancellationToken = default) {
        try {
            await TelegramRetry.ExecuteAsync(
                token => _bot.SendMessage(
                    chatId: userId,
                    text: message,
                    parseMode: parseMode ?? ParseMode.None,
                    cancellationToken: token),
                maxAttempts: 10,
                cancellationToken: cancellationToken);
            return userId;
        } catch (RequestException err) {
            logger.Warn($"Could not broadcast message for {userId}, error: {err.Message}");
            return -userId;
        }
    }
}
