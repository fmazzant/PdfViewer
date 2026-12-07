using Mafesoft.Maui.PdfViewer.Layout;
using Mafesoft.Maui.PdfViewer.Sources;
using Microsoft.Extensions.DependencyInjection;
using Viewer = Mafesoft.Maui.PdfViewer.PdfViewer;

namespace PdfViewer.Tests;

public sealed class PdfViewerDrawingTests : IDisposable
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(10);

    private readonly string _root = Path.Combine(Path.GetTempPath(), "PdfViewer.Tests", Guid.NewGuid().ToString("N"));
    private readonly List<GatedRenderer> _renderers = [];

    public PdfViewerDrawingTests() => Directory.CreateDirectory(_root);

    public void Dispose() => Directory.Delete(_root, recursive: true);

    private GatedRenderer Renderer => _renderers[^1];

    /// <summary>A viewer of 416 × 800 with a 20-page A4 document open; each page is 400 wide.</summary>
    private async Task<(Viewer Viewer, List<PdfPageChangedEventArgs> Pages)> OpenAsync(bool arrange = true)
    {
        var services = new ServiceCollection();
        services.AddSingleton<IAppFileSystem>(new FolderFileSystem(_root));
        services.AddSingleton<DocumentLoader>();
        services.AddTransient<IPdfPageRenderer>(_ =>
        {
            var renderer = new GatedRenderer(pageCount: 20) { Gated = false };
            _renderers.Add(renderer);
            return renderer;
        });

        var viewer = new Viewer { Services = services.BuildServiceProvider(), Density = 2 };
        await viewer.LoadAsync(PdfSource.FromFile(File("document.pdf"))).WaitAsync(Timeout);
        if (arrange)
        {
            Arrange(viewer, 416, 800);
        }

        var pages = new List<PdfPageChangedEventArgs>();
        viewer.PageChanged += (_, e) => pages.Add(e);
        return (viewer, pages);
    }

    private static void Arrange(Viewer viewer, double width, double height)
        => ((IView)viewer).Arrange(new Rect(0, 0, width, height));

    private static Viewport Layout(Viewer viewer) => Assert.IsType<Viewport>(viewer.PageLayout);

    private string File(string name)
    {
        var path = Path.Combine(_root, name);
        System.IO.File.WriteAllText(path, "%PDF-1.7");
        return path;
    }

    [Fact]
    public async Task The_visible_pages_and_their_neighbors_are_rendered_at_the_screen_resolution()
    {
        var (viewer, _) = await OpenAsync();

        // Pages 1 and 2 are on screen, page 3 is next.
        var images = viewer.Images!;
        Assert.Equal([0, 1, 2], images.Pages.Order());
        await Eventually.TrueAsync(() => images.Get(0) is not null && images.Get(1) is not null && images.Get(2) is not null);
        Assert.All(Renderer.Started, started => Assert.Equal(800, started.Width));
        Assert.Same(images, viewer.Drawable.Images);
        Assert.Same(viewer.PageLayout, viewer.Drawable.Layout);
    }

    [Fact]
    public async Task Scrolling_moves_the_current_page_and_the_pages_rendered()
    {
        var (viewer, pages) = await OpenAsync();
        var layout = Layout(viewer);

        viewer.OnScrolled(new Point(0, layout.OffsetOf(10)));

        Assert.Equal(11, viewer.CurrentPage);
        Assert.Equal(11, Assert.Single(pages).NewPage);
        Assert.Equal([9, 10, 11, 12], viewer.Images!.Pages.Order());
        Assert.Equal(new Point(0, layout.OffsetOf(10)), viewer.Drawable.ScrollOffset);
        await Eventually.TrueAsync(() => viewer.Images.Get(10) is not null);
    }

    [Fact]
    public async Task GoToPageAsync_scrolls_the_page_into_view()
    {
        var (viewer, pages) = await OpenAsync();

        await viewer.GoToPageAsync(8);

        Assert.Equal(8, viewer.CurrentPage);
        Assert.Equal(Layout(viewer).OffsetOf(7), viewer.ScrollOffset.Y, 6);
        Assert.Equal(8, Assert.Single(pages).NewPage);
    }

    [Fact]
    public async Task A_page_near_the_end_stays_current_although_the_document_cannot_scroll_it_to_the_top()
    {
        // A tall window shows three pages and a half: the last three cannot reach the top.
        var (viewer, _) = await OpenAsync(arrange: false);
        Arrange(viewer, 416, 2000);
        var layout = Layout(viewer);

        await viewer.GoToPageAsync(18);

        Assert.Equal(layout.MaxOffset, viewer.ScrollOffset.Y, 6);
        Assert.Equal(18, viewer.CurrentPage);

        // Moving away and back to the end: the end of the document shows the last page.
        viewer.OnScrolled(new Point(0, layout.OffsetOf(10)));
        viewer.OnScrolled(new Point(0, layout.MaxOffset));
        Assert.Equal(20, viewer.CurrentPage);
    }

    [Fact]
    public async Task Setting_CurrentPage_scrolls_to_it()
    {
        var (viewer, _) = await OpenAsync();

        viewer.CurrentPage = 6;

        Assert.Equal(Layout(viewer).OffsetOf(5), viewer.ScrollOffset.Y, 6);
        Assert.Equal(6, viewer.CurrentPage);
    }

    [Fact]
    public async Task A_page_asked_for_before_the_viewer_has_a_size_is_shown_when_it_gets_one()
    {
        var (viewer, _) = await OpenAsync(arrange: false);

        await viewer.GoToPageAsync(5);
        Assert.Null(viewer.PageLayout);
        Arrange(viewer, 416, 800);

        Assert.Equal(5, viewer.CurrentPage);
        Assert.Equal(Layout(viewer).OffsetOf(4), viewer.ScrollOffset.Y, 6);
    }

    [Fact]
    public async Task A_new_size_keeps_the_same_place_in_the_document()
    {
        var (viewer, _) = await OpenAsync();
        var portrait = Layout(viewer);
        viewer.OnScrolled(new Point(0, portrait.Pages[10].Top + portrait.Pages[10].Height / 4));
        var page = viewer.CurrentPage;

        Arrange(viewer, 816, 400);

        var landscape = Layout(viewer);
        Assert.NotSame(portrait, landscape);
        Assert.Equal(landscape.Pages[10].Top + landscape.Pages[10].Height / 4, viewer.ScrollOffset.Y, 6);
        Assert.Equal(page, viewer.CurrentPage);

        // Wider pages: rendered again at the new width.
        Assert.Contains(viewer.Images!.Pages, index => index == 10);
        await Eventually.TrueAsync(() => Renderer.Started.Contains((10, 1600)));
    }

    [Fact]
    public async Task The_same_size_again_does_not_move_anything()
    {
        var (viewer, _) = await OpenAsync();
        var layout = Layout(viewer);
        viewer.OnScrolled(new Point(0, 1234));

        Arrange(viewer, 416, 800);

        Assert.Same(layout, viewer.PageLayout);
        Assert.Equal(1234, viewer.ScrollOffset.Y);
    }

    [Fact]
    public async Task A_new_document_starts_from_its_first_page()
    {
        var (viewer, _) = await OpenAsync();
        await viewer.GoToPageAsync(10);
        var first = viewer.Images!;
        await Eventually.TrueAsync(() => first.Get(9) is not null);
        var image = first.Get(9)!;

        await viewer.LoadAsync(PdfSource.FromFile(File("other.pdf"))).WaitAsync(Timeout);

        Assert.Equal(1, viewer.CurrentPage);
        Assert.Equal(Point.Zero, viewer.ScrollOffset);
        Assert.NotSame(first, viewer.Images);
        Assert.True(((TestImage)image.Image).IsDisposed);
        Assert.Equal([0, 1, 2], viewer.Images!.Pages.Order());
    }

    [Fact]
    public async Task Closing_the_document_releases_the_images_and_clears_the_canvas()
    {
        var (viewer, _) = await OpenAsync();
        var images = viewer.Images!;
        await Eventually.TrueAsync(() => images.Get(0) is not null);
        var image = images.Get(0)!;

        viewer.Source = null;

        Assert.Null(viewer.Images);
        Assert.Null(viewer.Drawable.Images);
        Assert.Null(viewer.Drawable.Layout);
        Assert.True(((TestImage)image.Image).IsDisposed);
        await viewer.Closing.WaitAsync(Timeout);
        Assert.True(Renderer.IsDisposed);
    }

    [Fact]
    public async Task Only_the_pages_inside_the_window_are_drawn_where_they_appear_on_screen()
    {
        var (viewer, _) = await OpenAsync();
        var layout = Layout(viewer);
        var offset = new Point(0, layout.Pages[3].Top + 100);

        var onScreen = PageDrawable.PagesOnScreen(layout, offset, new Size(416, 800)).ToList();

        Assert.Equal([3, 4], onScreen.Select(page => page.PageIndex));
        Assert.Equal(-100, onScreen[0].Bounds.Top, 6);
        Assert.Equal(layout.Pages[4].Top - offset.Y, onScreen[1].Bounds.Top, 6);
        Assert.Equal(8, onScreen[0].Bounds.Left, 6);
    }

    [Fact]
    public async Task ZoomTo_zooms_around_the_center_and_renders_the_pages_again_at_their_new_size()
    {
        var (viewer, pages) = await OpenAsync();
        var layout = Layout(viewer);
        viewer.OnScrolled(new Point(0, 1000));

        viewer.ZoomTo(2);

        Assert.Equal(2, viewer.Zoom);
        Assert.Equal(layout.ContentSizeAt(2), viewer.ScrollExtent);
        Assert.Equal(layout.Rezoom(new Point(0, 1000), new Point(208, 400), 1, 2), viewer.ScrollOffset);
        Assert.Equal(2, viewer.Drawable.Zoom);
        await Eventually.TrueAsync(() => Renderer.Started.Any(started => started.Width == 1600), "Nothing was rendered at zoom 2.");
        Assert.All(viewer.Images!.Pages, index => Assert.InRange(index, 0, 4));
        Assert.Equal(viewer.CurrentPage, layout.CurrentPageAt(viewer.ScrollOffset.Y, 2) + 1);
    }

    [Fact]
    public async Task The_zoom_stays_between_MinZoom_and_MaxZoom()
    {
        var (viewer, _) = await OpenAsync();

        viewer.ZoomTo(10);
        Assert.Equal(5, viewer.Zoom);

        viewer.MaxZoom = 3;
        Assert.Equal(3, viewer.Zoom);

        viewer.Zoom = 0.2;
        Assert.Equal(1, viewer.Zoom);

        viewer.Zoom = double.NaN;
        Assert.Equal(1, viewer.Zoom);
    }

    [Fact]
    public async Task A_pinch_scales_the_pages_as_they_are_and_renders_them_once_it_ends()
    {
        var (viewer, _) = await OpenAsync();
        var layout = Layout(viewer);
        viewer.OnScrolled(new Point(0, 1000));
        await Eventually.TrueAsync(() => Renderer.Started.Count >= 3);
        var anchor = new Point(100, 300);

        viewer.OnPinchStarted();
        viewer.OnPinchUpdated(1.5, anchor);
        viewer.OnPinchUpdated(4 / 3d, anchor);

        // While pinching: drawn at zoom 2, the viewer and the scroll view still at zoom 1, nothing rendered.
        var live = layout.Rezoom(new Point(0, 1000), anchor, 1, 2, clamp: false);
        Assert.Equal(2, viewer.Drawable.Zoom, 6);
        Assert.Equal(live.Y, viewer.Drawable.ScrollOffset.Y, 6);
        Assert.Equal(1, viewer.Zoom);
        Assert.Equal(new Point(0, 1000), viewer.ScrollOffset);
        await Eventually.StillAsync(() => Renderer.Started.All(started => started.Width == 800));

        viewer.OnPinchEnded(cancelled: false);

        Assert.Equal(2, viewer.Zoom, 6);
        Assert.Equal(layout.ClampOffset(live, 2), viewer.ScrollOffset);
        Assert.Equal(viewer.ScrollOffset, viewer.Drawable.ScrollOffset);
        await Eventually.TrueAsync(() => Renderer.Started.Any(started => started.Width == 1600), "Nothing was rendered after the pinch.");
    }

    [Fact]
    public async Task A_cancelled_pinch_puts_the_pages_back()
    {
        var (viewer, _) = await OpenAsync();

        viewer.OnPinchStarted();
        viewer.OnPinchUpdated(3, new Point(100, 100));
        viewer.OnPinchEnded(cancelled: true);

        Assert.Equal(1, viewer.Zoom);
        Assert.Equal(1, viewer.Drawable.Zoom);
        Assert.Equal(Point.Zero, viewer.Drawable.ScrollOffset);
    }

    [Fact]
    public async Task A_pinch_stops_at_MaxZoom()
    {
        var (viewer, _) = await OpenAsync();

        viewer.OnPinchStarted();
        viewer.OnPinchUpdated(10, new Point(100, 100));
        Assert.Equal(5, viewer.Drawable.Zoom, 6);

        // Back from the limit at once, not after undoing the extra scale.
        viewer.OnPinchUpdated(0.5, new Point(100, 100));
        Assert.Equal(2.5, viewer.Drawable.Zoom, 6);
        viewer.OnPinchEnded(cancelled: false);
        Assert.Equal(2.5, viewer.Zoom, 6);
    }

    [Fact]
    public async Task A_double_tap_zooms_in_around_the_point_and_a_second_one_zooms_back_out()
    {
        var (viewer, _) = await OpenAsync();
        var layout = Layout(viewer);
        var tap = new Point(300, 200);

        viewer.OnDoubleTapped(tap);

        Assert.Equal(2, viewer.Zoom);
        Assert.Equal(layout.Rezoom(Point.Zero, tap, 1, 2), viewer.ScrollOffset);

        viewer.OnDoubleTapped(tap);

        Assert.Equal(1, viewer.Zoom);
        Assert.Equal(Point.Zero, viewer.ScrollOffset);
    }

    [Fact]
    public async Task GoToPageAsync_at_a_zoom_keeps_the_horizontal_position()
    {
        var (viewer, _) = await OpenAsync();
        viewer.ZoomTo(2);
        viewer.OnScrolled(new Point(300, viewer.ScrollOffset.Y));

        await viewer.GoToPageAsync(8);

        Assert.Equal(new Point(300, Layout(viewer).OffsetOf(7, zoom: 2)), viewer.ScrollOffset);
        Assert.Equal(8, viewer.CurrentPage);
    }

    [Fact]
    public async Task A_new_size_keeps_the_zoom_and_the_place()
    {
        var (viewer, _) = await OpenAsync();
        viewer.ZoomTo(2);
        var portrait = Layout(viewer);
        viewer.OnScrolled(new Point(0, 2 * (portrait.Pages[6].Top + 100)));

        Arrange(viewer, 816, 400);

        var landscape = Layout(viewer);
        Assert.Equal(2, viewer.Zoom);
        Assert.Equal(landscape.ContentSizeAt(2), viewer.ScrollExtent);
        var fraction = 100 / portrait.Pages[6].Height;
        Assert.Equal(2 * (landscape.Pages[6].Top + (fraction * landscape.Pages[6].Height)), viewer.ScrollOffset.Y, 6);
    }

    [Fact]
    public async Task A_background_image_shows_behind_the_pages_in_place_of_the_background_color()
    {
        var (viewer, _) = await OpenAsync();
        await Eventually.TrueAsync(() => viewer.Images!.Get(0) is not null);

        viewer.BackgroundImageSource = ImageSource.FromFile("paper.png");

        Assert.True(viewer.BackgroundImage.IsVisible);
        Assert.Same(viewer.BackgroundImageSource, viewer.BackgroundImage.Source);
        var (canvas, calls) = RecordingCanvas.Create();
        viewer.Drawable.Draw(canvas, new RectF(0, 0, 416, 800));
        Assert.DoesNotContain(PageDrawable.DayBackground, calls.Of("set_FillColor").Select(args => args[0]));

        viewer.BackgroundImageSource = null;

        Assert.False(viewer.BackgroundImage.IsVisible);
        var (plain, plainCalls) = RecordingCanvas.Create();
        viewer.Drawable.Draw(plain, new RectF(0, 0, 416, 800));
        Assert.Equal(PageDrawable.DayBackground, plainCalls.Of("set_FillColor").First()[0]);
    }

    [Fact]
    public async Task The_page_indicator_shows_the_current_page_and_the_page_count_while_the_pages_scroll()
    {
        Assert.False(new Mafesoft.Maui.PdfViewer.PdfViewer().PageIndicator.IsVisible);

        var (viewer, _) = await OpenAsync();
        var count = viewer.PageCount;
        Assert.False(viewer.PageIndicator.IsVisible);

        viewer.CurrentPage = 3;
        viewer.OnScrolled(viewer.ScrollOffset);
        Assert.True(viewer.PageIndicator.IsVisible);
        Assert.Equal($"3 / {count}", viewer.PageIndicatorText);

        viewer.PageIndicatorFormat = "Pagina {0} di {1}";
        Assert.Equal($"Pagina 3 di {count}", viewer.PageIndicatorText);

        viewer.PageIndicatorFormat = "Pagina {2}";
        Assert.Equal($"3 / {count}", viewer.PageIndicatorText);

        // Once the scroll rests, it goes away.
        await Eventually.TrueAsync(() => !viewer.PageIndicator.IsVisible);

        viewer.ShowPageIndicator = false;
        viewer.OnScrolled(viewer.ScrollOffset);
        Assert.False(viewer.PageIndicator.IsVisible);
    }

    [Fact]
    public async Task Night_mode_inverts_the_pages_while_drawing_and_darkens_the_background()
    {
        var (viewer, _) = await OpenAsync();
        await Eventually.TrueAsync(() => viewer.Images!.Get(0) is not null);
        var rendered = Renderer.Started.Count;

        var (day, dayCalls) = RecordingCanvas.Create();
        viewer.Drawable.Draw(day, new RectF(0, 0, 416, 800));
        Assert.Empty(dayCalls.Of("set_BlendMode"));
        Assert.Equal(PageDrawable.DayBackground, dayCalls.Of("set_FillColor").First()[0]);

        viewer.NightMode = true;
        var (night, nightCalls) = RecordingCanvas.Create();
        viewer.Drawable.Draw(night, new RectF(0, 0, 416, 800));

        Assert.Equal(PageDrawable.NightBackground, nightCalls.Of("set_FillColor").First()[0]);
        var blend = nightCalls.Calls.FindIndex(call => call.Name == "set_BlendMode");
        Assert.Equal(BlendMode.Difference, nightCalls.Calls[blend].Args[0]);
        Assert.Equal(("set_FillColor", (object?)Colors.White), (nightCalls.Calls[blend + 1].Name, nightCalls.Calls[blend + 1].Args[0]));
        var page = Layout(viewer).Pages[0];
        Assert.Equal(
            [(float)page.X, (float)page.Y, (float)page.Width, (float)page.Height],
            nightCalls.Calls[blend + 2].Args.Cast<float>());

        // Drawing only: no page is rendered again.
        await Eventually.StillAsync(() => Renderer.Started.Count == rendered);
    }

    [Fact]
    public async Task Overlays_draw_in_PDF_points_at_the_current_zoom()
    {
        var (viewer, _) = await OpenAsync();
        var overlay = new RecordingOverlay();
        viewer.Overlays.Add(overlay);
        viewer.ZoomTo(2);

        var (canvas, calls) = RecordingCanvas.Create();
        viewer.Drawable.Draw(canvas, new RectF(0, 0, 416, 800));

        // Zoomed around the center: the lower half of page 1 and the top of page 2.
        Assert.Equal([0, 1], overlay.Pages.Select(page => page.PageIndex));
        Assert.All(overlay.Pages, context => Assert.Equal(2, context.Zoom));
        Assert.All(overlay.Pages, context => Assert.Equal(new Size(595, 842), context.PageSize));
        var scale = calls.Of("Scale").First();
        Assert.Equal(2 * 400 / 595f, (float)scale[0]!, 3);
    }

    [Fact]
    public async Task Scrolling_back_shows_the_pages_from_the_cache_without_rendering_them_again()
    {
        var (viewer, _) = await OpenAsync();
        await Eventually.TrueAsync(() => viewer.Images!.Get(0) is not null);
        var first = viewer.Images!.Get(0)!;
        var layout = Layout(viewer);

        viewer.OnScrolled(new Point(0, layout.OffsetOf(10)));
        Assert.Null(viewer.Images.Get(0));
        Assert.True(viewer.Session!.Cache.Count >= 3);

        viewer.OnScrolled(Point.Zero);

        Assert.Same(first, viewer.Images.Get(0));
        await Eventually.StillAsync(() => Renderer.Started.Count(started => started.Page == 0) == 1);
    }

    [Fact]
    public async Task Low_memory_empties_the_cache_and_keeps_the_pages_on_screen()
    {
        var (viewer, _) = await OpenAsync();
        await Eventually.TrueAsync(() => viewer.Images!.Get(0) is not null);
        var cached = viewer.Images!.Get(0)!;
        viewer.OnScrolled(new Point(0, Layout(viewer).OffsetOf(10)));
        await Eventually.TrueAsync(() => viewer.Images.Get(10) is not null);
        var visible = viewer.Images.Get(10)!;

        Mafesoft.Maui.PdfViewer.Caching.MemoryPressure.RaiseLow();

        Assert.Equal(0, viewer.Session!.Cache.Count);
        Assert.True(((TestImage)cached.Image).IsDisposed);
        Assert.Same(visible, viewer.Images.Get(10));
        Assert.False(((TestImage)visible.Image).IsDisposed);
    }

    [Fact]
    public async Task LoadingProgress_is_full_once_the_document_is_open_and_empty_once_it_is_closed()
    {
        var (viewer, _) = await OpenAsync();
        var reports = new List<double>();
        viewer.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(Viewer.LoadingProgress))
            {
                reports.Add(viewer.LoadingProgress);
            }
        };

        await viewer.LoadAsync(PdfSource.FromBytes(System.Text.Encoding.ASCII.GetBytes("%PDF-1.7 generated"))).WaitAsync(Timeout);

        Assert.Equal(1, viewer.LoadingProgress);
        Assert.Contains(0, reports);
        Assert.Equal(1, reports[^1]);

        viewer.Source = null;
        Assert.Equal(0, viewer.LoadingProgress);
    }

    [Fact]
    public async Task A_single_page_viewer_settles_on_the_page_that_shows_most()
    {
        var (viewer, _) = await OpenAsync();
        viewer.ScrollMode = PdfScrollMode.SinglePage;
        var layout = Layout(viewer);
        Assert.True(layout.IsPaged);

        // Swiped 30% towards page 3: page 2 still shows most, and the viewer goes back to it.
        viewer.OnScrolled(new Point(1.3 * 416, 0));
        Assert.Equal(2, viewer.CurrentPage);
        viewer.SnapToPage();
        Assert.Equal(416, viewer.ScrollOffset.X, 6);

        // Swiped 70%: page 3.
        viewer.OnScrolled(new Point(1.7 * 416, 0));
        viewer.SnapToPage();
        Assert.Equal(3, viewer.CurrentPage);
        Assert.Equal(2 * 416, viewer.ScrollOffset.X, 6);
    }

    [Fact]
    public async Task A_zoomed_in_single_page_pans_freely()
    {
        var (viewer, _) = await OpenAsync();
        viewer.ScrollMode = PdfScrollMode.SinglePage;
        viewer.ZoomTo(2);
        var offset = new Point(1.3 * 2 * 416, 100);
        viewer.OnScrolled(offset);

        viewer.SnapToPage();

        Assert.Equal(offset, viewer.ScrollOffset);
    }

    private sealed class RecordingOverlay : IPdfPageOverlay
    {
        public List<PdfPageContext> Pages { get; } = [];

        public void Draw(ICanvas canvas, PdfPageContext page) => Pages.Add(page);
    }

    private sealed class FolderFileSystem(string root) : IAppFileSystem
    {
        public string AppDataDirectory => root;

        public string CacheDirectory => Path.Combine(root, "cache");

        public Task<Stream> OpenAppPackageFileAsync(string name)
            => Task.FromException<Stream>(new FileNotFoundException(name));
    }
}
