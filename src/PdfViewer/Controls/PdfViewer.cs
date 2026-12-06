using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.Diagnostics;
using Mafesoft.Maui.PdfViewer.Layout;
using Mafesoft.Maui.PdfViewer.Rendering;

namespace Mafesoft.Maui.PdfViewer;

/// <summary>
/// Shows a PDF document. One line of XAML is enough:
/// <c>&lt;pdf:PdfViewer Source="contract.pdf" /&gt;</c>.
/// </summary>
/// <remarks>
/// Scrolling, zoom, gestures, thumbnails and navigation are shared MAUI code, so they behave the same on
/// every platform; only turning a page into an image is done by the platform's own PDF engine
/// (<see cref="IPdfPageRenderer"/>).
/// </remarks>
public class PdfViewer : ContentView
{
    /// <summary>Bindable property for <see cref="Source"/>.</summary>
    public static readonly BindableProperty SourceProperty = BindableProperty.Create(
        nameof(Source), typeof(PdfSource), typeof(PdfViewer),
        propertyChanged: static (b, _, _) => ((PdfViewer)b).OnSourceChanged());

    /// <summary>Bindable property for <see cref="CurrentPage"/>.</summary>
    public static readonly BindableProperty CurrentPageProperty = BindableProperty.Create(
        nameof(CurrentPage), typeof(int), typeof(PdfViewer), 1, BindingMode.TwoWay,
        propertyChanged: static (b, o, n) => ((PdfViewer)b).OnCurrentPageChanged((int)o, (int)n));

    private static readonly BindablePropertyKey PageCountPropertyKey = BindableProperty.CreateReadOnly(
        nameof(PageCount), typeof(int), typeof(PdfViewer), 0);

    /// <summary>Bindable property for <see cref="PageCount"/>.</summary>
    public static readonly BindableProperty PageCountProperty = PageCountPropertyKey.BindableProperty;

    /// <summary>Bindable property for <see cref="Zoom"/>.</summary>
    public static readonly BindableProperty ZoomProperty = BindableProperty.Create(
        nameof(Zoom), typeof(double), typeof(PdfViewer), 1d);

    /// <summary>Bindable property for <see cref="MinZoom"/>.</summary>
    public static readonly BindableProperty MinZoomProperty = BindableProperty.Create(
        nameof(MinZoom), typeof(double), typeof(PdfViewer), 1d);

    /// <summary>Bindable property for <see cref="MaxZoom"/>.</summary>
    public static readonly BindableProperty MaxZoomProperty = BindableProperty.Create(
        nameof(MaxZoom), typeof(double), typeof(PdfViewer), 5d);

    /// <summary>Bindable property for <see cref="ScrollMode"/>.</summary>
    public static readonly BindableProperty ScrollModeProperty = BindableProperty.Create(
        nameof(ScrollMode), typeof(PdfScrollMode), typeof(PdfViewer), PdfScrollMode.Vertical,
        propertyChanged: static (b, _, _) => ((PdfViewer)b).UpdateLayout());

    /// <summary>Bindable property for <see cref="FitMode"/>.</summary>
    public static readonly BindableProperty FitModeProperty = BindableProperty.Create(
        nameof(FitMode), typeof(PdfFitMode), typeof(PdfViewer), PdfFitMode.Width,
        propertyChanged: static (b, _, _) => ((PdfViewer)b).UpdateLayout());

    /// <summary>Bindable property for <see cref="PageSpacing"/>.</summary>
    public static readonly BindableProperty PageSpacingProperty = BindableProperty.Create(
        nameof(PageSpacing), typeof(double), typeof(PdfViewer), 8d,
        propertyChanged: static (b, _, _) => ((PdfViewer)b).UpdateLayout());

    /// <summary>Bindable property for <see cref="NightMode"/>.</summary>
    public static readonly BindableProperty NightModeProperty = BindableProperty.Create(
        nameof(NightMode), typeof(bool), typeof(PdfViewer), false);

