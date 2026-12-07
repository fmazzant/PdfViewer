using System.ComponentModel;
using Mafesoft.Maui.PdfViewer.Layout;
using Mafesoft.Maui.PdfViewer.Rendering;

namespace Mafesoft.Maui.PdfViewer;

/// <summary>
/// The thumbnails of a <see cref="PdfViewer"/>, as a separate control for fully custom layouts:
/// <c>&lt;pdf:PdfThumbnails Viewer="{x:Reference Viewer}" /&gt;</c>.
/// </summary>
/// <remarks>
/// It scrolls through the whole document, highlights the current page and goes to the tapped page.
/// Thumbnails share the viewer's render queue, at a lower priority than the visible pages, and only the
/// thumbnails on screen and a few around them are rendered. They follow the viewer's
/// <see cref="PdfViewer.ThumbnailSize"/> and <see cref="PdfViewer.NightMode"/>.
/// </remarks>
public class PdfThumbnails : ContentView
{
    /// <summary>Bindable property for <see cref="Viewer"/>.</summary>
    public static readonly BindableProperty ViewerProperty = BindableProperty.Create(
        nameof(Viewer), typeof(PdfViewer), typeof(PdfThumbnails),
        propertyChanged: static (b, o, n) => ((PdfThumbnails)b).OnViewerChanged((PdfViewer?)o, (PdfViewer?)n));

    /// <summary>Bindable property for <see cref="Orientation"/>.</summary>
    public static readonly BindableProperty OrientationProperty = BindableProperty.Create(
        nameof(Orientation), typeof(ScrollOrientation), typeof(PdfThumbnails), ScrollOrientation.Horizontal,
        propertyChanged: static (b, _, _) => ((PdfThumbnails)b).UpdateLayout());

    /// <summary>The space between thumbnails and around them.</summary>
    internal const double Spacing = 8;

    /// <summary>Thumbnails rendered ahead on each side of those on screen.</summary>
    private const int Nearby = 3;

    private readonly PageDrawable _drawable = new()
    {
        Background = Color.FromArgb("#555555"),
        NightBackgroundColor = Color.FromArgb("#141414"),
        CastsShadow = true,
    };

    private readonly GraphicsView _canvas;
    private readonly ScrollView _scroll;
    private readonly BoxView _extent;
    private PageImageSet? _images;
    private Point _scrollOffset;

    /// <summary>Creates the control.</summary>
    public PdfThumbnails()
    {
        // The same structure as the viewer: one canvas, and a native scroll view in front of it that scrolls an
        // empty box as large as the strip.
        _canvas = new GraphicsView { Drawable = _drawable, InputTransparent = true };
        _extent = new BoxView
        {
            Color = Colors.Transparent,
            BackgroundColor = Colors.Transparent,
            HorizontalOptions = LayoutOptions.Start,
            VerticalOptions = LayoutOptions.Start,
            WidthRequest = 0,
            HeightRequest = 0,
        };
        var tap = new TapGestureRecognizer();
        tap.Tapped += (_, e) =>
        {
            if (e.GetPosition(_extent) is { } position)
            {
                OnTapped(position);
            }
        };
        _extent.GestureRecognizers.Add(tap);
        _scroll = new ScrollView { Content = _extent, Orientation = ScrollOrientation.Horizontal };
        _scroll.Scrolled += (_, e) => OnScrolled(new Point(e.ScrollX, e.ScrollY));
        Content = new Grid { Children = { _canvas, _scroll } };
        SemanticProperties.SetDescription(this, "Page thumbnails");
    }

    /// <summary>The viewer whose pages are shown.</summary>
    public PdfViewer? Viewer
    {
        get => (PdfViewer?)GetValue(ViewerProperty);
        set => SetValue(ViewerProperty, value);
    }

    /// <summary>The scroll direction of the strip. Default: <see cref="ScrollOrientation.Horizontal"/>.</summary>
    public ScrollOrientation Orientation
    {
        get => (ScrollOrientation)GetValue(OrientationProperty);
        set => SetValue(OrientationProperty, value);
    }

    /// <summary>Raised when a thumbnail is tapped, after the viewer was asked to go to its page; carries the page from 1.</summary>
    internal event EventHandler<int>? PageTapped;

    /// <summary>Where the thumbnails are, at their size.</summary>
    internal Viewport? StripLayout { get; private set; }

    /// <summary>The images of the thumbnails around the window.</summary>
    internal PageImageSet? Images => _images;

    /// <summary>What draws the thumbnails.</summary>
    internal PageDrawable Drawable => _drawable;

