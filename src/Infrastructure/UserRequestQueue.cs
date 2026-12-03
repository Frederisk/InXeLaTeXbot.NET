using System.Collections.Concurrent;

namespace InXeLaTeXbot.Infrastructure;

/// <summary>
/// Serializes work per user and limits how many TeX processes run at the same time.
/// Two modes are supported:
/// <list type="bullet">
/// <item><c>latestOnly</c>: a new request replaces any pending request and cancels the one
/// that is currently running. After the debounce interval the newest request runs.</item>
/// <item>sequential: every request is kept and executed one after another.</item>
/// </list>
/// </summary>
public sealed class UserRequestQueue {
    private static readonly LoggingServer logger = LoggingServer.GetInstance();

    private readonly TimeSpan _debounce;
    private readonly SemaphoreSlim _concurrency;
    private readonly Boolean _latestOnly;
    private readonly ConcurrentDictionary<Int64, UserLane> _lanes = new();
    private readonly Lock _lanesLock = new();
    private readonly CancellationTokenSource _shutdown = new();

    public UserRequestQueue(TimeSpan debounce, SemaphoreSlim concurrency, Boolean latestOnly) {
        ArgumentNullException.ThrowIfNull(concurrency);

        _debounce = debounce;
        _concurrency = concurrency;
        _latestOnly = latestOnly;
    }

    public void Enqueue(
        Int64 userId,
        Func<CancellationToken, Task> work,
        CancellationToken cancellationToken = default) {
        ArgumentNullException.ThrowIfNull(work);

        if (_shutdown.IsCancellationRequested || cancellationToken.IsCancellationRequested) {
            return;
        }

        UserLane lane;
        lock (_lanesLock) {
            lane = _lanes.GetOrAdd(userId, _ => new UserLane());
            lock (lane.Gate) {
                if (_latestOnly) {
                    CancelPendingLocked(lane);
                    lane.Running?.Cancellation.Cancel();
                }

                CancellationTokenSource cancellation =
                    CancellationTokenSource.CreateLinkedTokenSource(_shutdown.Token, cancellationToken);
                lane.Queue.Enqueue(new WorkItem(work, cancellation));
                if (!lane.WorkerRunning) {
                    lane.WorkerRunning = true;
                    // The lane worker lives as long as the queue, not as long as a single
                    // request, so the per-request token must never be forwarded here. None
                    // is passed explicitly instead of _shutdown.Token because a token that
                    // is already cancelled prevents the delegate from running at all, which
                    // would skip the cleanup in RunLaneAsync's finally block.
                    _ = Task.Run(() => this.RunLaneSafelyAsync(userId, lane), CancellationToken.None);
                }
            }
        }

        lane.Signal.Release();
    }

    /// <summary>
    /// Cancels pending and running work. The queue does not accept new work afterwards.
    /// </summary>
    public void CancelAll() {
        if (!_shutdown.IsCancellationRequested) {
            _shutdown.Cancel();
        }
    }

    private async Task RunLaneSafelyAsync(Int64 userId, UserLane lane) {
        try {
            await this.RunLaneAsync(userId, lane).ConfigureAwait(false);
        } catch (Exception err) {
            logger.Warn($"Request queue for user {userId} stopped unexpectedly: {err.Message}");
        }
    }

    private async Task RunLaneAsync(Int64 userId, UserLane lane) {
        try {
            while (!_shutdown.IsCancellationRequested) {
                await lane.Signal.WaitAsync(_shutdown.Token).ConfigureAwait(false);

                WorkItem? item = null;
                lock (lane.Gate) {
                    if (lane.Queue.Count > 0) {
                        item = lane.Queue.Dequeue();
                        lane.Running = item;
                    }
                }

                if (item is null) {
                    continue;
                }

                try {
                    if (_debounce > TimeSpan.Zero) {
                        await Task.Delay(_debounce, item.Token).ConfigureAwait(false);
                    }

                    item.Token.ThrowIfCancellationRequested();
                    await _concurrency.WaitAsync(item.Token).ConfigureAwait(false);
                    try {
                        item.Token.ThrowIfCancellationRequested();
                        await item.Work(item.Token).ConfigureAwait(false);
                    } finally {
                        _concurrency.Release();
                    }
                } catch (OperationCanceledException) {
                    // The request was replaced by a newer one, or the bot is stopping.
                } catch (Exception err) {
                    logger.Warn($"Unhandled exception in the request queue for user {userId}: {err.Message}");
                } finally {
                    lock (lane.Gate) {
                        if (ReferenceEquals(lane.Running, item)) {
                            lane.Running = null;
                        }
                    }

                    item.Cancellation.Dispose();
                }
            }
        } catch (OperationCanceledException) {
            // Shutting down.
        } finally {
            lock (_lanesLock) {
                lock (lane.Gate) {
                    lane.WorkerRunning = false;
                    CancelPendingLocked(lane);
                    _lanes.TryRemove(new KeyValuePair<Int64, UserLane>(userId, lane));
                }
            }
        }
    }

    private static void CancelPendingLocked(UserLane lane) {
        while (lane.Queue.Count > 0) {
            WorkItem pending = lane.Queue.Dequeue();
            pending.Cancellation.Cancel();
            pending.Cancellation.Dispose();
        }
    }

    private sealed class UserLane {
        public Lock Gate { get; } = new();

        public Queue<WorkItem> Queue { get; } = new();

        public SemaphoreSlim Signal { get; } = new(0);

        public WorkItem? Running { get; set; }

        public Boolean WorkerRunning { get; set; }
    }

    private sealed class WorkItem {
        public WorkItem(Func<CancellationToken, Task> work, CancellationTokenSource cancellation) {
            this.Work = work;
            this.Cancellation = cancellation;
        }

        public Func<CancellationToken, Task> Work { get; }

        public CancellationTokenSource Cancellation { get; }

        public CancellationToken Token => this.Cancellation.Token;
    }
}