    /// <summary>Bindable property for <see cref="ShowThumbnailsButton"/>.</summary>
    public static readonly BindableProperty ShowThumbnailsButtonProperty = BindableProperty.Create(
        nameof(ShowThumbnailsButton), typeof(bool), typeof(PdfViewer), true);

    /// <summary>Bindable property for <see cref="ThumbnailsPosition"/>.</summary>
    public static readonly BindableProperty ThumbnailsPositionProperty = BindableProperty.Create(
        nameof(ThumbnailsPosition), typeof(PdfThumbnailsPosition), typeof(PdfViewer), PdfThumbnailsPosition.Bottom);

    /// <summary>Bindable property for <see cref="IsThumbnailsOpen"/>.</summary>
    public static readonly BindableProperty IsThumbnailsOpenProperty = BindableProperty.Create(
        nameof(IsThumbnailsOpen), typeof(bool), typeof(PdfViewer), false, BindingMode.TwoWay);

    /// <summary>Bindable property for <see cref="ThumbnailSize"/>.</summary>
    public static readonly BindableProperty ThumbnailSizeProperty = BindableProperty.Create(
        nameof(ThumbnailSize), typeof(double), typeof(PdfViewer), double.NaN);

    private static readonly BindablePropertyKey IsLoadingPropertyKey = BindableProperty.CreateReadOnly(
        nameof(IsLoading), typeof(bool), typeof(PdfViewer), false);

    /// <summary>Bindable property for <see cref="IsLoading"/>.</summary>
    public static readonly BindableProperty IsLoadingProperty = IsLoadingPropertyKey.BindableProperty;

    private readonly PageDrawable _drawable = new();
    private readonly GraphicsView _canvas;
    private readonly ScrollView _scroll;
    private readonly BoxView _extent;
    private readonly IDispatcher? _dispatcher;

    private DocumentSession? _session;
    private PageImageSet? _images;
    private CancellationTokenSource? _loadCancellation;
    private Task _closing = Task.CompletedTask;
    private bool _settingSourceFromCode;
    private bool _settingPageFromViewer;
    private Point _scrollOffset;
    private Point? _pendingScroll;
    private (int PageIndex, double Offset)? _scrollTarget;
    private bool _scrollingToTarget;
    private double? _density;

    /// <summary>Creates the viewer.</summary>
    public PdfViewer()
    {
        _dispatcher = Microsoft.Maui.Dispatching.Dispatcher.GetForCurrentThread();

        // The pages are drawn on one canvas the size of the viewer. In front of it, a native scroll view whose only
        // content is an empty box as large as the document: it gives the scroll extent, the scroll bars and the
        // platform's own scrolling, and the canvas follows its offset.
        _canvas = new GraphicsView { Drawable = _drawable, InputTransparent = true };
        _extent = new BoxView
        {
            Color = Colors.Transparent,
            InputTransparent = true,
            HorizontalOptions = LayoutOptions.Start,
            VerticalOptions = LayoutOptions.Start,
            WidthRequest = 0,
            HeightRequest = 0,
        };
        _extent.SizeChanged += (_, _) => ApplyPendingScroll();
        _scroll = new ScrollView { Content = _extent, Orientation = ScrollOrientation.Vertical };
        _scroll.Scrolled += (_, e) => OnScrolled(new Point(e.ScrollX, e.ScrollY));
        Content = new Grid { Children = { _canvas, _scroll } };

        _drawable.Overlays = Overlays;
        ((INotifyCollectionChanged)Overlays).CollectionChanged += (_, _) => _canvas.Invalidate();
    }

    /// <summary>The document to show. Accepts a string: a path, the name of an app asset or a URL.</summary>
    public PdfSource? Source
    {
        get => (PdfSource?)GetValue(SourceProperty);
        set => SetValue(SourceProperty, value);
    }

    /// <summary>The current page, starting from 1. Two-way by default.</summary>
    public int CurrentPage
    {
        get => (int)GetValue(CurrentPageProperty);
        set => SetValue(CurrentPageProperty, value);
    }

