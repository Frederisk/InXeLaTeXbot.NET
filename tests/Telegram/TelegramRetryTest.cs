using InXeLaTeXbot.Telegram;

using Telegram.Bot.Exceptions;
using Telegram.Bot.Types;

namespace InXeLaTeXbot.Tests.Telegram;

public sealed class TelegramRetryTest {
    [Fact]
    public async Task TestRetriesRateLimitAfterRequestedDelay() {
        Int32 attempts = 0;
        List<TimeSpan> delays = new();

        String result = await TelegramRetry.ExecuteAsync<String>(
            _ => {
                attempts++;
                if (attempts == 1) {
                    throw new ApiRequestException(
                        "rate limited",
                        429,
                        new ResponseParameters { RetryAfter = 7 });
                }

                return Task.FromResult("ok");
            },
            maxAttempts: 3,
            delay: (wait, _) => {
                delays.Add(wait);
                return Task.CompletedTask;
            });

        Assert.Equal("ok", result);
        Assert.Equal(2, attempts);
        Assert.Equal(TimeSpan.FromSeconds(7), Assert.Single(delays));
    }

    [Fact]
    public async Task TestRetriesServerErrorsWithBackoff() {
        Int32 attempts = 0;
        List<TimeSpan> delays = new();

        String result = await TelegramRetry.ExecuteAsync<String>(
            _ => {
                attempts++;
                if (attempts == 1) {
                    throw new ApiRequestException("server error", 502);
                }

                return Task.FromResult("ok");
            },
            maxAttempts: 3,
            delay: (wait, _) => {
                delays.Add(wait);
                return Task.CompletedTask;
            });

        Assert.Equal("ok", result);
        Assert.Equal(TimeSpan.FromSeconds(2), Assert.Single(delays));
    }

    [Fact]
    public async Task TestDoesNotRetryClientErrors() {
        Int32 attempts = 0;

        await Assert.ThrowsAsync<ApiRequestException>(() => TelegramRetry.ExecuteAsync<String>(
            _ => {
                attempts++;
                throw new ApiRequestException("bad request", 400);
            },
            maxAttempts: 3,
            delay: (_, _) => Task.CompletedTask));

        Assert.Equal(1, attempts);
    }

    [Fact]
    public async Task TestStopsAfterMaxAttempts() {
        Int32 attempts = 0;

        await Assert.ThrowsAsync<ApiRequestException>(() => TelegramRetry.ExecuteAsync<String>(
            _ => {
                attempts++;
                throw new ApiRequestException("rate limited", 429);
            },
            maxAttempts: 3,
            delay: (_, _) => Task.CompletedTask));

        Assert.Equal(3, attempts);
    }
}
