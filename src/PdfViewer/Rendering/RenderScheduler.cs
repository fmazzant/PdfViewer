namespace Mafesoft.Maui.PdfViewer.Rendering;

/// <summary>Priority of a render request: lower values run first.</summary>
internal enum RenderPriority
{
    /// <summary>A page on screen.</summary>
    Visible = 0,

    /// <summary>A page next to the visible ones, rendered ahead of scrolling.</summary>
    Nearby = 1,

    /// <summary>A thumbnail.</summary>
    Thumbnail = 2,
}

/// <summary>
/// Priority queue in front of the renderer: visible pages first, then their neighbors, then thumbnails.
/// Requests that become useless during a fast scroll are cancelled. One worker per document.
/// </summary>
internal sealed class RenderScheduler(IPdfPageRenderer renderer)
{
    public IPdfPageRenderer Renderer { get; } = renderer;

    public ValueTask<PdfPageImage> RenderAsync(int pageIndex, int widthPx, RenderPriority priority, CancellationToken cancellationToken)
        => throw new NotImplementedException("Arrives in 1.0.0.");
}
