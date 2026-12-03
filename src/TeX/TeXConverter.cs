using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;

using InXeLaTeXbot.Data;
using InXeLaTeXbot.Infrastructure;

namespace InXeLaTeXbot.TeX;

/// <summary>
/// Converts XeLaTeX expressions into PNG (and optionally cropped PDF) files by calling
/// xelatex and Ghostscript, mirroring the Python implementation one-to-one.
/// </summary>
public sealed class TeXConverter : ITeXConverter {
    private static readonly LoggingServer logger = LoggingServer.GetInstance();

    // Windows system variables that TeX Live and Ghostscript need in order to load their
    // DLLs, locate the registry and create temporary files.
    // Declared before SAFE_ENV because static field initializers run in textual order.
    private static readonly String[] windows_system_environment_variables = new[]
    {
        "SystemRoot",
        "SystemDrive",
        "windir",
        "COMSPEC",
        "PATHEXT",
        "TEMP",
        "TMP",
        "USERPROFILE",
        "HOMEDRIVE",
        "HOMEPATH",
        "APPDATA",
        "LOCALAPPDATA",
        "PROGRAMDATA",
        "PROGRAMFILES",
        "PROGRAMFILES(X86)",
        "COMMONPROGRAMFILES",
        "NUMBER_OF_PROCESSORS",
        "PROCESSOR_ARCHITECTURE",
        "PROCESSOR_IDENTIFIER",
        "PSModulePath",
    };

    public static readonly IReadOnlyDictionary<String, String?> SAFE_ENV = BuildSafeEnv();

    // Verbatim copy of the Python shell-escape allow list.
    private static readonly Int64[] shell_escape_allowed_user_ids = new Int64[] { 691216126 };

    private static IReadOnlyDictionary<String, String?> BuildSafeEnv() {
        String userProfile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        Dictionary<String, String?> environment = new() {
            ["PATH"] = Environment.GetEnvironmentVariable("PATH") ?? "/usr/local/bin:/usr/bin:/bin",
            ["HOME"] = Environment.GetEnvironmentVariable("HOME") ?? userProfile,
            ["XDG_DATA_HOME"] = Environment.GetEnvironmentVariable("XDG_DATA_HOME")
                                ?? Path.Combine(userProfile, ".local/share"),
            ["OSFONTDIR"] = BuildFontDirectoryList(userProfile),
            ["openout_any"] = "p",
        };

        if (OperatingSystem.IsWindows()) {
            // Keep the restricted environment, but inherit the Windows system variables that
            // xelatex/Ghostscript cannot run without (SystemRoot, TEMP, ...).
            foreach (String name in windows_system_environment_variables) {
                String? value = Environment.GetEnvironmentVariable(name);
                if (value is not null && !environment.ContainsKey(name)) {
                    environment[name] = value;
                }
            }
        }

        return environment;
    }

    private static String BuildFontDirectoryList(String userProfile) {
        String userFonts = Path.Combine(userProfile, ".local/share/fonts//");
        if (!OperatingSystem.IsWindows()) {
            return userFonts + ":/usr/local/share/fonts//:/usr/share/fonts//";
        }

        List<String> fontDirectories = new() { userFonts };
        String systemFonts = Environment.GetFolderPath(Environment.SpecialFolder.Fonts);
        if (!String.IsNullOrEmpty(systemFonts)) {
            fontDirectories.Add(systemFonts);
        }

        String? localAppData = Environment.GetEnvironmentVariable("LOCALAPPDATA");
        if (!String.IsNullOrEmpty(localAppData)) {
            fontDirectories.Add(Path.Combine(localAppData, "Microsoft", "Windows", "Fonts"));
        }

        return String.Join(Path.PathSeparator, fontDirectories);
    }


    private readonly IPreambleManager _preambleManager;
    private readonly IUserOptionsManager _userOptionsManager;
    private readonly IProcessRunner _processRunner;

    public TeXConverter(
        IPreambleManager preambleManager,
        IUserOptionsManager userOptionsManager,
        IProcessRunner? processRunner = null) {
        _preambleManager = preambleManager;
        _userOptionsManager = userOptionsManager;
        _processRunner = processRunner ?? new ProcessRunner();
    }

