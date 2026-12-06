using Mafesoft.Maui.PdfViewer.Layout;

namespace PdfViewer.Tests;

public class ViewportTests
{
    private static readonly Size A4 = new(595, 842);
    private static readonly Size A4Landscape = new(842, 595);

    [Fact]
    public void Vertical_fit_width_stacks_pages_with_spacing()
    {
        var viewport = Viewport.Create([A4, A4], new Size(416, 800), spacing: 8, PdfScrollMode.Vertical, PdfFitMode.Width);

        // 416 - 2 * 8 = 400 wide; 842 * 400 / 595 high
        var height = 842 * 400d / 595;
        var first = viewport.Pages[0];
        Assert.Equal(8, first.Left, 6);
        Assert.Equal(8, first.Top, 6);
        Assert.Equal(400, first.Width, 6);
        Assert.Equal(height, first.Height, 6);
        Assert.Equal(8 + height + 8, viewport.Pages[1].Top, 6);
        Assert.Equal(8 + 2 * (height + 8), viewport.ContentSize.Height, 6);
    }

    [Fact]
    public void Mixed_formats_keep_their_aspect_ratio()
    {
        var viewport = Viewport.Create([A4, A4Landscape], new Size(416, 800), spacing: 8, PdfScrollMode.Vertical, PdfFitMode.Width);

        Assert.Equal(400, viewport.Pages[1].Width, 6);
        Assert.Equal(595 * 400d / 842, viewport.Pages[1].Height, 6);
    }

    [Fact]
    public void Fit_page_centers_the_page_across_the_scroll_axis()
    {
        var viewport = Viewport.Create([A4], new Size(800, 400), spacing: 0, PdfScrollMode.Vertical, PdfFitMode.Page);

        var page = viewport.Pages[0];
        Assert.Equal(400, page.Height, 6);
        Assert.Equal((800 - page.Width) / 2, page.Left, 6);
    }

    [Fact]
    public void Horizontal_mode_lays_pages_side_by_side()
    {
        var viewport = Viewport.Create([A4, A4, A4], new Size(400, 800), spacing: 10, PdfScrollMode.Horizontal, PdfFitMode.Width);

        Assert.True(viewport.Pages[1].Left > viewport.Pages[0].Right);
        Assert.Equal(viewport.Pages[0].Top, viewport.Pages[2].Top);
    }

    [Fact]
    public void Visible_pages_include_neighbors()
    {
        var pages = Enumerable.Repeat(A4, 1000).ToArray();
        var viewport = Viewport.Create(pages, new Size(416, 800), spacing: 8, PdfScrollMode.Vertical, PdfFitMode.Width);
        var top = viewport.Pages[500].Top;

        var (first, last) = viewport.VisiblePages(new Rect(0, top, 416, 800), nearby: 1);

        Assert.Equal(499, first);
        Assert.Equal(502, last);   // 500 and 501 are on screen
        Assert.Equal(500, viewport.PageAt(top));
    }

    [Fact]
    public void Visible_pages_are_clamped_to_the_document()
    {
        var viewport = Viewport.Create([A4, A4], new Size(416, 800), spacing: 8, PdfScrollMode.Vertical, PdfFitMode.Width);

        Assert.Equal((0, 1), viewport.VisiblePages(new Rect(0, 0, 416, 800), nearby: 2));
    }

    [Fact]
    public void Empty_document_has_no_visible_pages()
    {
        var viewport = Viewport.Create([], new Size(416, 800), spacing: 8, PdfScrollMode.Vertical, PdfFitMode.Width);

        Assert.Equal((0, -1), viewport.VisiblePages(new Rect(0, 0, 416, 800)));
        Assert.Equal(-1, viewport.PageAt(0));
    }

    private static Viewport Document(int pages, Size page, Size window, PdfFitMode fit = PdfFitMode.Width)
        => Viewport.Create(Enumerable.Repeat(page, pages).ToArray(), window, spacing: 8, PdfScrollMode.Vertical, fit);

    [Fact]
    public void The_offset_of_a_page_shows_it_with_the_spacing_before_it()
    {
        var viewport = Document(20, A4, new Size(416, 800));

        Assert.Equal(0, viewport.OffsetOf(0));
        Assert.Equal(viewport.Pages[3].Top - 8, viewport.OffsetOf(3), 6);
        Assert.Equal(viewport.ContentSize.Height - 800, viewport.MaxOffset, 6);
        Assert.Equal(viewport.MaxOffset, viewport.OffsetOf(19), 6);
    }

    [Fact]
    public void A_document_that_fits_does_not_scroll()
    {
        var viewport = Document(1, A4Landscape, new Size(416, 800));

        Assert.Equal(0, viewport.MaxOffset);
        Assert.Equal(0, viewport.OffsetOf(0));
        Assert.Equal(0, viewport.CurrentPageAt(0));
    }

    [Fact]
    public void The_current_page_is_the_one_that_takes_most_of_the_window()
    {
        var viewport = Document(20, A4, new Size(416, 800));

        Assert.Equal(0, viewport.CurrentPageAt(0));
        Assert.Equal(5, viewport.CurrentPageAt(viewport.OffsetOf(5)));

        // 166 units of page 5 are left on screen, page 6 is whole.
        Assert.Equal(6, viewport.CurrentPageAt(viewport.Pages[5].Top + 400));
        Assert.Equal(19, viewport.CurrentPageAt(viewport.MaxOffset));
    }

