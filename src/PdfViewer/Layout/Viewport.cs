namespace Mafesoft.Maui.PdfViewer.Layout;

/// <summary>
/// The position of every page, computed from the page sizes alone, without rendering anything.
/// The scroll extent is right from the first frame, even for documents with thousands of pages,
/// and pages of different formats (A4, A3, landscape) are laid out naturally.
/// </summary>
internal sealed class Viewport
{
    private readonly Rect[] _pages;
    private readonly bool _horizontal;

    private Viewport(Rect[] pages, Size contentSize, bool horizontal)
    {
        _pages = pages;
        ContentSize = contentSize;
        _horizontal = horizontal;
    }

    /// <summary>The bounds of each page at zoom 1, in device-independent units.</summary>
    public IReadOnlyList<Rect> Pages => _pages;

    /// <summary>The size of the whole scrollable content at zoom 1.</summary>
    public Size ContentSize { get; }

    /// <summary>Lays out the pages.</summary>
    /// <param name="pageSizes">The size of each page, in PDF points.</param>
    /// <param name="available">The size of the viewer.</param>
    /// <param name="spacing">The space between pages, and around the first and the last one.</param>
    /// <param name="scrollMode">Pages one below the other, or side by side.</param>
    /// <param name="fitMode">Each page fills the width of the viewer, or fits in it entirely.</param>
    public static Viewport Create(IReadOnlyList<Size> pageSizes, Size available, double spacing, PdfScrollMode scrollMode, PdfFitMode fitMode)
    {
        ArgumentNullException.ThrowIfNull(pageSizes);
        if (available.Width <= 0 || available.Height <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(available), "The viewer must have a positive size.");
        }

        spacing = Math.Max(0, spacing);
        var horizontal = scrollMode != PdfScrollMode.Vertical;

        // Single page mode shows one whole page per screen.
        if (scrollMode == PdfScrollMode.SinglePage)
        {
            fitMode = PdfFitMode.Page;
        }

        var pages = new Rect[pageSizes.Count];
        double position = spacing;   // along the scroll axis
        double crossExtent = 0;       // across it

        for (var i = 0; i < pageSizes.Count; i++)
        {
            var page = pageSizes[i];
            var boxWidth = Math.Max(0, available.Width - (horizontal ? 0 : 2 * spacing));
            var boxHeight = Math.Max(0, available.Height - (horizontal ? 2 * spacing : 0));

            var scale = fitMode == PdfFitMode.Width || page.Height <= 0
                ? (page.Width > 0 ? boxWidth / page.Width : 0)
                : Math.Min(page.Width > 0 ? boxWidth / page.Width : 0, boxHeight / page.Height);

            var size = new Size(page.Width * scale, page.Height * scale);

            if (horizontal)
            {
                var y = spacing + Math.Max(0, (boxHeight - size.Height) / 2);
                pages[i] = new Rect(position, y, size.Width, size.Height);
                position += size.Width + spacing;
                crossExtent = Math.Max(crossExtent, y + size.Height + spacing);
            }
            else
            {
                var x = spacing + Math.Max(0, (boxWidth - size.Width) / 2);
                pages[i] = new Rect(x, position, size.Width, size.Height);
                position += size.Height + spacing;
                crossExtent = Math.Max(crossExtent, x + size.Width + spacing);
            }
        }

        var content = horizontal
            ? new Size(position, Math.Max(crossExtent, available.Height))
            : new Size(Math.Max(crossExtent, available.Width), position);

        return new Viewport(pages, content, horizontal);
    }

    /// <summary>
    /// The pages that intersect the visible window, plus <paramref name="nearby"/> pages on each side
    /// to render ahead of scrolling. Returns an empty range when there are no pages.
    /// </summary>
    /// <param name="window">The visible area, in content coordinates at zoom 1.</param>
    /// <param name="nearby">How many extra pages to include before and after.</param>
    public (int First, int Last) VisiblePages(Rect window, int nearby = 1)
    {
        if (_pages.Length == 0)
        {
            return (0, -1);
        }

        var start = _horizontal ? window.Left : window.Top;
        var end = _horizontal ? window.Right : window.Bottom;

        var first = FirstEndingAfter(start);
        var last = first;
        while (last + 1 < _pages.Length && Start(_pages[last + 1]) < end)
        {
            last++;
        }

        return (Math.Max(0, first - nearby), Math.Min(_pages.Length - 1, last + nearby));
    }

    /// <summary>The page shown at a scroll offset: the first one whose end is past the offset.</summary>
    public int PageAt(double offset) => _pages.Length == 0 ? -1 : FirstEndingAfter(offset);

    private double Start(Rect r) => _horizontal ? r.Left : r.Top;

    private double End(Rect r) => _horizontal ? r.Right : r.Bottom;

    // Binary search: pages are sorted along the scroll axis.
    private int FirstEndingAfter(double offset)
    {
        int lo = 0, hi = _pages.Length - 1;
        while (lo < hi)
        {
            var mid = (lo + hi) / 2;
            if (End(_pages[mid]) <= offset)
            {
                lo = mid + 1;
            }
            else
            {
                hi = mid;
            }
        }

        return lo;
    }
}
