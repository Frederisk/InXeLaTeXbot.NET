using System.Text.Json;

namespace InXeLaTeXbot;

/// <summary>
/// Stores user preambles and validates them by compiling a small test document with xelatex.
/// </summary>
public sealed class PreambleManager : IPreambleManager {
    private static readonly LoggingServer logger = LoggingServer.GetInstance();

    public const Int32 PREAMBLE_VALIDATION_TIMEOUT = 60;

    private readonly IResourceManager _resourceManager;
    private readonly String _preamblesFile;
    private readonly IProcessRunner _processRunner;
    private readonly Lock _lock = new();

    public PreambleManager(
        IResourceManager resourceManager,
        String preamblesFile = "./resources/preambles.json",
        IProcessRunner? processRunner = null) {
        _resourceManager = resourceManager;
        _preamblesFile = preamblesFile;
        _processRunner = processRunner ?? new ProcessRunner();
    }

    public String GetDefaultPreamble() {
        return File.ReadAllText("./resources/default_preamble.txt");
    }

    public String GetPreambleFromDatabase(Int64 preambleId) {
        lock (_lock) {
            Dictionary<Int64, String> preambles = ReadPreambles();
            return preambles[preambleId];
        }
    }

    public void PutPreambleToDatabase(Int64 preambleId, String preamble) {
        lock (_lock) {
            Dictionary<Int64, String> preambles = ReadPreambles();
            preambles[preambleId] = preamble;
            WritePreambles(preambles);
        }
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

    public (Boolean Valid, String ErrorMessage) ValidatePreamble(String preamble) {
        Int64 maxPreambleLength = _resourceManager.GetNumber("max_preamble_length");
        if (preamble.Length > maxPreambleLength) {
            return (false, StringFormatting.Format(
                _resourceManager.GetString("preamble_too_long"),
                maxPreambleLength));
        }

        String document = preamble + "\n\\begin{document}TEST PREAMBLE\\end{document}";
        File.WriteAllText("./build/validate_preamble.tex", document);

        try {
            _processRunner.Run(
                "xelatex",
                new[]
                {
                    "-interaction=nonstopmode",
                    "-no-pdf",
                    "-halt-on-error",
                    "-output-directory",
                    "./build",
                    "./build/validate_preamble.tex",
                },
                timeout: TimeSpan.FromSeconds(PREAMBLE_VALIDATION_TIMEOUT),
                closeStandardInput: true);

            return (true, String.Empty);
        } catch (CalledProcessException) {
            String[] lines = File.ReadAllLines("./build/validate_preamble.log");
            String? error = GetError(lines);
            // The Python code sliced the result of getError(...), which raised TypeError when
            // the log contained no "! " line. Fall back to the generic message instead.
            String msg = error is null ? String.Empty : error[..^1];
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
            foreach (String file in Directory.GetFiles("./build", "validate_preamble.*")) {
                File.Delete(file);
            }
        }
    }

    private Dictionary<Int64, String> ReadPreambles() {
        String json = File.ReadAllText(_preamblesFile);
        return JsonSerializer.Deserialize<Dictionary<Int64, String>>(json)
               ?? new Dictionary<Int64, String>();
    }

    private void WritePreambles(Dictionary<Int64, String> preambles) {
        File.WriteAllText(_preamblesFile, JsonSerializer.Serialize(preambles));
    }
}
