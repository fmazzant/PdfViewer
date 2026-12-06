using System.Diagnostics;
using Mafesoft.Maui.PdfViewer.Layout;
using Mafesoft.Maui.PdfViewer.Rendering;

namespace Mafesoft.Maui.PdfViewer;

/// <summary>
/// Draws the pages that fall inside the window: a white page with a thin border, the image of the page as soon as
/// it arrives (scaled while a sharper one is on its way), then the overlays, in PDF points.
/// </summary>
/// <remarks>
/// The drawable sits behind a native scroll view that only provides the scroll extent and the scrolling itself, so
/// a document of any length costs one canvas the size of the viewer.
/// </remarks>
internal sealed class PageDrawable : IDrawable
{
    private static readonly Color PageColor = Colors.White;
    private static readonly Color BorderColor = Color.FromArgb("#33000000");

    /// <summary>The pages laid out for the current size; nothing is drawn without it.</summary>
    public Viewport? Layout { get; set; }

    /// <summary>The size of every page, in PDF points, for the overlays.</summary>
    public IReadOnlyList<Size> PageSizes { get; set; } = [];

    /// <summary>The images of the pages around the window.</summary>
    public PageImageSet? Images { get; set; }

    /// <summary>The scroll offset: the top-left corner of the window, in content coordinates.</summary>
    public Point ScrollOffset { get; set; }

    /// <summary>The zoom passed to the overlays.</summary>
    public double Zoom { get; set; } = 1;

    /// <summary>The color around the pages.</summary>
    public Color Background { get; set; } = Color.FromArgb("#E6E6E6");

    /// <summary>The layers drawn over each page.</summary>
    public IEnumerable<IPdfPageOverlay> Overlays { get; set; } = [];

    /// <summary>The pages inside a window of the given size at the scroll offset, with their bounds on screen.</summary>
    public static IEnumerable<(int PageIndex, Rect Bounds)> PagesOnScreen(Viewport layout, Point scrollOffset, Size windowSize)
    {
        var window = new Rect(scrollOffset, windowSize);
        var (first, last) = layout.VisiblePages(window, nearby: 0);
        for (var index = first; index <= last; index++)
        {
            var page = layout.Pages[index];
            if (page.IntersectsWith(window))
            {
                yield return (index, page.Offset(-scrollOffset.X, -scrollOffset.Y));
            }
        }
    }

    /// <inheritdoc />
    public void Draw(ICanvas canvas, RectF dirtyRect)
    {
        canvas.FillColor = Background;
        canvas.FillRectangle(dirtyRect);

        if (Layout is not { } layout)
        {
            return;
        }

        var window = new Size(dirtyRect.Right, dirtyRect.Bottom);
        foreach (var (pageIndex, bounds) in PagesOnScreen(layout, ScrollOffset, window))
        {
            DrawPage(canvas, pageIndex, bounds);
        }
    }

    private void DrawPage(ICanvas canvas, int pageIndex, Rect bounds)
    {
        var x = (float)bounds.X;
        var y = (float)bounds.Y;
        var width = (float)bounds.Width;
        var height = (float)bounds.Height;

        canvas.FillColor = PageColor;
        canvas.FillRectangle(x, y, width, height);

        if (Images?.Get(pageIndex) is { } image)
        {
            canvas.DrawImage(image.Image, x, y, width, height);
        }

        canvas.StrokeColor = BorderColor;
        canvas.StrokeSize = 1;
        canvas.DrawRectangle(x, y, width, height);

        if (pageIndex < PageSizes.Count && PageSizes[pageIndex] is { Width: > 0, Height: > 0 } pageSize)
        {
            DrawOverlays(canvas, pageIndex, pageSize, bounds);
        }
    }

    private void DrawOverlays(ICanvas canvas, int pageIndex, Size pageSize, Rect bounds)
    {
        PdfPageContext? context = null;
        foreach (var overlay in Overlays)
        {
            context ??= new PdfPageContext(pageIndex, pageSize, Zoom);
            canvas.SaveState();
            try
            {
                canvas.Translate((float)bounds.X, (float)bounds.Y);
                canvas.Scale((float)(bounds.Width / pageSize.Width), (float)(bounds.Height / pageSize.Height));
                canvas.ClipRectangle(0, 0, (float)pageSize.Width, (float)pageSize.Height);
                overlay.Draw(canvas, context);
            }
            catch (Exception exception)
            {
                // One broken overlay must not take the pages with it.
                Trace.TraceError($"PdfViewer: the overlay {overlay.GetType().Name} failed on page {pageIndex + 1}: {exception}");
            }
            finally
            {
                canvas.RestoreState();
            }
        }
    }
}
