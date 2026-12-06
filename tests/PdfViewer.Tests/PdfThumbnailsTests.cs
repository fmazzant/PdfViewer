using Mafesoft.Maui.PdfViewer.Sources;
using Microsoft.Extensions.DependencyInjection;
using Viewer = Mafesoft.Maui.PdfViewer.PdfViewer;

namespace PdfViewer.Tests;

public sealed class PdfThumbnailsTests : IDisposable
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(10);

    private readonly string _root = Path.Combine(Path.GetTempPath(), "PdfViewer.Tests", Guid.NewGuid().ToString("N"));
    private readonly List<GatedRenderer> _renderers = [];

    public PdfThumbnailsTests() => Directory.CreateDirectory(_root);

    public void Dispose() => Directory.Delete(_root, recursive: true);

    private GatedRenderer Renderer => _renderers[^1];

    /// <summary>A tablet-sized viewer of 416 × 800 with a 20-page A4 document open: thumbnails are 128 wide.</summary>
    private async Task<Viewer> OpenAsync(bool isPhone = false, Action<Viewer>? configure = null)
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

        var viewer = new Viewer { Services = services.BuildServiceProvider(), Density = 2, IsPhone = isPhone };
        configure?.Invoke(viewer);
        var path = Path.Combine(_root, "document.pdf");
        await File.WriteAllTextAsync(path, "%PDF-1.7");
        await viewer.LoadAsync(PdfSource.FromFile(path)).WaitAsync(Timeout);
        Arrange(viewer, 416, 800);
        return viewer;
    }

    private static void Arrange(IView view, double width, double height)
    {
        view.Measure(width, height);
        view.Arrange(new Rect(0, 0, width, height));
    }

    /// <summary>
    /// Gives the built-in panel its size. Without a platform nothing is measured, so the panel, aligned to a side
    /// with a fixed thickness, would get no size: it is arranged filling the rect, as the viewer's grid does on a
    /// device, and its settings are put back.
    /// </summary>
    private static void ArrangePanel(PdfThumbnails panel, double width, double height)
    {
        var (horizontal, vertical) = (panel.HorizontalOptions, panel.VerticalOptions);
        var (widthRequest, heightRequest) = (panel.WidthRequest, panel.HeightRequest);
        panel.HorizontalOptions = panel.VerticalOptions = LayoutOptions.Fill;
        panel.WidthRequest = panel.HeightRequest = -1;
        Arrange(panel, width, height);
        (panel.HorizontalOptions, panel.VerticalOptions) = (horizontal, vertical);
        (panel.WidthRequest, panel.HeightRequest) = (widthRequest, heightRequest);
    }

    private static PdfThumbnails Strip(Viewer viewer, ScrollOrientation orientation = ScrollOrientation.Horizontal)
    {
        var strip = new PdfThumbnails { Viewer = viewer, Orientation = orientation };
        if (orientation == ScrollOrientation.Horizontal)
        {
            Arrange(strip, 600, PdfThumbnails.Thickness(128, horizontal: true));
        }
        else
        {
            Arrange(strip, PdfThumbnails.Thickness(128, horizontal: false), 800);
        }

        return strip;
    }

    private static Point CenterOf(PdfThumbnails strip, int pageIndex) => strip.StripLayout!.Pages[pageIndex].Center;

    [Fact]
    public async Task The_thumbnails_on_screen_and_a_few_more_are_rendered_behind_the_pages()
    {
        var viewer = await OpenAsync();

        var strip = Strip(viewer);

        // 600 wide, a cell every 136: pages 1 to 5 on screen, three more ahead.
        var layout = strip.StripLayout!;
        Assert.True(layout.IsHorizontal);
        Assert.Equal(128, layout.Pages[0].Width, 6);
        Assert.Equal([0, 1, 2, 3, 4, 5, 6, 7], strip.Images!.Pages.Order());
        await Eventually.TrueAsync(() => strip.Images.Get(7) is not null);
        Assert.Contains((7, 256), Renderer.Started);
        Assert.Equal(0, strip.Drawable.HighlightedPage);
    }

    [Fact]
    public async Task Tapping_a_thumbnail_goes_to_its_page()
    {
        var viewer = await OpenAsync();
        var strip = Strip(viewer);
        var tapped = new List<int>();
        strip.PageTapped += (_, page) => tapped.Add(page);

        strip.OnTapped(CenterOf(strip, 3));

        Assert.Equal(4, viewer.CurrentPage);
        Assert.Equal([4], tapped);
        Assert.Equal(3, strip.Drawable.HighlightedPage);
    }

    [Fact]
    public async Task A_tap_between_two_thumbnails_goes_to_the_nearest_one_and_past_the_end_to_none()
    {
        var viewer = await OpenAsync();
        var strip = Strip(viewer);
        var layout = strip.StripLayout!;

        strip.OnTapped(new Point(layout.Pages[2].Right + 2, 50));
        Assert.Equal(3, viewer.CurrentPage);

        strip.OnTapped(new Point(layout.ContentSize.Width + 100, 50));
        Assert.Equal(3, viewer.CurrentPage);
    }

    [Fact]
    public async Task The_strip_follows_the_current_page()
    {
        var viewer = await OpenAsync();
        var strip = Strip(viewer);

        await viewer.GoToPageAsync(15);

        var page = strip.StripLayout!.Pages[14];
        Assert.Equal(14, strip.Drawable.HighlightedPage);
        Assert.InRange(page.Left, strip.ScrollOffset.X, strip.ScrollOffset.X + 600);
        Assert.InRange(page.Right, strip.ScrollOffset.X, strip.ScrollOffset.X + 600);
        Assert.Contains(14, strip.Images!.Pages);
        Assert.DoesNotContain(0, strip.Images.Pages);
    }

    [Fact]
    public async Task A_vertical_strip_is_a_column()
    {
        var viewer = await OpenAsync();

        var strip = Strip(viewer, ScrollOrientation.Vertical);

        var layout = strip.StripLayout!;
        Assert.False(layout.IsHorizontal);
        Assert.True(layout.Pages[1].Top > layout.Pages[0].Bottom);
        Assert.Equal(PdfThumbnails.Spacing, layout.Pages[0].Left, 6);
    }

    [Fact]
    public async Task Hidden_thumbnails_render_nothing()
    {
        var viewer = await OpenAsync();
        var strip = Strip(viewer);

        strip.IsVisible = false;

        Assert.Empty(strip.Images!.Pages);
    }

    [Fact]
    public async Task The_thumbnails_follow_night_mode_and_let_go_of_a_closed_document()
    {
        var viewer = await OpenAsync();
        var strip = Strip(viewer);
        await Eventually.TrueAsync(() => strip.Images!.Get(0) is not null);
        var image = strip.Images!.Get(0)!;

        viewer.NightMode = true;
        Assert.True(strip.Drawable.NightMode);

        viewer.Source = null;
        Assert.Null(strip.Images);
        Assert.Null(strip.StripLayout);
        Assert.True(((TestImage)image.Image).IsDisposed);
    }

    [Fact]
    public async Task The_built_in_panel_is_closed_and_the_button_shown_once_a_document_is_open()
    {
        var viewer = new Viewer();
        Assert.False(viewer.ThumbnailsButton.IsVisible);

        viewer = await OpenAsync();

        Assert.False(viewer.IsThumbnailsOpen);
        Assert.False(viewer.ThumbnailsPanel.IsVisible);
        Assert.True(viewer.ThumbnailsButton.IsVisible);
        Assert.Equal(new Size(416, 800), viewer.PagesSize);
    }

    [Fact]
    public async Task On_a_tablet_the_open_panel_sits_beside_the_pages_and_stays_open()
    {
        var viewer = await OpenAsync();
        var thickness = PdfThumbnails.Thickness(128, horizontal: true);

        viewer.IsThumbnailsOpen = true;

        Assert.True(viewer.ThumbnailsPanel.IsVisible);
        Assert.Equal(ScrollOrientation.Horizontal, viewer.ThumbnailsPanel.Orientation);
        Assert.Equal(new Size(416, 800 - thickness), viewer.PagesSize);
        Assert.Equal(viewer.PagesSize, viewer.PageLayout!.WindowSize);
        Assert.Equal(12 + thickness, viewer.ThumbnailsButton.Margin.Bottom);

        ArrangePanel(viewer.ThumbnailsPanel, 416, thickness);
        viewer.ThumbnailsPanel.OnTapped(CenterOf(viewer.ThumbnailsPanel, 5));
        Assert.Equal(6, viewer.CurrentPage);
        Assert.True(viewer.IsThumbnailsOpen);
    }

    [Fact]
    public async Task A_panel_on_the_left_is_a_column_beside_the_pages()
    {
        var viewer = await OpenAsync(configure: v => v.ThumbnailsPosition = PdfThumbnailsPosition.Left);

        viewer.IsThumbnailsOpen = true;

        var thickness = PdfThumbnails.Thickness(128, horizontal: false);
        Assert.Equal(ScrollOrientation.Vertical, viewer.ThumbnailsPanel.Orientation);
        Assert.Equal(new Size(416 - thickness, 800), viewer.PagesSize);
        Assert.Equal(LayoutOptions.Start, viewer.ThumbnailsPanel.HorizontalOptions);
        Assert.Equal(LayoutOptions.Start, viewer.ThumbnailsButton.HorizontalOptions);
    }

    [Fact]
    public async Task On_a_phone_the_panel_covers_the_pages_and_closes_after_a_choice()
    {
        var viewer = await OpenAsync(isPhone: true);
        var thickness = PdfThumbnails.Thickness(96, horizontal: true);

        viewer.IsThumbnailsOpen = true;

        Assert.Equal(new Size(416, 800), viewer.PagesSize);
        ArrangePanel(viewer.ThumbnailsPanel, 416, thickness);
        Assert.Equal(96, viewer.ThumbnailsPanel.StripLayout!.Pages[0].Width, 6);

        viewer.ThumbnailsPanel.OnTapped(CenterOf(viewer.ThumbnailsPanel, 2));

        Assert.Equal(3, viewer.CurrentPage);
        Assert.False(viewer.IsThumbnailsOpen);
        Assert.False(viewer.ThumbnailsPanel.IsVisible);
    }

    [Fact]
    public async Task Without_the_button_an_open_panel_stays_beside_the_pages_even_on_a_phone()
    {
        var viewer = await OpenAsync(isPhone: true, configure: v =>
        {
            v.ShowThumbnailsButton = false;
            v.IsThumbnailsOpen = true;
        });
        var thickness = PdfThumbnails.Thickness(96, horizontal: true);

        Assert.False(viewer.ThumbnailsButton.IsVisible);
        Assert.True(viewer.ThumbnailsPanel.IsVisible);
        Assert.Equal(new Size(416, 800 - thickness), viewer.PagesSize);

        ArrangePanel(viewer.ThumbnailsPanel, 416, thickness);
        viewer.ThumbnailsPanel.OnTapped(CenterOf(viewer.ThumbnailsPanel, 4));
        Assert.Equal(5, viewer.CurrentPage);
        Assert.True(viewer.IsThumbnailsOpen);
    }

    [Fact]
    public async Task A_closed_document_closes_the_panel_and_hides_the_button()
    {
        var viewer = await OpenAsync(configure: v => v.IsThumbnailsOpen = true);
        Assert.True(viewer.ThumbnailsPanel.IsVisible);

        viewer.Source = null;

        Assert.False(viewer.ThumbnailsPanel.IsVisible);
        Assert.False(viewer.ThumbnailsButton.IsVisible);
        Assert.True(viewer.IsThumbnailsOpen);
        Assert.Equal(new Size(416, 800), viewer.PagesSize);
    }

    [Fact]
    public async Task Visible_pages_go_before_thumbnails()
    {
        var viewer = await OpenAsync();
        var strip = Strip(viewer);
        await Eventually.TrueAsync(() => strip.Images!.PendingCount == 0 && viewer.Images!.PendingCount == 0);

        // The pages of the viewer were asked for first and rank higher: every page render precedes every thumbnail.
        var started = Renderer.Started.ToList();
        var lastPage = started.FindLastIndex(render => render.Width == 800);
        var firstThumbnail = started.FindIndex(render => render.Width == 256);
        Assert.True(lastPage < firstThumbnail);
    }

    private sealed class FolderFileSystem(string root) : IAppFileSystem
    {
        public string AppDataDirectory => root;

        public string CacheDirectory => Path.Combine(root, "cache");

        public Task<Stream> OpenAppPackageFileAsync(string name)
            => Task.FromException<Stream>(new FileNotFoundException(name));
    }
}
