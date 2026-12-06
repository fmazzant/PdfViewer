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

    private sealed class FolderFileSystem(string root) : IAppFileSystem
    {
        public string AppDataDirectory => root;

        public string CacheDirectory => Path.Combine(root, "cache");

        public Task<Stream> OpenAppPackageFileAsync(string name)
            => Task.FromException<Stream>(new FileNotFoundException(name));
    }
}