    /// <summary>The scroll offset of the strip.</summary>
    internal Point ScrollOffset => _scrollOffset;

    private bool IsHorizontal => Orientation != ScrollOrientation.Vertical;

    /// <summary>
    /// The thickness of a strip of thumbnails of the given width: the height of a horizontal strip, the width of a
    /// vertical one. A cell is as tall as an A4 page that wide, so portrait pages fill it.
    /// </summary>
    internal static double Thickness(double thumbnailSize, bool horizontal)
        => horizontal ? CellHeight(thumbnailSize) + (2 * Spacing) : thumbnailSize + (2 * Spacing);

    /// <summary>One cell per page, the page fitted in it and centered.</summary>
    internal static Viewport CreateLayout(IReadOnlyList<Size> pageSizes, double thumbnailSize, bool horizontal)
    {
        var cell = CellHeight(thumbnailSize);
        var available = horizontal
            ? new Size(thumbnailSize, cell + (2 * Spacing))
            : new Size(thumbnailSize + (2 * Spacing), cell);
        return Viewport.Create(
            pageSizes,
            available,
            Spacing,
            horizontal ? PdfScrollMode.Horizontal : PdfScrollMode.Vertical,
            PdfFitMode.Page);
    }

    /// <summary>Called when the native scroll view moves, and by the tests in its place.</summary>
    internal void OnScrolled(Point offset)
    {
        _scrollOffset = offset;
        _drawable.ScrollOffset = offset;
        RequestPages();
        _canvas.Invalidate();
    }

    /// <summary>A tap at a point of the strip's content: goes to the page of the thumbnail under it.</summary>
    internal void OnTapped(Point position)
    {
        if (StripLayout is not { } layout || Viewer is not { } viewer)
        {
            return;
        }

        var index = PageAt(layout, position);
        if (index < 0)
        {
            return;
        }

        _ = viewer.GoToPageAsync(index + 1);
        PageTapped?.Invoke(this, index + 1);
    }

    /// <inheritdoc />
    protected override void OnSizeAllocated(double width, double height)
    {
        base.OnSizeAllocated(width, height);
        UpdateLayout();
    }

    /// <inheritdoc />
    protected override void OnPropertyChanged(string? propertyName = null)
    {
        base.OnPropertyChanged(propertyName);
        if (propertyName == IsVisibleProperty.PropertyName)
        {
            // A closed panel renders nothing and keeps no images. Reopened, the images come back from the cache
            // without arriving from the renderer, so the strip is drawn again here.
            RequestPages();
            _canvas.Invalidate();
            if (IsVisible)
            {
                BringIntoView(Viewer?.CurrentPage ?? 1, animate: false);
            }
        }
    }

    // As tall as an A4 page of that width (842 × 595 points), rounded up so that it fits whole.
    private static double CellHeight(double thumbnailSize) => Math.Ceiling(thumbnailSize * 842 / 595);

    private void OnViewerChanged(PdfViewer? oldViewer, PdfViewer? newViewer)
    {
        if (oldViewer is not null)
        {
            oldViewer.SessionChanged -= OnSessionChanged;
            oldViewer.PageChanged -= OnPageChanged;
            oldViewer.PropertyChanged -= OnViewerPropertyChanged;
        }

        if (newViewer is not null)
        {
            newViewer.SessionChanged += OnSessionChanged;
            newViewer.PageChanged += OnPageChanged;
            newViewer.PropertyChanged += OnViewerPropertyChanged;
        }

        OnSessionChanged(newViewer, EventArgs.Empty);
    }

    private void OnSessionChanged(object? sender, EventArgs e)
    {
        if (_images is { } images)
        {
            _images = null;
            _drawable.Images = null;
            images.Dispose();
        }

        if (Viewer is { Session: { } session } viewer)
        {
            _images = new PageImageSet(session.Scheduler, viewer.PostToUi, session.Cache, Caching.PageImageKind.Thumbnail);
            _images.ImageArrived += (_, _) => _canvas.Invalidate();
            _drawable.Images = _images;
        }

        _drawable.NightMode = Viewer?.NightMode ?? false;
        _scrollOffset = Point.Zero;
        UpdateLayout();
    }

    private void OnPageChanged(object? sender, PdfPageChangedEventArgs e)
    {
        _drawable.HighlightedPage = e.NewPage - 1;
        _canvas.Invalidate();
        BringIntoView(e.NewPage, animate: true);
    }