    [Fact]
    public void Of_two_whole_pages_on_screen_the_first_one_is_current()
    {
        // Landscape pages: almost three fit in the window.
        var viewport = Document(20, A4Landscape, new Size(416, 800));

        Assert.Equal(3, viewport.CurrentPageAt(viewport.OffsetOf(3)));
    }

    [Fact]
    public void An_anchor_finds_the_same_place_after_a_new_layout()
    {
        var portrait = Document(20, A4, new Size(416, 800));
        var offset = portrait.Pages[10].Top + portrait.Pages[10].Height / 4;

        var (page, fraction) = portrait.AnchorAt(offset);
        var landscape = Document(20, A4, new Size(816, 400));

        Assert.Equal(10, page);
        Assert.Equal(0.25, fraction, 6);
        Assert.Equal(landscape.Pages[10].Top + landscape.Pages[10].Height / 4, landscape.OffsetOfAnchor(page, fraction), 6);
    }

    [Fact]
    public void Two_layouts_of_the_same_pages_for_the_same_window_are_the_same()
    {
        var viewport = Document(5, A4, new Size(416, 800));

        Assert.True(viewport.SameAs(Document(5, A4, new Size(416, 800))));
        Assert.False(viewport.SameAs(Document(5, A4, new Size(416, 801))));
        Assert.False(viewport.SameAs(Document(6, A4, new Size(416, 800))));
        Assert.False(Document(5, A4, new Size(816, 400)).SameAs(Document(5, A4, new Size(816, 400), PdfFitMode.Page)));
    }

    [Fact]
    public void Zooming_keeps_the_content_under_the_anchor()
    {
        var viewport = Document(20, A4, new Size(416, 800));

        var offset = viewport.Rezoom(new Point(0, 1000), new Point(208, 400), from: 1, to: 2);

        // The point under the anchor was (208, 1400) at zoom 1: (416, 2800) at zoom 2, still at (208, 400) on screen.
        Assert.Equal(new Point(208, 2400), offset);
        Assert.Equal(new Point(0, 1000), viewport.Rezoom(offset, new Point(208, 400), from: 2, to: 1));
    }

    [Fact]
    public void Zooming_stays_within_the_content_unless_asked_not_to()
    {
        var viewport = Document(20, A4, new Size(416, 800));

        Assert.Equal(new Point(0, 0), viewport.Rezoom(new Point(0, 0), new Point(400, 10), from: 2, to: 1));
        Assert.True(viewport.Rezoom(new Point(0, 0), new Point(400, 10), from: 2, to: 1, clamp: false).X < 0);
        var clamped = viewport.ClampOffset(new Point(1000, 1e9), 2);
        Assert.Equal(416, clamped.X, 6);
        Assert.Equal(viewport.MaxOffsetAt(2), clamped.Y, 6);
    }

    [Fact]
    public void Content_smaller_than_the_viewer_is_centered()
    {
        var viewport = Document(1, A4, new Size(416, 800));

        Assert.Equal(new Point(0, (800 - viewport.ContentSize.Height) / 2), viewport.OriginAt(1));
        Assert.Equal(104, viewport.OriginAt(0.5).X, 6);
        Assert.Equal(Point.Zero, viewport.OriginAt(2));
    }

    [Fact]
    public void Offsets_and_the_current_page_follow_the_zoom()
    {
        var viewport = Document(20, A4, new Size(416, 800));

        Assert.Equal(2 * (viewport.Pages[5].Top - 8), viewport.OffsetOf(5, zoom: 2), 6);
        Assert.Equal(5, viewport.CurrentPageAt(viewport.OffsetOf(5, zoom: 2), zoom: 2));
        Assert.Equal(19, viewport.CurrentPageAt(viewport.MaxOffsetAt(2), zoom: 2));
        Assert.Equal(viewport.ContentSize.Height * 2, viewport.ContentSizeAt(2).Height, 6);

        var (page, fraction) = viewport.AnchorAt(2 * (viewport.Pages[7].Top + 100), zoom: 2);
        Assert.Equal(7, page);
        Assert.Equal(3 * (viewport.Pages[7].Top + 100), viewport.OffsetOfAnchor(page, fraction, zoom: 3), 6);
    }

    [Fact]
    public void Single_page_mode_puts_each_page_alone_in_a_slot_as_wide_as_the_viewer()
    {
        var viewport = Viewport.Create([A4, A4Landscape, A4], new Size(800, 400), spacing: 8, PdfScrollMode.SinglePage, PdfFitMode.Width);

        Assert.True(viewport.IsPaged);
        Assert.Equal(3 * 800, viewport.ContentSize.Width, 6);
        for (var index = 0; index < 3; index++)
        {
            var page = viewport.Pages[index];
            Assert.Equal(index * 800, viewport.OffsetOf(index), 6);
            Assert.Equal(index * 800 + 400, page.Center.X, 6);   // centered in its slot
            Assert.True(page.Height <= 400 - 16 + 1e-9);          // the whole page fits
            Assert.Equal(index, viewport.CurrentPageAt(index * 800));
        }

        Assert.Equal(2 * 2 * 800, viewport.OffsetOf(2, zoom: 2), 6);
    }
}