    public (Double Width, Double Height, Double TranslationX, Double TranslationY) ExtractBoundingBox(
        Int64 dpi,
        String pathToPdf,
        CancellationToken cancellationToken = default) {
        String bbox;
        try {
            bbox = _processRunner.Run(
                "gs",
                new[] { "-dSAFER", "-q", "-dBATCH", "-dNOPAUSE", "-sDEVICE=bbox", pathToPdf },
                SAFE_ENV,
                cancellationToken: cancellationToken);
        } catch (CalledProcessException) {
            throw new ValueException("Could not extract bounding box! Empty expression?");
        }

        Int64[] bounds;
        try {
            bounds = ParseBoundingBox(bbox);
        } catch (FormatException) {
            throw new ValueException("Could not parse bounding box! Empty expression?");
        }

        if (bounds[0] == bounds[2] || bounds[1] == bounds[3]) {
            logger.Warn("Expression had zero width/height bbox!");
            throw new ValueException("Empty expression!");
        }

        Double hpad = 0.25 * 72.27;  // 72 postscript points = 1 inch
        Double vpad = 0.1 * 72.27;
        Double[] llc = new[] { (Double)bounds[0], (Double)bounds[1] };
        llc[0] -= hpad;
        llc[1] -= vpad;
        Double[] ruc = new[] { (Double)bounds[2], (Double)bounds[3] };
        ruc[0] += hpad;
        ruc[1] += vpad;
        Double sizeFactor = dpi / 72.27;
        Double width = (ruc[0] - llc[0]) * sizeFactor;
        Double height = (ruc[1] - llc[1]) * sizeFactor;
        Double translationX = llc[0];
        Double translationY = llc[1];
        return (width, height, -translationX, -translationY);
    }

    public (Double Width, Double Height, Double TranslationX, Double TranslationY) CorrectBoundingBoxAspectRatio(
        Int64 dpi,
        (Double Width, Double Height, Double TranslationX, Double TranslationY) boundingBox,
        Double maxWidthToHeight = 3,
        Double maxHeightToWidth = 1) {
        (Double width, Double height, Double translationX, Double translationY) = boundingBox;
        Double sizeFactor = dpi / 72.27;
        if (width > maxWidthToHeight * height) {
            translationY += (width / maxWidthToHeight - height) / 2 / sizeFactor;
            height = width / maxWidthToHeight;
        } else if (height > maxHeightToWidth * width) {
            translationX += (height / maxHeightToWidth - width) / 2 / sizeFactor;
            width = height / maxHeightToWidth;
        }

        return (width, height, translationX, translationY);
    }

    public String GetError(IReadOnlyList<String> log) {
        for (Int32 idx = 0; idx < log.Count; idx++) {
            String line = log[idx];
            if (line.Length >= 2 && line[..2] == "! ") {
                return String.Join("\n", log.Skip(idx).Take(2)) + "\n";
            }
        }

        return "Unknown TeX compilation error";
    }

    private static Int64[] ParseBoundingBox(String output) {
        Int32 colon = output.IndexOf(':');
        Int32 newline = output.IndexOf('\n');
        if (colon < 0 || newline <= colon) {
            throw new FormatException("Bounding box output has no value line.");
        }

        String[] parts = output.Substring(colon + 1, newline - colon - 1)
            .Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length < 4) {
            throw new FormatException("Bounding box has fewer than four values.");
        }

        Int64[] bounds = new Int64[4];
        for (Int32 index = 0; index < bounds.Length; index++) {
            if (!Int64.TryParse(parts[index], NumberStyles.Integer, CultureInfo.InvariantCulture, out bounds[index])) {
                throw new FormatException($"Bounding box value \"{parts[index]}\" is not an integer.");
            }
        }