    /// <summary>The number of pages of the open document; 0 when none is open.</summary>
    public int PageCount
    {
        get => (int)GetValue(PageCountProperty);
        private set => SetValue(PageCountPropertyKey, value);
    }

    /// <summary>The zoom factor. Default: 1.</summary>
    public double Zoom
    {
        get => (double)GetValue(ZoomProperty);
        set => SetValue(ZoomProperty, value);
    }

    /// <summary>The smallest zoom factor. Default: 1.</summary>
    public double MinZoom
    {
        get => (double)GetValue(MinZoomProperty);
        set => SetValue(MinZoomProperty, value);
    }

    /// <summary>The largest zoom factor. Default: 5.</summary>
    public double MaxZoom
    {
        get => (double)GetValue(MaxZoomProperty);
        set => SetValue(MaxZoomProperty, value);
    }

    /// <summary>How pages are laid out and scrolled. Default: <see cref="PdfScrollMode.Vertical"/>.</summary>
    public PdfScrollMode ScrollMode
    {
        get => (PdfScrollMode)GetValue(ScrollModeProperty);
        set => SetValue(ScrollModeProperty, value);
    }

    /// <summary>How a page is sized at zoom 1. Default: <see cref="PdfFitMode.Width"/>.</summary>
    public PdfFitMode FitMode
    {
        get => (PdfFitMode)GetValue(FitModeProperty);
        set => SetValue(FitModeProperty, value);
    }

    /// <summary>Space between pages, in device-independent units. Default: 8.</summary>
    public double PageSpacing
    {
        get => (double)GetValue(PageSpacingProperty);
        set => SetValue(PageSpacingProperty, value);
    }

    /// <summary>Inverts the colors for reading in the dark. Applied while drawing, without rendering again.</summary>
    public bool NightMode
    {
        get => (bool)GetValue(NightModeProperty);
        set => SetValue(NightModeProperty, value);
    }

    /// <summary>Shows the button that opens the thumbnails panel. Default: true.</summary>
    public bool ShowThumbnailsButton
    {
        get => (bool)GetValue(ShowThumbnailsButtonProperty);
        set => SetValue(ShowThumbnailsButtonProperty, value);
    }

    /// <summary>The side where the thumbnails panel opens. Default: <see cref="PdfThumbnailsPosition.Bottom"/>.</summary>
    public PdfThumbnailsPosition ThumbnailsPosition
    {
        get => (PdfThumbnailsPosition)GetValue(ThumbnailsPositionProperty);
        set => SetValue(ThumbnailsPositionProperty, value);
    }

    /// <summary>Whether the thumbnails panel is open. Two-way, so the app can open and close it from code.</summary>
    public bool IsThumbnailsOpen
    {
        get => (bool)GetValue(IsThumbnailsOpenProperty);
        set => SetValue(IsThumbnailsOpenProperty, value);
    }

    /// <summary>
    /// Width of the thumbnails. Default: <see cref="double.NaN"/>, which means 96 on phones and 128 on tablets and desktops.
    /// </summary>
    public double ThumbnailSize
    {
        get => (double)GetValue(ThumbnailSizeProperty);
        set => SetValue(ThumbnailSizeProperty, value);
    }

    /// <summary>True while the document is being loaded or downloaded.</summary>
    public bool IsLoading
    {
        get => (bool)GetValue(IsLoadingProperty);
        private set => SetValue(IsLoadingPropertyKey, value);
    }

    /// <summary>
    /// Layers drawn on top of the pages: watermarks, search highlights and, later, annotations.
    /// </summary>
    public IList<IPdfPageOverlay> Overlays { get; } = new ObservableCollection<IPdfPageOverlay>();

    /// <summary>Raised when a document is open; carries the page count and the metadata.</summary>
    public event EventHandler<PdfDocumentLoadedEventArgs>? DocumentLoaded;

