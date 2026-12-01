using System.Collections.Concurrent;

namespace InXeLaTeXbot;

/// <summary>
/// Queue-based logging facade that mirrors the Python <c>LoggingServer</c>:
/// callers enqueue messages and a background thread writes them to a daily rotated file.
/// </summary>
public sealed class LoggingServer {
    private static readonly String log_file = Path.Combine("log", "inlatexbot.log");
    private static readonly Lazy<LoggingServer> instance = new(() => new LoggingServer());

    private readonly BlockingCollection<(String Level, String Message)> _messageQueue = new();
    private StreamWriter? _writer;
    private DateTime _currentDate;

    private LoggingServer() {
        Directory.CreateDirectory(Path.GetDirectoryName(log_file)!);
        if (!File.Exists(log_file)) {
            File.Create(log_file).Dispose();
        }

        _writer = OpenLogFile();
        _currentDate = DateTime.Today;

        Thread thread = new(Run) { IsBackground = true };
        thread.Start();
    }

    public static LoggingServer GetInstance() {
        return instance.Value;
    }

    public void Debug(String message) {
        _messageQueue.Add(("DEBUG", message));
    }

    public void Warn(String message) {
        _messageQueue.Add(("WARNING", message));
    }

    private void Run() {
        foreach ((String level, String message) in _messageQueue.GetConsumingEnumerable()) {
            DateTime now = DateTime.Now;
            if (now.Date != _currentDate) {
                Rotate(now.Date);
            }

            // Python format: '%(asctime)s.%(msecs)03d [%(levelname)s] %(message)s' with datefmt '%I:%M:%S'.
            _writer!.WriteLine($"{now:hh:mm:ss}.{now.Millisecond:000} [{level}] {message}");
        }
    }

    private void Rotate(DateTime newDate) {
        _writer?.Dispose();

        String backupFile = $"{log_file}.{_currentDate:yyyy-MM-dd}";
        if (File.Exists(backupFile)) {
            File.Delete(backupFile);
        }

        File.Move(log_file, backupFile);
        _writer = OpenLogFile();
        _currentDate = newDate;

        // TimedRotatingFileHandler(when="midnight", backupCount=100).
        foreach (String oldBackup in Directory.GetFiles(Path.GetDirectoryName(log_file)!, Path.GetFileName(log_file) + ".*")
                     .OrderByDescending(file => file, StringComparer.Ordinal)
                     .Skip(100)) {
            File.Delete(oldBackup);
        }
    }

    private static StreamWriter OpenLogFile() {
        FileStream stream = new(log_file, FileMode.Append, FileAccess.Write, FileShare.Read);
        return new StreamWriter(stream) { AutoFlush = true };
    }
}
