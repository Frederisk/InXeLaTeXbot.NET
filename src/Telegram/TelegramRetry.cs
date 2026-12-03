using Telegram.Bot.Exceptions;

namespace InXeLaTeXbot.Telegram;

/// <summary>
/// Retries Telegram Bot API calls when the API asks us to wait (HTTP 429) or reports a
/// transient server error (HTTP 5xx). Other failures are rethrown immediately.
/// </summary>
public static class TelegramRetry {
    public const Int32 DefaultMaxAttempts = 5;

    private const Int32 MaxRetryAfterSeconds = 60;

    public static async Task<T> ExecuteAsync<T>(
        Func<CancellationToken, Task<T>> action,
        Int32 maxAttempts = DefaultMaxAttempts,
        CancellationToken cancellationToken = default,
        Func<TimeSpan, CancellationToken, Task>? delay = null) {
        ArgumentNullException.ThrowIfNull(action);
        if (maxAttempts < 1) {
            throw new ArgumentOutOfRangeException(nameof(maxAttempts));
        }

        delay ??= (wait, token) => Task.Delay(wait, token);

        for (Int32 attempt = 1; ; attempt++) {
            try {
                return await action(cancellationToken).ConfigureAwait(false);
            } catch (ApiRequestException err) when (attempt < maxAttempts && IsTransient(err)) {
                await delay(GetDelay(err, attempt), cancellationToken).ConfigureAwait(false);
            }
        }
    }

    private static Boolean IsTransient(ApiRequestException err) {
        return err.ErrorCode == 429 || err.ErrorCode >= 500;
    }

    private static TimeSpan GetDelay(ApiRequestException err, Int32 attempt) {
        if (err.Parameters?.RetryAfter is Int32 retryAfter) {
            return TimeSpan.FromSeconds(Math.Clamp(retryAfter, 0, MaxRetryAfterSeconds));
        }

        return TimeSpan.FromSeconds(Math.Min(30, Math.Pow(2, attempt)));
    }
}