    /// <summary>Raised when <see cref="CurrentPage"/> changes.</summary>
    public event EventHandler<PdfPageChangedEventArgs>? PageChanged;

    /// <summary>Raised when the document is password-protected: the app supplies the password.</summary>
    public event EventHandler<PdfPasswordRequestedEventArgs>? PasswordRequested;

    /// <summary>Raised when the document cannot be opened, with a typed reason.</summary>
    public event EventHandler<PdfLoadFailedEventArgs>? LoadFailed;

    /// <summary>
    /// Opens a document from code. Same as setting <see cref="Source"/>, but awaitable: the task ends when the document
    /// is open (<see cref="DocumentLoaded"/>) or cannot be opened (<see cref="LoadFailed"/>); it does not throw for a
    /// document that cannot be opened. Opening another document, or setting <see cref="Source"/>, ends it too.
    /// </summary>
    /// <exception cref="OperationCanceledException"><paramref name="cancellationToken"/> was cancelled.</exception>
    /// <exception cref="InvalidOperationException">The viewer is not registered: <c>UsePdfViewer()</c> was not called.</exception>
    public Task LoadAsync(PdfSource source, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(source);

        _settingSourceFromCode = true;
        try
        {
            Source = source;
        }
        finally
        {
            _settingSourceFromCode = false;
        }

        var services = Services ?? throw new InvalidOperationException(
            "The viewer has no services yet: add it to a page of a running app, with UsePdfViewer() in MauiProgram.CreateMauiApp.");
        return OpenAsync(services, source, cancellationToken);
    }

    /// <summary>
    /// Scrolls to a page, starting from 1. Out-of-range values are clamped to the document. The task ends when the
    /// page is on screen; setting <see cref="CurrentPage"/> does the same without animation.
    /// </summary>
    public Task GoToPageAsync(int page, bool animate = true)
    {
        if (PageCount == 0)
        {
            return Task.CompletedTask;
        }

        page = Math.Clamp(page, 1, PageCount);
        SetCurrentPageFromViewer(page);
        return ScrollToPageAsync(page, animate);
    }

    /// <summary>Sets the zoom factor, clamped between <see cref="MinZoom"/> and <see cref="MaxZoom"/>.</summary>
    public void ZoomTo(double zoom) => Zoom = Math.Clamp(zoom, MinZoom, MaxZoom);

    private void OnCurrentPageChanged(int oldPage, int newPage)
    {
        PageChanged?.Invoke(this, new PdfPageChangedEventArgs(oldPage, newPage));

        // Set by the app, e.g. through a binding: show that page.
        if (!_settingPageFromViewer && PageCount > 0)
        {
            _ = ScrollToPageAsync(Math.Clamp(newPage, 1, PageCount), animate: false);
        }
    }

    /// <summary>
    /// The services of the app. Tests set it; otherwise those of the handler, or of the running app.
    /// </summary>
    internal IServiceProvider? Services
    {
        get => _services ?? Handler?.MauiContext?.Services ?? IPlatformApplication.Current?.Services;
        set => _services = value;
    }

    private IServiceProvider? _services;

    /// <summary>The open document; <see langword="null"/> when none is open.</summary>
    internal DocumentSession? Session => _session;

    /// <summary>The position of the pages for the current size; <see langword="null"/> before both are known.</summary>
    internal Viewport? PageLayout { get; private set; }

    /// <summary>Ends when the last closed document has released its renderer.</summary>
    internal Task Closing => _closing;

    /// <summary>The images of the pages around the window; <see langword="null"/> when no document is open.</summary>
    internal PageImageSet? Images => _images;

    /// <summary>What draws the pages.</summary>
    internal PageDrawable Drawable => _drawable;

    /// <summary>The scroll offset the pages are drawn at.</summary>
    internal Point ScrollOffset => _scrollOffset;

    /// <summary>Pixels per device-independent unit, for the width of the page images. Tests set it.</summary>
    internal double Density
    {
        get => _density ??= ReadDensity();
        set => _density = value;
    }

