namespace Mafesoft.Maui.PdfViewer.Platforms;

/// <summary>
/// Renderer built on <c>Windows.Data.Pdf</c>: native, no extra dependency.
/// </summary>
/// <remarks>
/// It loads the document from a file or a stream (passwords supported) and renders a page into a stream
/// at a given width. It does not expose the text, so search on Windows needs an alternative renderer.
/// </remarks>
internal sealed class WindowsPdfRenderer : IPdfPageRenderer
{
    public ValueTask<PdfDocumentInfo> OpenAsync(string localPath, string? password, CancellationToken cancellationToken)
        => throw new NotImplementedException("Arrives in 1.0.0.");

    public Size GetPageSize(int pageIndex)
        => throw new NotImplementedException("Arrives in 1.0.0.");

    public ValueTask<PdfPageImage> RenderPageAsync(int pageIndex, int widthPx, CancellationToken cancellationToken)
        => throw new NotImplementedException("Arrives in 1.0.0.");

    public ValueTask DisposeAsync() => default;
}
