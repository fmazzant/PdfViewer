#if IOS || MACCATALYST
namespace Mafesoft.Maui.PdfViewer.Platforms;

/// <summary>
/// Renderer built on PDFKit (<c>PDFDocument</c>, <c>PDFPage</c>), shared by iOS and Mac Catalyst
/// (it lives outside <c>Platforms/</c> so both targets compile it):
/// native, no extra dependency. Only the drawing is used, not <c>PDFView</c>, so the experience
/// stays the one of the shared engine.
/// </summary>
internal sealed class PdfKitRenderer : IPdfPageRenderer
{
    public ValueTask<PdfDocumentInfo> OpenAsync(string localPath, string? password, CancellationToken cancellationToken)
        => throw new NotImplementedException("Arrives in 1.0.0.");

    public Size GetPageSize(int pageIndex)
        => throw new NotImplementedException("Arrives in 1.0.0.");

    public ValueTask<PdfPageImage> RenderPageAsync(int pageIndex, int widthPx, CancellationToken cancellationToken)
        => throw new NotImplementedException("Arrives in 1.0.0.");

    public ValueTask DisposeAsync() => default;
}
#endif