        return bounds;
    }

    public void CompileDocument(
        String fileName,
        TeXEngine engine,
        Int64? userId = null,
        CancellationToken cancellationToken = default) {
        List<String> cmd = new() { engine.CommandName() };

        // Whitelist check (verbatim from the Python implementation).
        if (userId is not null && shell_escape_allowed_user_ids.Contains(userId.Value)) {
            cmd.Add("-shell-escape");
        } else {
            cmd.Add("-no-shell-escape");
        }

        cmd.AddRange(new[]
        {
            "-interaction=nonstopmode",
            "-halt-on-error",
            "-output-directory",
            "build",
            fileName,
        });

        try {
            _processRunner.Run(
                cmd[0],
                cmd.Skip(1).ToArray(),
                SAFE_ENV,
                timeout: TimeSpan.FromSeconds(16),
                cancellationToken: cancellationToken);
        } catch (Win32Exception) {
            throw new ValueException($"{engine.DisplayName()} is not installed or could not be started.");
        } catch (CalledProcessException) {
            String logFile = Path.Combine(
                "build",
                Path.GetFileNameWithoutExtension(fileName) + ".log");
            String msg;
            try {
                msg = GetError(File.ReadAllLines(logFile));
            } catch (Exception) {
                msg = "LaTeX compilation failed and log could not be read.";
            }

            logger.Debug(msg);
            throw new ValueException(msg);
        } catch (TimeoutExpiredException) {
            throw new ValueException($"{engine.DisplayName()} has likely hung up and had to be killed. Congratulations!");
        }
    }

    public void CropPdf(String sessionId, CancellationToken cancellationToken = default) {
        String pdfFile = $"build/expression_file_{sessionId}.pdf";
        String bbox;
        try {
            bbox = _processRunner.Run(
                "gs",
                new[] { "-dSAFER", "-q", "-dBATCH", "-dNOPAUSE", "-sDEVICE=bbox", pdfFile },
                SAFE_ENV,
                cancellationToken: cancellationToken);
        } catch (CalledProcessException) {
            throw new ValueException("Could not extract the bounding box of the generated PDF.");
        }

        Int64[] bounds;
        try {
            bounds = ParseBoundingBox(bbox);
        } catch (FormatException) {
            throw new ValueException("Could not parse bounding box! Empty expression?");
        }

        try {
            _processRunner.Run(
                "gs",
                new[]
                {
                    "-dSAFER",
                    "-o",
                    $"build/expression_file_cropped_{sessionId}.pdf",
                    "-sDEVICE=pdfwrite",
                    "-c",
                    $"[/CropBox [{bounds[0]} {bounds[1]} {bounds[2]} {bounds[3]}] /PAGES pdfmark",
                    "-f",
                    pdfFile,
                },
                SAFE_ENV,
                cancellationToken: cancellationToken);
        } catch (CalledProcessException) {
            throw new ValueException("Could not crop the generated PDF.");
        }
    }

    public void ConvertPdfToPng(
        Int64 dpi,
        String sessionId,
        (Double Width, Double Height, Double TranslationX, Double TranslationY) bbox,
        CancellationToken cancellationToken = default) {
        _processRunner.Run(
            "gs",
            new[]
            {
                "-dSAFER",
                "-o",
                $"build/expression_{sessionId}.png",
                $"-r{(Int64)dpi}",
                "-sDEVICE=pngalpha",
                $"-g{(Int64)bbox.Width}x{(Int64)bbox.Height}",
                "-dLastPage=1",
                "-c",
                $"<</Install {{{(Int64)bbox.TranslationX} {(Int64)bbox.TranslationY} translate}}>> setpagedevice",
                "-f",
                $"build/expression_file_{sessionId}.pdf",
            },
            SAFE_ENV,
            cancellationToken: cancellationToken);
    }

    public (MemoryStream ImageBinaryStream, MemoryStream? PdfBinaryStream) ConvertExpression(
        String expression,
        Int64 userId,
        String sessionId,
        Boolean returnPdf = false,
        CancellationToken cancellationToken = default) {
        String fileString;
        if (expression.Contains("\\documentclass")) {
            fileString = expression;
        } else {
            String preamble;
            try {
                preamble = _preambleManager.GetPreambleFromDatabase(userId);
                logger.Debug($"Preamble for userId {userId} found");
            } catch (KeyNotFoundException) {
                logger.Debug($"Preamble for userId {userId} not found, using default preamble");
                preamble = _preambleManager.GetDefaultPreamble();
            }

            fileString = preamble + "\n\\begin{document}\n" + expression + "\n\\end{document}";
        }

        String texPath = $"build/expression_file_{sessionId}.tex";
        File.WriteAllText(texPath, fileString);

        Int64 dpi = _userOptionsManager.GetDpiOption(userId);
        TeXEngine engine = _userOptionsManager.GetEngineOption(userId);

        try {
            CompileDocument(texPath, engine, userId, cancellationToken);

            String pdfPath = $"build/expression_file_{sessionId}.pdf";
            (Double Width, Double Height, Double TranslationX, Double TranslationY) bbox =
                ExtractBoundingBox(dpi, pdfPath, cancellationToken);
            bbox = this.CorrectBoundingBoxAspectRatio(dpi, bbox);
            ConvertPdfToPng(dpi, sessionId, bbox, cancellationToken);

            logger.Debug($"Generated image for {expression}");

            String pngPath = $"build/expression_{sessionId}.png";
            MemoryStream imageBinaryStream = new(File.ReadAllBytes(pngPath));

            if (returnPdf) {
                CropPdf(sessionId, cancellationToken);
                String croppedPdfPath = $"build/expression_file_cropped_{sessionId}.pdf";
                MemoryStream pdfBinaryStream = new(File.ReadAllBytes(croppedPdfPath));
                return (imageBinaryStream, pdfBinaryStream);
            }

            return (imageBinaryStream, null);
        } finally {
            foreach (String tempFile in Directory.GetFiles("build", $"*_{sessionId}.*")) {
                try {
                    File.Delete(tempFile);
                } catch (Exception err) when (err is IOException or UnauthorizedAccessException) {
                    // Python swallowed OSError here as well.
                }
            }
        }
    }
}
