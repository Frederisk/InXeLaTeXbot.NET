using System.Collections.Concurrent;

using InXeLaTeXbot.Infrastructure;

namespace InXeLaTeXbot.Tests.Infrastructure;

public sealed class UserRequestQueueTest {
    [Fact]
    public async Task TestLatestOnlyKeepsNewestRequest() {
        using SemaphoreSlim concurrency = new(2, 2);
        UserRequestQueue queue = new(TimeSpan.FromMilliseconds(250), concurrency, latestOnly: true);
        ConcurrentQueue<Int32> executed = new();

        for (Int32 index = 0; index < 25; index++) {
            Int32 value = index;
            queue.Enqueue(115, _ => {
                executed.Enqueue(value);
                return Task.CompletedTask;
            });
        }

        await WaitUntilAsync(() => !executed.IsEmpty, TimeSpan.FromSeconds(5));
        await Task.Delay(400);

        Assert.Equal([24], executed);
    }

    [Fact]
    public async Task TestSequentialRunsEveryRequestInOrder() {
        using SemaphoreSlim concurrency = new(2, 2);
        UserRequestQueue queue = new(TimeSpan.Zero, concurrency, latestOnly: false);
        ConcurrentQueue<Int32> executed = new();
        TaskCompletionSource completed = new(TaskCreationOptions.RunContinuationsAsynchronously);
        const Int32 requestCount = 5;

        for (Int32 index = 0; index < requestCount; index++) {
            Int32 value = index;
            queue.Enqueue(115, async token => {
                await Task.Delay(10, token);
                executed.Enqueue(value);
                if (executed.Count == requestCount) {
                    completed.TrySetResult();
                }
            });
        }

        await completed.Task.WaitAsync(TimeSpan.FromSeconds(5));

        Assert.Equal([0, 1, 2, 3, 4], executed);
    }

    [Fact]
    public async Task TestSameUserRequestsDoNotOverlap() {
        using SemaphoreSlim concurrency = new(2, 2);
        UserRequestQueue queue = new(TimeSpan.Zero, concurrency, latestOnly: false);
        Int32 active = 0;
        Int32 maxActive = 0;
        Int32 completedCount = 0;
        TaskCompletionSource completed = new(TaskCreationOptions.RunContinuationsAsynchronously);
        const Int32 requestCount = 3;

        for (Int32 index = 0; index < requestCount; index++) {
            queue.Enqueue(115, async token => {
                UpdateMax(ref maxActive, Interlocked.Increment(ref active));
                try {
                    await Task.Delay(20, token);
                } finally {
                    Interlocked.Decrement(ref active);
                    if (Interlocked.Increment(ref completedCount) == requestCount) {
                        completed.TrySetResult();
                    }
                }
            });
        }

        await completed.Task.WaitAsync(TimeSpan.FromSeconds(5));

        Assert.Equal(1, maxActive);
    }

    [Fact]
    public async Task TestGlobalConcurrencyLimitIsSharedBetweenUsers() {
        using SemaphoreSlim concurrency = new(1, 1);
        UserRequestQueue queue = new(TimeSpan.Zero, concurrency, latestOnly: false);
        Int32 active = 0;
        Int32 maxActive = 0;
        Int32 completedCount = 0;
        TaskCompletionSource completed = new(TaskCreationOptions.RunContinuationsAsynchronously);

        foreach (Int64 userId in new Int64[] { 1, 2 }) {
            queue.Enqueue(userId, async token => {
                UpdateMax(ref maxActive, Interlocked.Increment(ref active));
                try {
                    await Task.Delay(40, token);
                } finally {
                    Interlocked.Decrement(ref active);
                    if (Interlocked.Increment(ref completedCount) == 2) {
                        completed.TrySetResult();
                    }
                }
            });
        }

        await completed.Task.WaitAsync(TimeSpan.FromSeconds(5));

        Assert.Equal(1, maxActive);
    }

    [Fact]
    public async Task TestLatestOnlyCancelsRunningRequest() {
        using SemaphoreSlim concurrency = new(2, 2);
        UserRequestQueue queue = new(TimeSpan.Zero, concurrency, latestOnly: true);
        TaskCompletionSource started = new(TaskCreationOptions.RunContinuationsAsynchronously);
        TaskCompletionSource<Boolean> cancelled = new(TaskCreationOptions.RunContinuationsAsynchronously);

        queue.Enqueue(115, async token => {
            started.TrySetResult();
            try {
                await Task.Delay(Timeout.InfiniteTimeSpan, token);
            } catch (OperationCanceledException) {
                cancelled.TrySetResult(true);
                throw;
            }
        });

        await started.Task.WaitAsync(TimeSpan.FromSeconds(5));
        queue.Enqueue(115, _ => Task.CompletedTask);

        Assert.True(await cancelled.Task.WaitAsync(TimeSpan.FromSeconds(5)));
    }

    [Fact]
    public async Task TestCancelAllStopsRunningRequest() {
        using SemaphoreSlim concurrency = new(2, 2);
        UserRequestQueue queue = new(TimeSpan.Zero, concurrency, latestOnly: false);
        TaskCompletionSource started = new(TaskCreationOptions.RunContinuationsAsynchronously);
        TaskCompletionSource<Boolean> cancelled = new(TaskCreationOptions.RunContinuationsAsynchronously);
        Boolean lateWorkRan = false;

        queue.Enqueue(115, async token => {
            started.TrySetResult();
            try {
                await Task.Delay(Timeout.InfiniteTimeSpan, token);
            } catch (OperationCanceledException) {
                cancelled.TrySetResult(true);
                throw;
            }
        });

        await started.Task.WaitAsync(TimeSpan.FromSeconds(5));
        queue.CancelAll();
        queue.Enqueue(115, _ => {
            lateWorkRan = true;
            return Task.CompletedTask;
        });

        Assert.True(await cancelled.Task.WaitAsync(TimeSpan.FromSeconds(5)));
        await Task.Delay(50);
        Assert.False(lateWorkRan);
    }

    private static async Task WaitUntilAsync(Func<Boolean> condition, TimeSpan timeout) {
        DateTime deadline = DateTime.UtcNow + timeout;
        while (!condition()) {
            if (DateTime.UtcNow > deadline) {
                throw new TimeoutException("The condition was not met within the expected time.");
            }

            await Task.Delay(10);
        }
    }

    private static void UpdateMax(ref Int32 target, Int32 value) {
        Int32 current;
        while (value > (current = Volatile.Read(ref target))) {
            if (Interlocked.CompareExchange(ref target, value, current) == current) {
                return;
            }
        }
    }
}
