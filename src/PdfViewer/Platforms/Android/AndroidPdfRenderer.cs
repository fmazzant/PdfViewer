namespace Mafesoft.Maui.PdfViewer.Platforms.Android;

/// <summary>
/// Renderer built on <c>android.graphics.pdf.PdfRenderer</c>: native, no extra dependency.
/// </summary>
/// <remarks>
/// The system renderer needs a seekable file, keeps one page open at a time and is not thread-safe;
/// before Android 15 it cannot open password-protected documents (reported as
/// <see cref="PdfLoadFailedReason.NotSupported"/>).
/// </remarks>
internal sealed class AndroidPdfRenderer : IPdfPageRenderer
{
    public ValueTask<PdfDocumentInfo> OpenAsync(string localPath, string? password, CancellationToken cancellationToken)
        => throw new NotImplementedException("Arrives in 1.0.0.");

    public Size GetPageSize(int pageIndex)
        => throw new NotImplementedException("Arrives in 1.0.0.");

    public ValueTask<PdfPageImage> RenderPageAsync(int pageIndex, int widthPx, CancellationToken cancellationToken)
        => throw new NotImplementedException("Arrives in 1.0.0.");

    public ValueTask DisposeAsync() => default;
}
