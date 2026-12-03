using System.Diagnostics;

namespace InXeLaTeXbot.Infrastructure;

/// <summary>
/// Raised when an external process finishes with a non-zero exit code.
/// Counterpart of Python's <c>subprocess.CalledProcessError</c>.
/// </summary>
public sealed class CalledProcessException : Exception {
    public CalledProcessException(Int32 exitCode, String output)
        : base($"Command returned non-zero exit status {exitCode}.") {
        this.ExitCode = exitCode;
        this.Output = output;
    }

    public Int32 ExitCode { get; }

    public String Output { get; }
}

/// <summary>
/// Raised when an external process does not finish within the requested timeout.
/// Counterpart of Python's <c>subprocess.TimeoutExpired</c>.
/// </summary>
public sealed class TimeoutExpiredException : Exception {
    public TimeoutExpiredException(TimeSpan timeout)
        : base($"Command timed out after {timeout.TotalSeconds} seconds.") {
        this.Timeout = timeout;
    }

    public TimeSpan Timeout { get; }
}

/// <summary>
/// Abstraction over <see cref="ProcessRunner"/> so that the command line used for
/// preamble validation can be verified in unit tests (Python patched <c>check_output</c>).
/// </summary>
public interface IProcessRunner {
    String Run(
        String fileName,
        IReadOnlyList<String> arguments,
        IReadOnlyDictionary<String, String?>? environment = null,
        TimeSpan? timeout = null,
        Boolean closeStandardInput = false,
        CancellationToken cancellationToken = default);
}

/// <summary>
/// Thin wrapper around <see cref="Process"/> that mimics the subset of Python's
/// <c>subprocess.check_output(stderr=STDOUT, ...)</c> used by the bot.
/// </summary>
public sealed class ProcessRunner : IProcessRunner {
    public String Run(
        String fileName,
        IReadOnlyList<String> arguments,
        IReadOnlyDictionary<String, String?>? environment = null,
        TimeSpan? timeout = null,
        Boolean closeStandardInput = false,
        CancellationToken cancellationToken = default) {
        ProcessStartInfo startInfo = new(fileName) {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            RedirectStandardInput = closeStandardInput,
            UseShellExecute = false,
            CreateNoWindow = true,
        };

        foreach (String argument in arguments) {
            startInfo.ArgumentList.Add(argument);
        }

        if (environment is not null) {
            startInfo.Environment.Clear();
            foreach (KeyValuePair<String, String?> pair in environment) {
                if (pair.Value is not null) {
                    startInfo.Environment[pair.Key] = pair.Value;
                }
            }
        }

        using Process process = new() { StartInfo = startInfo };
        process.Start();

        if (closeStandardInput) {
            process.StandardInput.Close();
        }

        using CancellationTokenRegistration cancellationRegistration = cancellationToken.Register(() => {
            try {
                if (!process.HasExited) {
                    process.Kill(entireProcessTree: true);
                }
            } catch (Exception) {
                // The process already exited or cannot be killed; cancellation is best effort.
            }
        });

        // Forward the token: a cancelled request must abandon the pipe reads as well.
        // The registration above has already killed the process when this fires.
        Task<String> standardOutput = process.StandardOutput.ReadToEndAsync(cancellationToken);
        Task<String> standardError = process.StandardError.ReadToEndAsync(cancellationToken);

        if (timeout is not null) {
            Int32 timeoutMilliseconds = (Int32)timeout.Value.TotalMilliseconds;
            if (!process.WaitForExit(timeoutMilliseconds)) {
                try {
                    process.Kill(entireProcessTree: true);
                } catch (InvalidOperationException) {
                    // The process already exited between the check and the kill.
                }

                // If the caller cancelled at the same moment the timeout elapsed, report
                // the cancellation: callers handle it differently from a hang.
                cancellationToken.ThrowIfCancellationRequested();
                throw new TimeoutExpiredException(timeout.Value);
            }
        }

        process.WaitForExit();

        // Check cancellation before consuming the reads: Task.WaitAll would wrap the
        // cancellation in an AggregateException, which callers that catch
        // OperationCanceledException would not recognise.
        cancellationToken.ThrowIfCancellationRequested();

        // Python merged stderr into stdout; concatenating both streams reproduces the
        // information that the callers consume (Ghostscript writes the bbox to stderr).
        String output = standardOutput.GetAwaiter().GetResult() + standardError.GetAwaiter().GetResult();

        if (process.ExitCode != 0) {
            throw new CalledProcessException(process.ExitCode, output);
        }

        return output;
    }
}
