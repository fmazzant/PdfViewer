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

    private Viewport(Rect[] pages, Size contentSize, Size windowSize, double spacing, bool horizontal, bool paged)
    {
        IsPaged = paged;
        _pages = pages;
        ContentSize = contentSize;
        WindowSize = windowSize;
        Spacing = spacing;
        _horizontal = horizontal;
    }

    /// <summary>The bounds of each page at zoom 1, in device-independent units.</summary>
    public IReadOnlyList<Rect> Pages => _pages;

    /// <summary>The size of the whole scrollable content at zoom 1.</summary>
    public Size ContentSize { get; }

    /// <summary>The size of the viewer the pages were laid out for.</summary>
    public Size WindowSize { get; }

    /// <summary>The space between pages.</summary>
    public double Spacing { get; }

    /// <summary>True when pages are side by side and the content scrolls horizontally.</summary>
    public bool IsHorizontal => _horizontal;

    /// <summary>
    /// True in <see cref="PdfScrollMode.SinglePage"/>: each page sits, whole and centered, in a slot as wide as the
    /// viewer, so the page at offset <c>i × width</c> is the only one on screen.
    /// </summary>
    public bool IsPaged { get; }

    /// <summary>The largest scroll offset along the scroll axis at zoom 1; 0 when the whole content fits in the viewer.</summary>
    public double MaxOffset => MaxOffsetAt(1);

    /// <summary>The largest scroll offset along the scroll axis at a zoom factor.</summary>
    public double MaxOffsetAt(double zoom) => Math.Max(0, _horizontal
        ? (ContentSize.Width * zoom) - WindowSize.Width
        : (ContentSize.Height * zoom) - WindowSize.Height);

    /// <summary>The size of the scrollable content at a zoom factor.</summary>
    public Size ContentSizeAt(double zoom) => new(ContentSize.Width * zoom, ContentSize.Height * zoom);

    /// <summary>
    /// Where the content starts in the viewer at a zoom factor: content smaller than the viewer, zoomed out below
    /// the fit, is centered.
    /// </summary>
    public Point OriginAt(double zoom) => new(
        Math.Max(0, (WindowSize.Width - (ContentSize.Width * zoom)) / 2),
        Math.Max(0, (WindowSize.Height - (ContentSize.Height * zoom)) / 2));

    /// <summary>Keeps a scroll offset, on both axes, within the content at a zoom factor.</summary>
    public Point ClampOffset(Point offset, double zoom) => new(
        Math.Clamp(offset.X, 0, Math.Max(0, (ContentSize.Width * zoom) - WindowSize.Width)),
        Math.Clamp(offset.Y, 0, Math.Max(0, (ContentSize.Height * zoom) - WindowSize.Height)));

    /// <summary>
    /// The scroll offset after zooming from one factor to another, so that the content under <paramref name="anchor"/>,
    /// a point of the viewer such as the center of a pinch, stays under it.
    /// </summary>
    /// <param name="offset">The scroll offset at <paramref name="from"/>.</param>
    /// <param name="anchor">The point that does not move, in viewer coordinates.</param>
    /// <param name="from">The zoom before.</param>
    /// <param name="to">The zoom after.</param>
    /// <param name="clamp">Keeps the result within the content; a pinch in progress is free to go past the edges.</param>
    public Point Rezoom(Point offset, Point anchor, double from, double to, bool clamp = true)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(from);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(to);
        var before = OriginAt(from);
        var after = OriginAt(to);
        var result = new Point(
            ((offset.X - before.X + anchor.X) / from * to) - anchor.X + after.X,
            ((offset.Y - before.Y + anchor.Y) / from * to) - anchor.Y + after.Y);
        return clamp ? ClampOffset(result, to) : result;
    }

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
        var paged = scrollMode == PdfScrollMode.SinglePage;
        if (paged)
        {
            fitMode = PdfFitMode.Page;
        }

        var pages = new Rect[pageSizes.Count];
        double position = spacing;   // along the scroll axis
        double crossExtent = 0;       // across it

        for (var i = 0; i < pageSizes.Count; i++)
        {
            var page = pageSizes[i];
            var boxWidth = Math.Max(0, available.Width - (horizontal && !paged ? 0 : 2 * spacing));
            var boxHeight = Math.Max(0, available.Height - (horizontal ? 2 * spacing : 0));

            var scale = fitMode == PdfFitMode.Width || page.Height <= 0
                ? (page.Width > 0 ? boxWidth / page.Width : 0)
                : Math.Min(page.Width > 0 ? boxWidth / page.Width : 0, boxHeight / page.Height);

            var size = new Size(page.Width * scale, page.Height * scale);

            if (paged)
            {
                // One slot per page, as wide as the viewer: swiping by one width shows the next page alone.
                var slot = i * available.Width;
                var y = spacing + Math.Max(0, (boxHeight - size.Height) / 2);
                pages[i] = new Rect(slot + ((available.Width - size.Width) / 2), y, size.Width, size.Height);
                position = slot + available.Width;
                crossExtent = Math.Max(crossExtent, y + size.Height + spacing);
            }
            else if (horizontal)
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

        if (paged && pages.Length == 0)
        {
            content = available;
        }

        return new Viewport(pages, content, available, spacing, horizontal, paged);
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

    /// <summary>True when both lay out the same pages at the same places, for the same window.</summary>
    public bool SameAs(Viewport other)
        => other._horizontal == _horizontal
            && other.IsPaged == IsPaged
            && other.WindowSize == WindowSize
            && other.Spacing == Spacing
            && other.ContentSize == ContentSize
            && other._pages.AsSpan().SequenceEqual(_pages);

    /// <summary>
    /// The scroll offset along the scroll axis that shows a page from its start, with the spacing before it, within
    /// the content at a zoom factor.
    /// </summary>
    public double OffsetOf(int pageIndex, double zoom = 1)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(pageIndex);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(pageIndex, _pages.Length);
        var start = IsPaged ? pageIndex * WindowSize.Width : Start(_pages[pageIndex]) - Spacing;
        return Math.Clamp(start * zoom, 0, MaxOffsetAt(zoom));
    }

    /// <summary>
    /// The current page at a scroll offset: the first page at the start of the content, the last one at its end,
    /// otherwise the page that takes most of the window (the earlier one on a tie). -1 when there are no pages.
    /// </summary>
    /// <param name="offset">The scroll offset along the scroll axis, at <paramref name="zoom"/>.</param>
    /// <param name="zoom">The zoom factor.</param>
    public int CurrentPageAt(double offset, double zoom = 1)
    {
        if (_pages.Length == 0)
        {
            return -1;
        }

        if (offset <= 0)
        {
            return 0;
        }

        if (offset >= MaxOffsetAt(zoom) - 0.5)
        {
            return _pages.Length - 1;
        }

        var end = (offset + (_horizontal ? WindowSize.Width : WindowSize.Height)) / zoom;
        offset /= zoom;
        var best = FirstEndingAfter(offset);
        var bestShown = 0d;
        for (var index = best; index < _pages.Length && Start(_pages[index]) < end; index++)
        {
            var shown = Math.Min(End(_pages[index]), end) - Math.Max(Start(_pages[index]), offset);
            if (shown > bestShown)
            {
                best = index;
                bestShown = shown;
            }
        }

        return best;
    }

    /// <summary>
    /// Where the window starts, as a page and a fraction of it, to scroll to the same place after the pages are
    /// laid out again, e.g. when the device rotates.
    /// </summary>
    public (int PageIndex, double Fraction) AnchorAt(double offset, double zoom = 1)
    {
        if (_pages.Length == 0)
        {
            return (0, 0);
        }

        offset /= zoom;

        var index = FirstEndingAfter(offset);
        var page = _pages[index];
        var extent = End(page) - Start(page);
        return (index, extent > 0 ? Math.Clamp((offset - Start(page)) / extent, -1, 1) : 0);
    }

    /// <summary>The scroll offset of an anchor returned by <see cref="AnchorAt"/>, within the content at a zoom factor.</summary>
    public double OffsetOfAnchor(int pageIndex, double fraction, double zoom = 1)
    {
        if (_pages.Length == 0)
        {
            return 0;
        }

        var page = _pages[Math.Clamp(pageIndex, 0, _pages.Length - 1)];
        return Math.Clamp((Start(page) + (fraction * (End(page) - Start(page)))) * zoom, 0, MaxOffsetAt(zoom));
    }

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
