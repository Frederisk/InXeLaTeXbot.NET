using System.Collections.Concurrent;

namespace InXeLaTeXbot.Infrastructure;

/// <summary>
/// Queue-based logging facade that mirrors the Python <c>LoggingServer</c>:
/// callers enqueue messages and a background thread writes them to a daily rotated file.
/// The queue is bounded; when it is full messages are dropped instead of blocking request
/// processing or growing without bound.
/// </summary>
public sealed class LoggingServer {
    private const Int32 MaxQueuedMessages = 10_000;

    private static readonly String log_file = Path.Combine("log", "inlatexbot.log");
    private static readonly Lazy<LoggingServer> instance = new(() => new LoggingServer());

    private readonly BlockingCollection<(String Level, String Message)> _messageQueue =
        new(new ConcurrentQueue<(String Level, String Message)>(), MaxQueuedMessages);
    private StreamWriter? _writer;
    private DateTime _currentDate;

    private LoggingServer() {
        try {
            Directory.CreateDirectory(Path.GetDirectoryName(log_file)!);
            if (!File.Exists(log_file)) {
                File.Create(log_file).Dispose();
            }

            _writer = OpenLogFile();
        } catch (Exception err) when (err is IOException or UnauthorizedAccessException) {
            Console.Error.WriteLine($"Could not initialise logging: {err.Message}");
        }

        _currentDate = DateTime.Today;

        Thread thread = new(this.Run) { IsBackground = true };
        thread.Start();
    }

    public static LoggingServer GetInstance() {
        return instance.Value;
    }

    public void Debug(String message) {
        this.Enqueue("DEBUG", message);
    }

    public void Warn(String message) {
        this.Enqueue("WARNING", message);
    }

    private void Enqueue(String level, String message) {
        // Drop messages instead of blocking callers or growing without bound.
        _messageQueue.TryAdd((level, message));
    }

    private void Run() {
        try {
            foreach ((String level, String message) in _messageQueue.GetConsumingEnumerable()) {
                try {
                    if (_writer is null) {
                        this.TryReopen();
                    }

                    if (_writer is null) {
                        continue;
                    }

                    DateTime now = DateTime.Now;
                    if (now.Date != _currentDate) {
                        this.Rotate(now.Date);
                    }

                    // Python format: '%(asctime)s.%(msecs)03d [%(levelname)s] %(message)s' with datefmt '%I:%M:%S'.
                    _writer.WriteLine($"{now:hh:mm:ss}.{now.Millisecond:000} [{level}] {message}");
                } catch (Exception err) when (err is IOException or UnauthorizedAccessException) {
                    Console.Error.WriteLine($"Could not write the log file: {err.Message}");
                    this.TryReopen();
                }
            }
        } finally {
            _writer?.Dispose();
            _writer = null;
        }
    }

    private void Rotate(DateTime newDate) {
        _writer?.Dispose();
        _writer = null;

        String backupFile = $"{log_file}.{_currentDate:yyyy-MM-dd}";
        try {
            if (File.Exists(backupFile)) {
                File.Delete(backupFile);
            }

            if (File.Exists(log_file)) {
                File.Move(log_file, backupFile);
            }

            _currentDate = newDate;
            DeleteOldBackups();
        } catch (Exception err) when (err is IOException or UnauthorizedAccessException) {
            Console.Error.WriteLine($"Could not rotate the log file: {err.Message}");
            // Do not retry the rotation for every message.
            _currentDate = newDate;
        } finally {
            this.TryReopen();
        }
    }

    private static void DeleteOldBackups() {
        String? directory = Path.GetDirectoryName(log_file);
        if (String.IsNullOrEmpty(directory)) {
            return;
        }

        // TimedRotatingFileHandler(when="midnight", backupCount=100).
        foreach (String oldBackup in Directory.GetFiles(directory, Path.GetFileName(log_file) + ".*")
                     .OrderByDescending(file => file, StringComparer.Ordinal)
                     .Skip(100)) {
            try {
                File.Delete(oldBackup);
            } catch (Exception err) when (err is IOException or UnauthorizedAccessException) {
                // Best effort cleanup.
            }
        }
    }

    private void TryReopen() {
        try {
            _writer?.Dispose();
        } catch (Exception) {
            // Ignore dispose failures; the file is reopened below.
        }

        _writer = null;
        try {
            Directory.CreateDirectory(Path.GetDirectoryName(log_file)!);
            _writer = OpenLogFile();
        } catch (Exception err) when (err is IOException or UnauthorizedAccessException) {
            Console.Error.WriteLine($"Could not open the log file: {err.Message}");
        }
    }

    private static StreamWriter OpenLogFile() {
        FileStream stream = new(log_file, FileMode.Append, FileAccess.Write, FileShare.Read);
        return new StreamWriter(stream) { AutoFlush = true };
    }
}
