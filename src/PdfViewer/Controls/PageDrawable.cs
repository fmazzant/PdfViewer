using System.Diagnostics;
using Mafesoft.Maui.PdfViewer.Layout;
using Mafesoft.Maui.PdfViewer.Rendering;

namespace Mafesoft.Maui.PdfViewer;

/// <summary>
/// Draws the pages that fall inside the window: a white page with a thin border, the image of the page as soon as
/// it arrives (scaled while a sharper one is on its way, as during a pinch), then the overlays, in PDF points.
/// </summary>
/// <remarks>
/// <para>
/// The drawable sits behind a native scroll view that only provides the scroll extent and the scrolling itself, so
/// a document of any length costs one canvas the size of the viewer.
/// </para>
/// <para>
/// Night mode inverts the colors of each page while drawing: a white fill in <see cref="BlendMode.Difference"/>
/// over the page, so it needs no new rendering. Overlays are drawn after it and keep their colors.
/// </para>
/// </remarks>
internal sealed class PageDrawable : IDrawable
{
    internal static readonly Color DayBackground = Color.FromArgb("#555555");
    internal static readonly Color NightBackground = Color.FromArgb("#1E1E1E");
    private static readonly Color DayBorder = Color.FromArgb("#33000000");
    private static readonly Color NightBorder = Color.FromArgb("#33FFFFFF");
    private static readonly Color NightPlaceholder = Colors.Black;
    private static readonly Color PageShadow = Color.FromArgb("#66000000");

    /// <summary>The pages laid out for the current size; nothing is drawn without it.</summary>
    public Viewport? Layout { get; set; }

    /// <summary>The size of every page, in PDF points, for the overlays.</summary>
    public IReadOnlyList<Size> PageSizes { get; set; } = [];

    /// <summary>The images of the pages around the window.</summary>
    public PageImageSet? Images { get; set; }

    /// <summary>The scroll offset: the top-left corner of the window, in the zoomed content.</summary>
    public Point ScrollOffset { get; set; }

    /// <summary>The zoom the pages are drawn at; during a pinch, ahead of the viewer's own.</summary>
    public double Zoom { get; set; } = 1;

    /// <summary>The color around the pages by day.</summary>
    public Color Background { get; set; } = DayBackground;

    /// <summary>The color around the pages at night.</summary>
    public Color NightBackgroundColor { get; set; } = NightBackground;

    /// <summary>Fills the space around the pages; off when an image behind the canvas shows through.</summary>
    public bool FillsBackground { get; set; } = true;

    /// <summary>Draws a soft shadow under each page, so that it seems to lie on the background.</summary>
    public bool CastsShadow { get; set; }

    /// <summary>Inverts the colors of the pages and darkens the space around them.</summary>
    public bool NightMode { get; set; }

    /// <summary>The page drawn with a frame around it, such as the current page among the thumbnails; -1 for none.</summary>
    public int HighlightedPage { get; set; } = -1;

    /// <summary>The color of the frame around <see cref="HighlightedPage"/>.</summary>
    public Color HighlightColor { get; set; } = Color.FromArgb("#1E88E5");

    /// <summary>The layers drawn over each page.</summary>
    public IEnumerable<IPdfPageOverlay> Overlays { get; set; } = [];

    /// <summary>
    /// The window in layout coordinates (zoom 1) for a scroll offset and a zoom, and the offset of the content on
    /// screen, which is the scroll offset less the margin of content smaller than the viewer.
    /// </summary>
    public static (Rect Window, Point Shown) WindowAt(Viewport layout, Point scrollOffset, Size windowSize, double zoom)
    {
        var origin = layout.OriginAt(zoom);
        var shown = new Point(scrollOffset.X - origin.X, scrollOffset.Y - origin.Y);
        return (new Rect(shown.X / zoom, shown.Y / zoom, windowSize.Width / zoom, windowSize.Height / zoom), shown);
    }

    /// <summary>The pages inside a window of the given size at the scroll offset and zoom, with their bounds on screen.</summary>
    public static IEnumerable<(int PageIndex, Rect Bounds)> PagesOnScreen(Viewport layout, Point scrollOffset, Size windowSize, double zoom = 1)
    {
        var (window, shown) = WindowAt(layout, scrollOffset, windowSize, zoom);
        var (first, last) = layout.VisiblePages(window, nearby: 0);
        for (var index = first; index <= last; index++)
        {
            var page = layout.Pages[index];
            if (page.IntersectsWith(window))
            {
                yield return (index, new Rect(
                    (page.X * zoom) - shown.X,
                    (page.Y * zoom) - shown.Y,
                    page.Width * zoom,
                    page.Height * zoom));
            }
        }
    }

    /// <inheritdoc />
    public void Draw(ICanvas canvas, RectF dirtyRect)
    {
        if (FillsBackground)
        {
            canvas.FillColor = NightMode ? NightBackgroundColor : Background;
            canvas.FillRectangle(dirtyRect);
        }

        if (Layout is not { } layout)
        {
            return;
        }

        var window = new Size(dirtyRect.Right, dirtyRect.Bottom);
        foreach (var (pageIndex, bounds) in PagesOnScreen(layout, ScrollOffset, window, Zoom))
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

        if (CastsShadow)
        {
            // The paper alone casts it: the image drawn over it stays sharp.
            canvas.SaveState();
            canvas.SetShadow(new SizeF(0, 2), 6, PageShadow);
            canvas.FillColor = NightMode ? NightPlaceholder : Colors.White;
            canvas.FillRectangle(x, y, width, height);
            canvas.RestoreState();
        }

        if (Images?.Get(pageIndex) is { } image)
        {
            canvas.FillColor = Colors.White;
            canvas.FillRectangle(x, y, width, height);
            canvas.DrawImage(image.Image, x, y, width, height);

            if (NightMode)
            {
                // White minus each pixel: black text on white paper becomes light text on black.
                canvas.SaveState();
                canvas.BlendMode = BlendMode.Difference;
                canvas.FillColor = Colors.White;
                canvas.FillRectangle(x, y, width, height);
                canvas.RestoreState();
            }
        }
        else
        {
            canvas.FillColor = NightMode ? NightPlaceholder : Colors.White;
            canvas.FillRectangle(x, y, width, height);
        }

        if (pageIndex == HighlightedPage)
        {
            canvas.StrokeColor = HighlightColor;
            canvas.StrokeSize = 3;
            canvas.DrawRectangle(x - 2.5f, y - 2.5f, width + 5, height + 5);
        }
        else
        {
            canvas.StrokeColor = NightMode ? NightBorder : DayBorder;
            canvas.StrokeSize = 1;
            canvas.DrawRectangle(x, y, width, height);
        }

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
