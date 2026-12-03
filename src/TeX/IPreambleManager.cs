namespace InXeLaTeXbot.TeX;

public interface IPreambleManager {
    String GetDefaultPreamble();

    String GetPreambleFromDatabase(Int64 preambleId);

    void PutPreambleToDatabase(Int64 preambleId, String preamble);

    String? GetError(IReadOnlyList<String> log);

    (Boolean Valid, String ErrorMessage) ValidatePreamble(
        String preamble,
        TeXEngine engine,
        CancellationToken cancellationToken = default);
}
