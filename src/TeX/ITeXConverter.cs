namespace InXeLaTeXbot.TeX;

public interface ITeXConverter {
    (Double Width, Double Height, Double TranslationX, Double TranslationY) ExtractBoundingBox(
        Int64 dpi,
        String pathToPdf,
        CancellationToken cancellationToken = default);

    (Double Width, Double Height, Double TranslationX, Double TranslationY) CorrectBoundingBoxAspectRatio(
        Int64 dpi,
        (Double Width, Double Height, Double TranslationX, Double TranslationY) boundingBox,
        Double maxWidthToHeight = 3,
        Double maxHeightToWidth = 1);

    String GetError(IReadOnlyList<String> log);

    void CompileDocument(
        String fileName,
        TeXEngine engine,
        Int64? userId = null,
        CancellationToken cancellationToken = default);

    void CropPdf(String sessionId, CancellationToken cancellationToken = default);

    void ConvertPdfToPng(
        Int64 dpi,
        String sessionId,
        (Double Width, Double Height, Double TranslationX, Double TranslationY) bbox,
        CancellationToken cancellationToken = default);

    (MemoryStream ImageBinaryStream, MemoryStream? PdfBinaryStream) ConvertExpression(
        String expression,
        Int64 userId,
        String sessionId,
        Boolean returnPdf = false,
        CancellationToken cancellationToken = default);
}
