namespace InXeLaTeXbot;

public interface ITeXConverter {
    (Double Width, Double Height, Double TranslationX, Double TranslationY) ExtractBoundingBox(Int64 dpi, String pathToPdf);

    (Double Width, Double Height, Double TranslationX, Double TranslationY) CorrectBoundingBoxAspectRatio(
        Int64 dpi,
        (Double Width, Double Height, Double TranslationX, Double TranslationY) boundingBox,
        Double maxWidthToHeight = 3,
        Double maxHeightToWidth = 1);

    String GetError(IReadOnlyList<String> log);

    void CompileDocument(String fileName, TeXEngine engine, Int64? userId = null);

    void CropPdf(String sessionId);

    void ConvertPdfToPng(
        Int64 dpi,
        String sessionId,
        (Double Width, Double Height, Double TranslationX, Double TranslationY) bbox);

    (MemoryStream ImageBinaryStream, MemoryStream? PdfBinaryStream) ConvertExpression(
        String expression,
        Int64 userId,
        String sessionId,
        Boolean returnPdf = false);
}