    /// <inheritdoc />
    protected override void OnPropertyChanged(string? propertyName = null)
    {
        base.OnPropertyChanged(propertyName);
        if (propertyName == BackgroundColorProperty.PropertyName && BackgroundColor is { } background)
        {
            _drawable.Background = background;
            _canvas.Invalidate();
        }
    }

    /// <inheritdoc />
    protected override void OnSizeAllocated(double width, double height)
    {
        base.OnSizeAllocated(width, height);
        UpdateLayout();
    }

    /// <inheritdoc />
    protected override void OnHandlerChanged()
    {
        base.OnHandlerChanged();

        if (Handler is null)
        {
            // Off screen for good: release the renderer. Source is kept, and a new handler opens it again.
            CloseDocument();
        }
        else if (Source is not null && _session is null && _loadCancellation is null)
        {
            // A Source set in XAML before the viewer had its services.
            OnSourceChanged();
        }
    }

    private void OnSourceChanged()
    {
        if (_settingSourceFromCode)
        {
            return;
        }

        var source = Source;
        if (source is null)
        {
            CloseDocument();
            return;
        }

        var services = Services;
        if (services is null)
        {
            // Not attached yet: OnHandlerChanged opens it.
            CloseDocument();
            return;
        }

        _ = OpenFromSourceAsync(services, source);
    }

    private async Task OpenFromSourceAsync(IServiceProvider services, PdfSource source)
    {
        try
        {
            await OpenAsync(services, source, CancellationToken.None);
        }
        catch (Exception exception)
        {
            // Nobody awaits a load started by Source: a missing UsePdfViewer() still reaches the app.
            Trace.TraceError($"PdfViewer: {exception}");
            RaiseLoadFailed(PdfLoadFailedReason.NotSupported, exception);
        }
    }

    private async Task OpenAsync(IServiceProvider services, PdfSource source, CancellationToken cancellationToken)
    {
        CloseDocument();

        var loading = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        _loadCancellation = loading;
        IsLoading = true;

        try
        {
            var session = await DocumentSession.OpenAsync(services, source, AskPasswordAsync, loading.Token);
            if (!ReferenceEquals(_loadCancellation, loading))
            {
                // Another document was asked for in the meantime.
                await session.DisposeAsync();
                return;
            }

            _session = session;
            _loadCancellation = null;
            _images = new PageImageSet(session.Scheduler, Post);
            _images.ImageArrived += (_, _) => _canvas.Invalidate();
            _drawable.Images = _images;

            // A new document starts from its first page.
            _scrollTarget = null;
            SetScrollOffset(Point.Zero);
            SetCurrentPageFromViewer(1);
            UpdateLayout();

            RaiseDocumentLoaded(session.Info);
        }
        catch (OperationCanceledException) when (loading.IsCancellationRequested)
        {
            if (ReferenceEquals(_loadCancellation, loading))
            {
                _loadCancellation = null;
                IsLoading = false;
            }

            // Cancelled by the caller: they asked for it. Superseded by another document: nothing to report.
            cancellationToken.ThrowIfCancellationRequested();
        }
        catch (PdfLoadException exception)
        {
            if (ReferenceEquals(_loadCancellation, loading))
            {
                _loadCancellation = null;
                RaiseLoadFailed(exception.Reason, exception);
            }
        }
        catch when (ReferenceEquals(_loadCancellation, loading))
        {
            _loadCancellation = null;
            IsLoading = false;
            throw;
        }
        finally
        {
            loading.Dispose();
        }
    }

    private async Task<string?> AskPasswordAsync(bool isRetry)
    {
        var args = new PdfPasswordRequestedEventArgs(isRetry);
        RaisePasswordRequested(args);
        if (args.Deferral is not null)
        {
            await args.Deferral;
        }

        return args.Password;
    }