    private void OnViewerPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == PdfViewer.NightModeProperty.PropertyName)
        {
            _drawable.NightMode = Viewer?.NightMode ?? false;
            _canvas.Invalidate();
        }
        else if (e.PropertyName == PdfViewer.ThumbnailSizeProperty.PropertyName)
        {
            UpdateLayout();
        }
    }

    private void UpdateLayout()
    {
        _scroll.Orientation = Orientation;
        var viewer = Viewer;
        StripLayout = viewer?.Session is { } session && Width > 0 && Height > 0
            ? CreateLayout(session.PageSizes, viewer.ResolvedThumbnailSize, IsHorizontal)
            : null;

        var content = StripLayout?.ContentSize ?? Size.Zero;
        _extent.WidthRequest = content.Width;
        _extent.HeightRequest = content.Height;
        _drawable.Layout = StripLayout;
        _drawable.PageSizes = viewer?.Session?.PageSizes ?? [];
        _drawable.HighlightedPage = viewer?.Session is null ? -1 : viewer.CurrentPage - 1;

        _scrollOffset = Clamp(_scrollOffset);
        _drawable.ScrollOffset = _scrollOffset;
        RequestPages();
        _canvas.Invalidate();
        BringIntoView(viewer?.CurrentPage ?? 1, animate: false);
    }

    /// <summary>The thumbnails on screen and a few on each side, at the screen's resolution, behind the pages.</summary>
    private void RequestPages()
    {
        if (_images is not { } images)
        {
            return;
        }

        if (StripLayout is not { } layout || !IsVisible || Viewer is not { } viewer)
        {
            images.Update([]);
            return;
        }

        var (first, last) = layout.VisiblePages(new Rect(_scrollOffset, new Size(Width, Height)), Nearby);
        var density = viewer.Density;
        var wanted = new List<PageRequest>(Math.Max(0, last - first + 1));
        for (var index = first; index <= last; index++)
        {
            var width = Math.Max(1, (int)Math.Ceiling((layout.Pages[index].Width * density) - 0.01));
            wanted.Add(new PageRequest(index, width, RenderPriority.Thumbnail));
        }

        images.Update(wanted);
    }

    /// <summary>Scrolls the strip, if needed, so that the thumbnail of a page is whole on screen.</summary>
    private void BringIntoView(int page, bool animate)
    {
        if (StripLayout is not { } layout || page < 1 || page > layout.Pages.Count || Width <= 0 || Height <= 0)
        {
            return;
        }

        var bounds = layout.Pages[page - 1];
        var (start, end, offset, window) = IsHorizontal
            ? (bounds.Left, bounds.Right, _scrollOffset.X, Width)
            : (bounds.Top, bounds.Bottom, _scrollOffset.Y, Height);

        double target;
        if (start - Spacing < offset)
        {
            target = start - Spacing;
        }
        else if (end + Spacing > offset + window)
        {
            target = end + Spacing - window;
        }
        else
        {
            return;
        }

        var point = Clamp(IsHorizontal ? new Point(target, 0) : new Point(0, target));
        if (_scroll.Handler is null)
        {
            OnScrolled(point);
        }
        else
        {
            _ = _scroll.ScrollToAsync(point.X, point.Y, animate);
        }
    }

    private Point Clamp(Point offset)
    {
        if (StripLayout is not { } layout)
        {
            return Point.Zero;
        }

        return new Point(
            Math.Clamp(offset.X, 0, Math.Max(0, layout.ContentSize.Width - Width)),
            Math.Clamp(offset.Y, 0, Math.Max(0, layout.ContentSize.Height - Height)));
    }

    /// <summary>The page of the cell under a point of the content; -1 outside the strip.</summary>
    private int PageAt(Viewport layout, Point position)
    {
        var along = IsHorizontal ? position.X : position.Y;
        var probe = IsHorizontal ? new Rect(along, 0, 1, 1) : new Rect(0, along, 1, 1);
        var (first, last) = layout.VisiblePages(probe, nearby: 1);
        if (last < first)
        {
            return -1;
        }

        // A tap in the spacing goes to the nearest thumbnail.
        var best = -1;
        var distance = double.MaxValue;
        for (var index = first; index <= last; index++)
        {
            var bounds = layout.Pages[index];
            var (start, end) = IsHorizontal ? (bounds.Left, bounds.Right) : (bounds.Top, bounds.Bottom);
            var d = along < start ? start - along : along > end ? along - end : 0;
            if (d < distance)
            {
                best = index;
                distance = d;
            }
        }

        return distance <= Spacing ? best : -1;
    }
}
