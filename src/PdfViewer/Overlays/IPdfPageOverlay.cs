namespace Mafesoft.Maui.PdfViewer;

/// <summary>
/// A layer drawn on top of a page: watermarks, search highlights and, later, annotations.
/// Add it to <see cref="PdfViewer.Overlays"/>.
/// </summary>
/// <example>
/// <code>Viewer.Overlays.Add(new WatermarkOverlay("DRAFT"));</code>
/// </example>
public interface IPdfPageOverlay
{
    /// <summary>Draws on a page. The canvas is already transformed: coordinates are in PDF points.</summary>
    void Draw(ICanvas canvas, PdfPageContext page);
}

/// <summary>The page an overlay draws on.</summary>
/// <param name="PageIndex">The page, starting from 0.</param>
/// <param name="PageSize">The size of the page, in PDF points.</param>
/// <param name="Zoom">The current zoom factor, e.g. to keep a stroke width constant on screen.</param>
public sealed record PdfPageContext(int PageIndex, Size PageSize, double Zoom);