    /// <summary>Stops a load in progress and closes the open document, releasing its renderer in the background.</summary>
    private void CloseDocument()
    {
        if (_loadCancellation is { } loading)
        {
            _loadCancellation = null;
            loading.Cancel();
        }

        IsLoading = false;

        if (_images is { } images)
        {
            _images = null;
            _drawable.Images = null;
            images.Dispose();
        }

        if (_session is { } session)
        {
            _session = null;
            PageCount = 0;
            var previous = _closing;
            _closing = CloseAsync(previous, session);
        }

        UpdateLayout();
    }

    private static async Task CloseAsync(Task previous, DocumentSession session)
    {
        await previous.ConfigureAwait(false);
        try
        {
            await session.DisposeAsync().ConfigureAwait(false);
        }
        catch (Exception exception)
        {
            Trace.TraceError($"PdfViewer: closing the document failed: {exception}");
        }
    }

    /// <summary>
    /// Lays the pages out again: after opening, and when the size, the spacing or the modes change. The window stays
    /// on the same part of the same page, so rotating the device does not lose the place.
    /// </summary>
    private void UpdateLayout()
    {
        var previous = PageLayout;
        var layout = _session is { } session && Width > 0 && Height > 0
            ? Viewport.Create(session.PageSizes, new Size(Width, Height), PageSpacing, ScrollMode, FitMode)
            : null;

        if (previous is not null && layout is not null && layout.SameAs(previous))
        {
            return;
        }

        PageLayout = layout;
        _drawable.Layout = layout;
        _drawable.PageSizes = _session?.PageSizes ?? [];
        _scroll.Orientation = layout?.IsHorizontal == true ? ScrollOrientation.Horizontal : ScrollOrientation.Vertical;

        var extent = layout?.ContentSize ?? Size.Zero;
        var extentChanges = _extent.WidthRequest != extent.Width || _extent.HeightRequest != extent.Height;
        _extent.WidthRequest = extent.Width;
        _extent.HeightRequest = extent.Height;

        if (layout is null)
        {
            _pendingScroll = null;
            _canvas.Invalidate();
            return;
        }

        double offset;
        var page = Math.Clamp(CurrentPage, 1, layout.Pages.Count);
        if (previous is not null && previous.IsHorizontal == layout.IsHorizontal)
        {
            var (anchorPage, fraction) = previous.AnchorAt(Along(previous, _scrollOffset));
            offset = layout.OffsetOf(anchorPage, fraction);
        }
        else
        {
            offset = layout.OffsetOf(page - 1);
        }

        // The current page stays the same: a different size is not a different place in the document.
        _scrollTarget = (page - 1, offset);
        var point = ToPoint(layout, offset);
        SetScrollOffset(point);

        if (_scroll.Handler is not null)
        {
            // The native scroll view clamps to the old extent until its next layout pass.
            _pendingScroll = point;
            if (!extentChanges)
            {
                ApplyPendingScroll();
            }
        }
    }

    private void ApplyPendingScroll()
    {
        if (_pendingScroll is not { } point || _scroll.Handler is null)
        {
            return;
        }

        _pendingScroll = null;
        void Scroll() => _ = _scroll.ScrollToAsync(point.X, point.Y, animated: false);
        if (_dispatcher is null || !_dispatcher.Dispatch(Scroll))
        {
            Scroll();
        }
    }

    /// <summary>Called when the native scroll view moves, and by the tests in its place.</summary>
    internal void OnScrolled(Point offset)
    {
        SetScrollOffset(offset);

        if (PageLayout is not { } layout || PageCount == 0)
        {
            return;
        }

        var along = Along(layout, offset);
        if (_scrollTarget is { } target)
        {
            if (Math.Abs(along - target.Offset) < 1)
            {
                SetCurrentPageFromViewer(target.PageIndex + 1);
                return;
            }

            if (_scrollingToTarget)
            {
                // Animating towards a page: the pages on the way are not the current one.
                return;
            }

            _scrollTarget = null;
        }

        var index = layout.CurrentPageAt(along);
        if (index >= 0)
        {
            SetCurrentPageFromViewer(index + 1);
        }
    }

