using System.ComponentModel;

using InXeLaTeXbot.Configuration;
using InXeLaTeXbot.Data;
using InXeLaTeXbot.Infrastructure;
using InXeLaTeXbot.Resources;

namespace InXeLaTeXbot.TeX;

/// <summary>
/// Stores user preambles and validates them by compiling a small test document with the
/// selected TeX engine.
/// </summary>
public sealed class PreambleManager : IPreambleManager {
    private static readonly LoggingServer logger = LoggingServer.GetInstance();

    public const Int32 PREAMBLE_VALIDATION_TIMEOUT = 60;

    private readonly IResourceManager _resourceManager;
    private readonly IUserDataStore _userDataStore;
    private readonly ISettingsProvider _settingsProvider;
    private readonly IProcessRunner _processRunner;

    public PreambleManager(
        IResourceManager resourceManager,
        IUserDataStore? userDataStore = null,
        ISettingsProvider? settingsProvider = null,
        IProcessRunner? processRunner = null) {
        _resourceManager = resourceManager;
        _userDataStore = userDataStore ?? new UserDataStore();
        _settingsProvider = settingsProvider ?? new SettingsProvider();
        _processRunner = processRunner ?? new ProcessRunner();
    }

    public String GetDefaultPreamble() {
        return File.ReadAllText("./resources/default_preamble.txt");
    }

    public String GetPreambleFromDatabase(Int64 preambleId) {
        String? preamble = _userDataStore.Find(preambleId)?.Preamble;
        if (preamble is null) {
            throw new KeyNotFoundException($"No custom preamble is stored for user {preambleId}.");
        }

        return preamble;
    }

    public void PutPreambleToDatabase(Int64 preambleId, String preamble) {
        _userDataStore.Update(preambleId, record => record.Preamble = preamble);
    }

    public String? GetError(IReadOnlyList<String> log) {
        for (Int32 idx = 0; idx < log.Count; idx++) {
            String line = log[idx];
            if (line.Length >= 2 && line[..2] == "! ") {
                return String.Join("\n", log.Skip(idx).Take(2)) + "\n";
            }
        }

        return null;
    }

    public (Boolean Valid, String ErrorMessage) ValidatePreamble(
        String preamble,
        TeXEngine engine,
        CancellationToken cancellationToken = default) {
        Int64 maxPreambleLength = _settingsProvider.Current.MaxPreambleLength;
        if (preamble.Length > maxPreambleLength) {
            return (false, StringFormatting.Format(
                _resourceManager.GetString("preamble_too_long"),
                maxPreambleLength));
        }

        String document = preamble + "\n\\begin{document}TEST PREAMBLE\\end{document}";
        String validationName = "validate_preamble_" + Guid.NewGuid().ToString("N");
        String texPath = $"./build/{validationName}.tex";
        String logPath = $"./build/{validationName}.log";
        File.WriteAllText(texPath, document);

        try {
            _processRunner.Run(
                engine.CommandName(),
                new[]
                {
                    "-interaction=nonstopmode",
                    engine.NoOutputArgument(),
                    "-halt-on-error",
                    "-output-directory",
                    "./build",
                    texPath,
                },
                timeout: TimeSpan.FromSeconds(PREAMBLE_VALIDATION_TIMEOUT),
                closeStandardInput: true,
                cancellationToken: cancellationToken);

            return (true, String.Empty);
        } catch (Win32Exception) {
            String msg = StringFormatting.Format(
                _resourceManager.GetString("engine_not_found"),
                engine.DisplayName());
            logger.Warn(msg);
            return (false, msg);
        } catch (CalledProcessException) {
            String msg = String.Empty;
            try {
                String[] lines = File.ReadAllLines(logPath);
                String? error = GetError(lines);
                // The Python code sliced the result of getError(...), which raised TypeError when
                // the log contained no "! " line. Fall back to the generic message instead.
                msg = error is null ? String.Empty : error[..^1];
            } catch (Exception err) when (err is IOException or UnauthorizedAccessException) {
                logger.Warn($"Could not read the preamble validation log {logPath}: {err.Message}");
            }

            logger.Debug(msg);
            String errorMessage = msg.Length == 0
                ? _resourceManager.GetString("preamble_invalid")
                : _resourceManager.GetString("preamble_invalid") + "\n" + msg;
            return (false, errorMessage);
        } catch (TimeoutExpiredException) {
            String msg = StringFormatting.Format(
                _resourceManager.GetString("preamble_timeout"),
                PREAMBLE_VALIDATION_TIMEOUT);
            logger.Debug(msg);
            return (false, msg);
        } finally {
            try {
                foreach (String file in Directory.GetFiles("./build", validationName + ".*")) {
                    File.Delete(file);
                }
            } catch (Exception err) when (err is IOException or UnauthorizedAccessException) {
                logger.Warn($"Could not delete the preamble validation files: {err.Message}");
            }
        }
    }
}