    private async Task ScrollToPageAsync(int page, bool animate)
    {
        if (PageLayout is not { } layout || page < 1 || page > layout.Pages.Count)
        {
            // Not laid out yet: UpdateLayout starts from CurrentPage.
            return;
        }

        var offset = layout.OffsetOf(page - 1);
        _scrollTarget = (page - 1, offset);
        var point = ToPoint(layout, offset);

        if (_scroll.Handler is null)
        {
            OnScrolled(point);
            return;
        }

        _scrollingToTarget = true;
        try
        {
            await _scroll.ScrollToAsync(point.X, point.Y, animate);
        }
        finally
        {
            _scrollingToTarget = false;
        }

        // The last Scrolled event can arrive before or after the end of the scroll: the page is the one asked for.
        if (_scrollTarget is { } target && target.PageIndex == page - 1)
        {
            SetCurrentPageFromViewer(page);
        }
    }

    private void SetScrollOffset(Point offset)
    {
        _scrollOffset = offset;
        _drawable.ScrollOffset = offset;
        RequestPages();
        _canvas.Invalidate();
    }

    /// <summary>Asks for the visible pages at the resolution of the screen, and for one page on each side.</summary>
    private void RequestPages()
    {
        if (_images is not { } images)
        {
            return;
        }

        if (PageLayout is not { } layout)
        {
            images.Update([]);
            return;
        }

        var window = new Rect(_scrollOffset, layout.WindowSize);
        var (first, last) = layout.VisiblePages(window, nearby: 0);
        if (last < first)
        {
            images.Update([]);
            return;
        }

        var density = Density;
        var from = Math.Max(0, first - 1);
        var to = Math.Min(layout.Pages.Count - 1, last + 1);
        var wanted = new List<PageRequest>(to - from + 1);
        for (var index = from; index <= to; index++)
        {
            // Layout arithmetic leaves 400.00000000000006 where 400 was meant: that is not one more pixel.
            var width = Math.Max(1, (int)Math.Ceiling((layout.Pages[index].Width * density) - 0.01));
            var priority = index >= first && index <= last ? RenderPriority.Visible : RenderPriority.Nearby;
            wanted.Add(new PageRequest(index, width, priority));
        }

        images.Update(wanted);
    }

    private void SetCurrentPageFromViewer(int page)
    {
        _settingPageFromViewer = true;
        try
        {
            CurrentPage = page;
        }
        finally
        {
            _settingPageFromViewer = false;
        }
    }

    // Images arrive on the render worker; they are handed over on the UI thread.
    private void Post(Action action)
    {
        if (_dispatcher is null || !_dispatcher.Dispatch(action))
        {
            action();
        }
    }

    private static double Along(Viewport layout, Point offset) => layout.IsHorizontal ? offset.X : offset.Y;

    private static Point ToPoint(Viewport layout, double offset) => layout.IsHorizontal ? new Point(offset, 0) : new Point(0, offset);

    private static double ReadDensity()
    {
        try
        {
            var density = DeviceDisplay.Current.MainDisplayInfo.Density;
            return density > 0 ? density : 1;
        }
        catch (Exception exception) when (exception is NotImplementedException or InvalidOperationException)
        {
            // No display: tests, or a platform without the API.
            return 1;
        }
    }

    // Raisers for the loading pipeline; kept here so the events are part of the public surface from the start.
    internal void RaiseDocumentLoaded(PdfDocumentInfo document)
    {
        PageCount = document.PageCount;
        IsLoading = false;
        DocumentLoaded?.Invoke(this, new PdfDocumentLoadedEventArgs(document));
    }

    internal void RaisePasswordRequested(PdfPasswordRequestedEventArgs args) => PasswordRequested?.Invoke(this, args);

    internal void RaiseLoadFailed(PdfLoadFailedReason reason, Exception? exception)
    {
        IsLoading = false;
        LoadFailed?.Invoke(this, new PdfLoadFailedEventArgs(reason, exception));
    }
}
