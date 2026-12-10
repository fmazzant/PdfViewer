using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.Diagnostics;
using Mafesoft.Maui.PdfViewer.Layout;
using Mafesoft.Maui.PdfViewer.Rendering;
using Microsoft.Maui.Controls.Shapes;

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
        nameof(Zoom), typeof(double), typeof(PdfViewer), 1d, BindingMode.TwoWay,
        propertyChanged: static (b, o, n) => ((PdfViewer)b).OnZoomChanged((double)o, (double)n),
        coerceValue: static (b, v) => ((PdfViewer)b).CoerceZoom((double)v));

    /// <summary>Bindable property for <see cref="MinZoom"/>.</summary>
    public static readonly BindableProperty MinZoomProperty = BindableProperty.Create(
        nameof(MinZoom), typeof(double), typeof(PdfViewer), 1d,
        propertyChanged: static (b, _, _) => ((PdfViewer)b).Zoom = ((PdfViewer)b).Zoom);

    /// <summary>Bindable property for <see cref="MaxZoom"/>.</summary>
    public static readonly BindableProperty MaxZoomProperty = BindableProperty.Create(
        nameof(MaxZoom), typeof(double), typeof(PdfViewer), 5d,
        propertyChanged: static (b, _, _) => ((PdfViewer)b).Zoom = ((PdfViewer)b).Zoom);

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
        nameof(NightMode), typeof(bool), typeof(PdfViewer), false,
        propertyChanged: static (b, _, n) => ((PdfViewer)b).OnNightModeChanged((bool)n));

    /// <summary>Bindable property for <see cref="BackgroundImageSource"/>.</summary>
    public static readonly BindableProperty BackgroundImageSourceProperty = BindableProperty.Create(
        nameof(BackgroundImageSource), typeof(ImageSource), typeof(PdfViewer), null,
        propertyChanged: static (b, _, n) => ((PdfViewer)b).OnBackgroundImageChanged((ImageSource?)n));

    /// <summary>Bindable property for <see cref="BackgroundImageAspect"/>.</summary>
    public static readonly BindableProperty BackgroundImageAspectProperty = BindableProperty.Create(
        nameof(BackgroundImageAspect), typeof(Aspect), typeof(PdfViewer), Aspect.AspectFill,
        propertyChanged: static (b, _, n) => ((PdfViewer)b)._backgroundImage.Aspect = (Aspect)n);

    /// <summary>Bindable property for <see cref="ShowPageIndicator"/>.</summary>
    public static readonly BindableProperty ShowPageIndicatorProperty = BindableProperty.Create(
        nameof(ShowPageIndicator), typeof(bool), typeof(PdfViewer), true,
        propertyChanged: static (b, _, _) => ((PdfViewer)b).UpdatePageIndicator());

    /// <summary>Bindable property for <see cref="PageIndicatorFormat"/>.</summary>
    public static readonly BindableProperty PageIndicatorFormatProperty = BindableProperty.Create(
        nameof(PageIndicatorFormat), typeof(string), typeof(PdfViewer), "{0} / {1}",
        propertyChanged: static (b, _, _) => ((PdfViewer)b).UpdatePageIndicator());

    /// <summary>Bindable property for <see cref="ShowThumbnailsButton"/>.</summary>
    public static readonly BindableProperty ShowThumbnailsButtonProperty = BindableProperty.Create(
        nameof(ShowThumbnailsButton), typeof(bool), typeof(PdfViewer), true,
        propertyChanged: static (b, _, _) => ((PdfViewer)b).ApplyPanelLayout());

    /// <summary>Bindable property for <see cref="ThumbnailsPosition"/>.</summary>
    public static readonly BindableProperty ThumbnailsPositionProperty = BindableProperty.Create(
        nameof(ThumbnailsPosition), typeof(PdfThumbnailsPosition), typeof(PdfViewer), PdfThumbnailsPosition.Bottom,
        propertyChanged: static (b, _, _) => ((PdfViewer)b).ApplyPanelLayout());

    /// <summary>Bindable property for <see cref="IsThumbnailsOpen"/>.</summary>
    public static readonly BindableProperty IsThumbnailsOpenProperty = BindableProperty.Create(
        nameof(IsThumbnailsOpen), typeof(bool), typeof(PdfViewer), false, BindingMode.TwoWay,
        propertyChanged: static (b, _, _) => ((PdfViewer)b).ApplyPanelLayout());

    /// <summary>Bindable property for <see cref="ThumbnailSize"/>.</summary>
    public static readonly BindableProperty ThumbnailSizeProperty = BindableProperty.Create(
        nameof(ThumbnailSize), typeof(double), typeof(PdfViewer), double.NaN,
        propertyChanged: static (b, _, _) => ((PdfViewer)b).ApplyPanelLayout());

    /// <summary>Bindable property for <see cref="ShowLoadingIndicator"/>.</summary>
    public static readonly BindableProperty ShowLoadingIndicatorProperty = BindableProperty.Create(
        nameof(ShowLoadingIndicator), typeof(bool), typeof(PdfViewer), true,
        propertyChanged: static (b, _, _) => ((PdfViewer)b).UpdateLoadingIndicator());

    private static readonly BindablePropertyKey IsLoadingPropertyKey = BindableProperty.CreateReadOnly(
        nameof(IsLoading), typeof(bool), typeof(PdfViewer), false);

    /// <summary>Bindable property for <see cref="IsLoading"/>.</summary>
    public static readonly BindableProperty IsLoadingProperty = IsLoadingPropertyKey.BindableProperty;

    private static readonly BindablePropertyKey LoadingProgressPropertyKey = BindableProperty.CreateReadOnly(
        nameof(LoadingProgress), typeof(double), typeof(PdfViewer), 0d);

    /// <summary>Bindable property for <see cref="LoadingProgress"/>.</summary>
    public static readonly BindableProperty LoadingProgressProperty = LoadingProgressPropertyKey.BindableProperty;

    private readonly PageDrawable _drawable = new();
    private readonly GraphicsView _canvas;
    private readonly Image _backgroundImage;
    private readonly ScrollView _scroll;
    private readonly BoxView _extent;
    private readonly Grid _pagesArea;
    private readonly PdfThumbnails _panel;
    private readonly GraphicsView _button;
    private readonly Label _pageLabel;
    private readonly Border _pageIndicator;
    private readonly ActivityIndicator _loadingSpinner;
    private readonly ProgressBar _loadingBar;
    private readonly Label _loadingLabel;
    private readonly Border _loadingIndicator;
    private readonly IDispatcher? _dispatcher;
    private bool? _isPhone;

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
    private bool _pinching;
    private double _pinchScale = 1;
    private Point _pinchAnchor;
    private Point? _zoomAnchor;
    private int _snapVersion;
    private int _indicatorVersion;

    /// <summary>How long the scroll must rest before a single-page viewer settles on a page.</summary>
    private static readonly TimeSpan SnapDelay = TimeSpan.FromMilliseconds(150);

    /// <summary>How long the page indicator stays once the scroll rests, before it fades out.</summary>
    internal static readonly TimeSpan PageIndicatorDelay = TimeSpan.FromMilliseconds(1200);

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
            BackgroundColor = Colors.Transparent,
            HorizontalOptions = LayoutOptions.Start,
            VerticalOptions = LayoutOptions.Start,
            WidthRequest = 0,
            HeightRequest = 0,
        };
        _extent.SizeChanged += (_, _) => ApplyPendingScroll();

        // The gestures sit on the content of the scroll view, so that dragging still scrolls natively.
        var pinch = new PinchGestureRecognizer();
        pinch.PinchUpdated += OnPinchGesture;
        var doubleTap = new TapGestureRecognizer { NumberOfTapsRequired = 2 };
        doubleTap.Tapped += (_, e) =>
        {
            if (e.GetPosition(_pagesArea) is { } position)
            {
                OnDoubleTapped(position);
            }
        };
        _extent.GestureRecognizers.Add(pinch);
        _extent.GestureRecognizers.Add(doubleTap);

        // Both directions: zoomed in, a page is wider and taller than the viewer.
        _scroll = new ScrollView { Content = _extent, Orientation = ScrollOrientation.Both };
        _scroll.Scrolled += (_, e) => OnScrolled(new Point(e.ScrollX, e.ScrollY));

        // Behind the canvas, which leaves the space around the pages unpainted while there is an image.
        _backgroundImage = new Image { Aspect = Aspect.AspectFill, InputTransparent = true, IsVisible = false };
        _pagesArea = new Grid { Children = { _backgroundImage, _canvas, _scroll } };

        // The built-in thumbnails: the same control an app can place itself, opened by a round button in a corner.
        _panel = new PdfThumbnails { IsVisible = false };
        _panel.PageTapped += (_, _) => OnThumbnailTapped();
        _button = new GraphicsView
        {
            Drawable = new ThumbnailsButtonDrawable(),
            WidthRequest = ThumbnailsButtonDrawable.Size,
            HeightRequest = ThumbnailsButtonDrawable.Size,
            IsVisible = false,
        };
        var toggle = new TapGestureRecognizer();
        toggle.Tapped += (_, _) => IsThumbnailsOpen = !IsThumbnailsOpen;
        _button.GestureRecognizers.Add(toggle);
        SemanticProperties.SetDescription(_button, "Page thumbnails");
        SemanticProperties.SetHint(_button, "Opens and closes the page thumbnails");

        // "3 / 12" at the top of the pages, away from the button and the panel; taps go through it.
        _pageLabel = new Label
        {
            TextColor = Colors.White,
            FontSize = 13,
            HorizontalTextAlignment = TextAlignment.Center,
            VerticalTextAlignment = TextAlignment.Center,
        };
        _pageIndicator = new Border
        {
            Content = _pageLabel,
            BackgroundColor = Color.FromArgb("#99000000"),
            Stroke = Colors.Transparent,
            StrokeThickness = 0,
            StrokeShape = new RoundRectangle { CornerRadius = 14 },
            Padding = new Thickness(12, 5),
            Margin = new Thickness(0, 12, 0, 0),
            HorizontalOptions = LayoutOptions.Center,
            VerticalOptions = LayoutOptions.Start,
            InputTransparent = true,
            IsVisible = false,
        };
        _pagesArea.Children.Add(_pageIndicator);

        // In the middle of the pages while a document loads: a spinner while the size is unknown, then a bar.
        _loadingSpinner = new ActivityIndicator
        {
            Color = Colors.White,
            WidthRequest = 32,
            HeightRequest = 32,
            HorizontalOptions = LayoutOptions.Center,
        };
        _loadingBar = new ProgressBar
        {
            ProgressColor = Colors.White,
            BackgroundColor = Color.FromArgb("#40FFFFFF"),
            WidthRequest = 160,
            HorizontalOptions = LayoutOptions.Center,
            IsVisible = false,
        };
        _loadingLabel = new Label
        {
            TextColor = Colors.White,
            FontSize = 13,
            HorizontalTextAlignment = TextAlignment.Center,
            IsVisible = false,
        };
        _loadingIndicator = new Border
        {
            Content = new VerticalStackLayout { Spacing = 8, Children = { _loadingSpinner, _loadingBar, _loadingLabel } },
            BackgroundColor = Color.FromArgb("#99000000"),
            Stroke = Colors.Transparent,
            StrokeThickness = 0,
            StrokeShape = new RoundRectangle { CornerRadius = 12 },
            Padding = new Thickness(20, 16),
            HorizontalOptions = LayoutOptions.Center,
            VerticalOptions = LayoutOptions.Center,
            InputTransparent = true,
            IsVisible = false,
        };
        SemanticProperties.SetDescription(_loadingIndicator, "Loading document");
        _pagesArea.Children.Add(_loadingIndicator);

        // Nothing drawn outside the viewer, whatever the platform does with the canvas or the scroll view.
        _pagesArea.IsClippedToBounds = true;
        Content = new Grid { IsClippedToBounds = true, Children = { _pagesArea, _panel, _button } };

        _drawable.Overlays = Overlays;
        ((INotifyCollectionChanged)Overlays).CollectionChanged += (_, _) => _canvas.Invalidate();

        _panel.Viewer = this;
        ApplyPanelLayout();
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

    /// <summary>
    /// The zoom factor, between <see cref="MinZoom"/> and <see cref="MaxZoom"/>; 1 is the page as <see cref="FitMode"/>
    /// sizes it. Two-way: pinching and double tapping change it. Default: 1.
    /// </summary>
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

    /// <summary>
    /// Inverts the colors of the pages for reading in the dark, and darkens the space around them. Applied while
    /// drawing, without rendering again. Overlays keep their colors.
    /// </summary>
    public bool NightMode
    {
        get => (bool)GetValue(NightModeProperty);
        set => SetValue(NightModeProperty, value);
    }

    /// <summary>
    /// An image behind the pages, in place of the background color; also in night mode. Null, the default, for none.
    /// </summary>
    public ImageSource? BackgroundImageSource
    {
        get => (ImageSource?)GetValue(BackgroundImageSourceProperty);
        set => SetValue(BackgroundImageSourceProperty, value);
    }

    /// <summary>How <see cref="BackgroundImageSource"/> fills the viewer. Default: <see cref="Aspect.AspectFill"/>.</summary>
    public Aspect BackgroundImageAspect
    {
        get => (Aspect)GetValue(BackgroundImageAspectProperty);
        set => SetValue(BackgroundImageAspectProperty, value);
    }

    /// <summary>
    /// Shows the current page and the page count over the pages while they scroll; it fades out once they rest.
    /// Default: true.
    /// </summary>
    public bool ShowPageIndicator
    {
        get => (bool)GetValue(ShowPageIndicatorProperty);
        set => SetValue(ShowPageIndicatorProperty, value);
    }

    /// <summary>
    /// The text of the page indicator: <c>{0}</c> is the current page, <c>{1}</c> the page count.
    /// Default: <c>"{0} / {1}"</c>; for example <c>"Pagina {0} di {1}"</c>.
    /// </summary>
    public string PageIndicatorFormat
    {
        get => (string)GetValue(PageIndicatorFormatProperty);
        set => SetValue(PageIndicatorFormatProperty, value);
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

    /// <summary>
    /// Shows a loading indicator in the middle of the viewer while a document loads: a spinner while its size is
    /// unknown, then a progress bar with the percentage. Turn it off to show an indicator of the app's own, bound to
    /// <see cref="IsLoading"/> and <see cref="LoadingProgress"/>. Default: true.
    /// </summary>
    public bool ShowLoadingIndicator
    {
        get => (bool)GetValue(ShowLoadingIndicatorProperty);
        set => SetValue(ShowLoadingIndicatorProperty, value);
    }

    /// <summary>True while the document is being loaded or downloaded.</summary>
    public bool IsLoading
    {
        get => (bool)GetValue(IsLoadingProperty);
        private set => SetValue(IsLoadingPropertyKey, value);
    }

    /// <summary>
    /// How much of the document is downloaded or copied, from 0 to 1, e.g. for a <c>ProgressBar</c>. It stays 0
    /// while the size is unknown, as for a download without a length: show an indeterminate indicator with
    /// <see cref="IsLoading"/> then. 1 once the document is open, 0 again when it is closed.
    /// </summary>
    public double LoadingProgress
    {
        get => (double)GetValue(LoadingProgressProperty);
        private set => SetValue(LoadingProgressPropertyKey, value);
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

    /// <summary>
    /// Sets the zoom factor, clamped between <see cref="MinZoom"/> and <see cref="MaxZoom"/>, keeping the center of
    /// the viewer where it is.
    /// </summary>
    public void ZoomTo(double zoom) => Zoom = zoom;

    /// <summary>The zoom of a double tap that zooms in, relative to <see cref="MinZoom"/>.</summary>
    internal const double DoubleTapZoom = 2;

    private double CoerceZoom(double zoom)
        => double.IsFinite(zoom) && zoom > 0 ? Math.Max(MinZoom, Math.Min(MaxZoom, zoom)) : Zoom;

    private void UpdatePageIndicator()
    {
        if (_pageIndicator is null)
        {
            // Called by a property set before the constructor ended.
            return;
        }

        var count = PageCount;
        if (!ShowPageIndicator || count == 0)
        {
            HidePageIndicator();
        }

        if (count > 0)
        {
            var format = string.IsNullOrEmpty(PageIndicatorFormat) ? "{0} / {1}" : PageIndicatorFormat;
            try
            {
                _pageLabel.Text = string.Format(System.Globalization.CultureInfo.CurrentCulture, format, CurrentPage, count);
            }
            catch (FormatException)
            {
                _pageLabel.Text = $"{CurrentPage} / {count}";
            }
        }
    }

    private void UpdateLoadingIndicator()
    {
        if (_loadingIndicator is null)
        {
            // Called by a property set before the constructor ended.
            return;
        }

        var visible = ShowLoadingIndicator && IsLoading;
        var progress = Math.Clamp(LoadingProgress, 0, 1);
        var known = progress > 0;

        _loadingIndicator.IsVisible = visible;
        _loadingSpinner.IsRunning = visible && !known;
        _loadingSpinner.IsVisible = !known;
        _loadingBar.IsVisible = known;
        _loadingBar.Progress = progress;
        _loadingLabel.IsVisible = known;
        _loadingLabel.Text = progress.ToString("P0", System.Globalization.CultureInfo.CurrentCulture);
    }

    /// <summary>Shows the page indicator while the pages scroll; it fades out once they rest.</summary>
    private void RevealPageIndicator()
    {
        if (!ShowPageIndicator || PageCount == 0)
        {
            return;
        }

        _pageIndicator.AbortAnimation("FadeTo");
        _pageIndicator.Opacity = 1;
        _pageIndicator.IsVisible = true;
        var version = ++_indicatorVersion;
        _ = FadePageIndicatorLaterAsync(version);
    }

    private async Task FadePageIndicatorLaterAsync(int version)
    {
        await Task.Delay(PageIndicatorDelay).ConfigureAwait(false);
        PostToUi(async () =>
        {
            if (version != _indicatorVersion)
            {
                return;
            }

            try
            {
                await _pageIndicator.FadeToAsync(0, 250);
            }
            catch (Exception exception)
            {
                // No animation without a handler: hidden at once.
                Trace.TraceWarning($"PdfViewer: the page indicator cannot fade out: {exception.Message}");
            }

            if (version == _indicatorVersion)
            {
                _pageIndicator.IsVisible = false;
            }
        });
    }

    private void HidePageIndicator()
    {
        ++_indicatorVersion;
        _pageIndicator.AbortAnimation("FadeTo");
        _pageIndicator.IsVisible = false;
    }

    private void OnBackgroundImageChanged(ImageSource? source)
    {
        _backgroundImage.Source = source;
        _backgroundImage.IsVisible = source is not null;
        _drawable.FillsBackground = source is null;
        _canvas.Invalidate();
    }

    private void OnNightModeChanged(bool nightMode)
    {
        _drawable.NightMode = nightMode;
        _canvas.Invalidate();
    }

    /// <summary>Zooms around the point of a pinch or a double tap, or around the center of the viewer.</summary>
    private void OnZoomChanged(double oldZoom, double newZoom)
    {
        var anchor = _zoomAnchor ?? new Point(PagesSize.Width / 2, PagesSize.Height / 2);
        _zoomAnchor = null;

        if (PageLayout is not { } layout)
        {
            RefreshView();
            return;
        }

        var extentChanges = SetExtent(layout.ContentSizeAt(newZoom));
        var offset = layout.Rezoom(_scrollOffset, anchor, oldZoom, newZoom);
        _scrollTarget = null;
        SetScrollOffset(offset);
        QueueNativeScroll(offset, extentChanges);
        UpdateCurrentPage(layout);
    }

    private void OnPinchGesture(object? sender, PinchGestureUpdatedEventArgs e)
    {
        switch (e.Status)
        {
            case GestureStatus.Started:
                OnPinchStarted();
                break;
            case GestureStatus.Running:
                // The origin is relative to the scroll content, which is as large as the zoomed document.
                var anchor = new Point(
                    (e.ScaleOrigin.X * _extent.Width) - _scrollOffset.X,
                    (e.ScaleOrigin.Y * _extent.Height) - _scrollOffset.Y);
                OnPinchUpdated(e.Scale, anchor);
                break;
            case GestureStatus.Completed:
                OnPinchEnded(cancelled: false);
                break;
            case GestureStatus.Canceled:
                OnPinchEnded(cancelled: true);
                break;
        }
    }

    /// <summary>A pinch begins: until it ends, the pages are scaled as they are, without rendering.</summary>
    internal void OnPinchStarted()
    {
        if (PageLayout is null)
        {
            return;
        }

        _pinching = true;
        _pinchScale = 1;
        _pinchAnchor = new Point(PagesSize.Width / 2, PagesSize.Height / 2);
    }

    /// <summary>A pinch moves.</summary>
    /// <param name="scale">The change of scale since the previous update, as MAUI reports it.</param>
    /// <param name="anchor">The center of the pinch, in viewer coordinates.</param>
    internal void OnPinchUpdated(double scale, Point anchor)
    {
        if (!_pinching || !double.IsFinite(scale) || scale <= 0)
        {
            return;
        }

        _pinchScale = CoerceZoom(Zoom * _pinchScale * scale) / Zoom;
        _pinchAnchor = anchor;
        RefreshView();
    }

    /// <summary>A pinch ends: the zoom is set, and the pages are rendered again at their new size.</summary>
    internal void OnPinchEnded(bool cancelled)
    {
        if (!_pinching)
        {
            return;
        }

        _pinching = false;
        var zoom = Zoom * _pinchScale;
        if (cancelled || Math.Abs(zoom - Zoom) < 1e-6)
        {
            RefreshView();
            return;
        }

        var before = Zoom;
        _zoomAnchor = _pinchAnchor;
        Zoom = zoom;
        _zoomAnchor = null;
        if (Zoom == before)
        {
            RefreshView();
        }
    }

    /// <summary>A double tap zooms in around the point, or back to <see cref="MinZoom"/> when zoomed in.</summary>
    internal void OnDoubleTapped(Point position)
    {
        if (PageLayout is null || _pinching)
        {
            return;
        }

        var zoom = Zoom > MinZoom + 0.01 ? MinZoom : MinZoom * DoubleTapZoom;
        _zoomAnchor = position;
        Zoom = zoom;
        _zoomAnchor = null;
    }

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

    /// <summary>The page indicator and its text.</summary>
    internal View PageIndicator => _pageIndicator;

    internal string? PageIndicatorText => _pageLabel.Text;

    /// <summary>The image behind the pages.</summary>
    internal Image BackgroundImage => _backgroundImage;

    /// <summary>Raised when a document is opened or closed: <see cref="Session"/> changed.</summary>
    internal event EventHandler? SessionChanged;

    /// <summary>The built-in thumbnails panel.</summary>
    internal PdfThumbnails ThumbnailsPanel => _panel;

    /// <summary>The button that opens and closes the panel.</summary>
    internal View ThumbnailsButton => _button;

    /// <summary>
    /// The area of the pages: the viewer, less the thumbnails panel when it sits beside the pages.
    /// </summary>
    internal Size PagesSize => new(
        Math.Max(0, Width - _pagesArea.Margin.Left - _pagesArea.Margin.Right),
        Math.Max(0, Height - _pagesArea.Margin.Top - _pagesArea.Margin.Bottom));

    /// <summary>True on phones, where the panel covers the pages. Tests set it.</summary>
    internal bool IsPhone
    {
        get => _isPhone ??= ReadIsPhone();
        set
        {
            _isPhone = value;
            ApplyPanelLayout();
        }
    }

    /// <summary>The width of the thumbnails: <see cref="ThumbnailSize"/>, or 96 on phones and 128 elsewhere.</summary>
    internal double ResolvedThumbnailSize
        => double.IsFinite(ThumbnailSize) && ThumbnailSize > 0 ? ThumbnailSize : IsPhone ? 96 : 128;

    /// <summary>
    /// Whether the open panel sits beside the pages rather than over them: always on tablets and desktops, and on
    /// phones too when there is no button, since an app that keeps the panel open wants the pages beside it.
    /// </summary>
    internal bool IsPanelDocked => !IsPhone || !ShowThumbnailsButton;

    /// <summary>Runs an action on the UI thread; images arrive on the render worker.</summary>
    internal void PostToUi(Action action) => Post(action);

    /// <summary>Whether the built-in loading indicator is on screen. Tests read it.</summary>
    internal bool IsLoadingIndicatorVisible => _loadingIndicator.IsVisible;

    /// <summary>The scroll offset of the native scroll view, at <see cref="Zoom"/>.</summary>
    internal Point ScrollOffset => _scrollOffset;

    /// <summary>The size of the scroll content: the document at <see cref="Zoom"/>.</summary>
    internal Size ScrollExtent => new(_extent.WidthRequest, _extent.HeightRequest);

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
        else if (propertyName == CurrentPageProperty.PropertyName || propertyName == PageCountProperty.PropertyName)
        {
            UpdatePageIndicator();
        }
        else if (propertyName == IsLoadingProperty.PropertyName || propertyName == LoadingProgressProperty.PropertyName)
        {
            UpdateLoadingIndicator();
        }
    }

    /// <inheritdoc />
    protected override void OnSizeAllocated(double width, double height)
    {
        base.OnSizeAllocated(width, height);
        ApplyPanelLayout();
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
        LoadingProgress = 0;

        // Reported from the copy or the download; shown only while this load is still the one asked for.
        var progress = new ReportProgress(value => PostToUi(() =>
        {
            if (ReferenceEquals(_loadCancellation, loading))
            {
                LoadingProgress = value;
            }
        }));

        try
        {
            var session = await DocumentSession.OpenAsync(services, source, AskPasswordAsync, progress, loading.Token);
            if (!ReferenceEquals(_loadCancellation, loading))
            {
                // Another document was asked for in the meantime.
                await session.DisposeAsync();
                return;
            }

            _session = session;
            _loadCancellation = null;
            _images = new PageImageSet(session.Scheduler, Post, session.Cache, Caching.PageImageKind.Page);
            _images.ImageArrived += (_, _) => _canvas.Invalidate();
            _drawable.Images = _images;

            // A new document starts from its first page.
            _scrollTarget = null;
            SetScrollOffset(Point.Zero);
            SetCurrentPageFromViewer(1);
            ApplyPanelLayout();
            SessionChanged?.Invoke(this, EventArgs.Empty);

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
        LoadingProgress = 0;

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
            SessionChanged?.Invoke(this, EventArgs.Empty);
        }

        ApplyPanelLayout();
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
        var pages = PagesSize;
        var layout = _session is { } session && pages.Width > 0 && pages.Height > 0
            ? Viewport.Create(session.PageSizes, pages, PageSpacing, ScrollMode, FitMode)
            : null;

        if (previous is not null && layout is not null && layout.SameAs(previous))
        {
            return;
        }

        _pinching = false;
        PageLayout = layout;
        _drawable.Layout = layout;
        _drawable.PageSizes = _session?.PageSizes ?? [];

        var extentChanges = SetExtent(layout?.ContentSizeAt(Zoom) ?? Size.Zero);

        if (layout is null)
        {
            _pendingScroll = null;
            RefreshView();
            return;
        }

        var zoom = Zoom;
        double offset;
        var page = Math.Clamp(CurrentPage, 1, layout.Pages.Count);
        if (previous is not null && previous.IsHorizontal == layout.IsHorizontal)
        {
            var (anchorPage, fraction) = previous.AnchorAt(Along(previous, _scrollOffset), zoom);
            offset = layout.OffsetOfAnchor(anchorPage, fraction, zoom);
        }
        else
        {
            offset = layout.OffsetOf(page - 1, zoom);
        }

        // The current page stays the same: a different size is not a different place in the document.
        _scrollTarget = (page - 1, offset);
        var point = layout.ClampOffset(ToPoint(layout, offset, Cross(layout, _scrollOffset)), zoom);
        SetScrollOffset(point);
        QueueNativeScroll(point, extentChanges);
    }

    /// <summary>Sizes the scroll content; true when the size changes.</summary>
    private bool SetExtent(Size extent)
    {
        var changes = _extent.WidthRequest != extent.Width || _extent.HeightRequest != extent.Height;
        _extent.WidthRequest = extent.Width;
        _extent.HeightRequest = extent.Height;
        return changes;
    }

    /// <summary>Moves the native scroll view to an offset the viewer already draws at.</summary>
    private void QueueNativeScroll(Point point, bool extentChanges)
    {
        if (_scroll.Handler is null)
        {
            return;
        }

        // The native scroll view clamps to the old extent until its next layout pass.
        _pendingScroll = point;
        if (!extentChanges)
        {
            ApplyPendingScroll();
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

        if (PageLayout is not { } layout || PageCount == 0 || _pinching)
        {
            return;
        }

        UpdateCurrentPage(layout);
        RevealPageIndicator();

        // The native scroll view has no paging: once it rests, the viewer settles on the page that shows most.
        if (layout.IsPaged && !_scrollingToTarget && _scroll.Handler is not null)
        {
            var version = ++_snapVersion;
            _ = SnapLaterAsync(version);
        }
    }

    private async Task SnapLaterAsync(int version)
    {
        await Task.Delay(SnapDelay).ConfigureAwait(false);
        PostToUi(() =>
        {
            if (version == _snapVersion)
            {
                SnapToPage();
            }
        });
    }

    /// <summary>
    /// In <see cref="PdfScrollMode.SinglePage"/>, scrolls to the start of the current page, unless the page is
    /// zoomed in, where panning is free. Called once the scroll rests, and by the tests in its place.
    /// </summary>
    internal void SnapToPage()
    {
        if (PageLayout is not { IsPaged: true } layout || PageCount == 0 || _pinching || Zoom > MinZoom + 0.01)
        {
            return;
        }

        var target = layout.OffsetOf(CurrentPage - 1, Zoom);
        if (Math.Abs(Along(layout, _scrollOffset) - target) > 0.5)
        {
            _ = ScrollToPageAsync(CurrentPage, animate: true);
        }
    }

    private void UpdateCurrentPage(Viewport layout)
    {
        var along = Along(layout, _scrollOffset);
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

        var index = layout.CurrentPageAt(along, Zoom);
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

        var offset = layout.OffsetOf(page - 1, Zoom);
        _scrollTarget = (page - 1, offset);
        var point = layout.ClampOffset(ToPoint(layout, offset, Cross(layout, _scrollOffset)), Zoom);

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
        RefreshView();
    }

    /// <summary>
    /// Points the canvas at the current offset and zoom, or, during a pinch, at the zoom of the fingers, then asks
    /// for the pages it shows and draws again.
    /// </summary>
    private void RefreshView()
    {
        var zoom = Zoom;
        var offset = _scrollOffset;
        if (_pinching && PageLayout is { } layout)
        {
            zoom = Zoom * _pinchScale;
            offset = layout.Rezoom(_scrollOffset, _pinchAnchor, Zoom, zoom, clamp: false);
        }

        _drawable.Zoom = zoom;
        _drawable.ScrollOffset = offset;
        RequestPages(offset, zoom);
        _canvas.Invalidate();
    }

    /// <summary>
    /// Asks for the visible pages at the resolution of the screen, and for one page on each side. During a pinch the
    /// pages shown follow the fingers, but their width stays that of the current zoom: they are rendered again once.
    /// </summary>
    private void RequestPages(Point offset, double shownZoom)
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

        var (window, _) = PageDrawable.WindowAt(layout, offset, layout.WindowSize, shownZoom);
        var (first, last) = layout.VisiblePages(window, nearby: 0);
        if (last < first)
        {
            images.Update([]);
            return;
        }

        var scale = Density * Zoom;
        var from = Math.Max(0, first - 1);
        var to = Math.Min(layout.Pages.Count - 1, last + 1);
        var wanted = new List<PageRequest>(to - from + 1);
        for (var index = from; index <= to; index++)
        {
            // Layout arithmetic leaves 400.00000000000006 where 400 was meant: that is not one more pixel.
            var width = Math.Max(1, (int)Math.Ceiling((layout.Pages[index].Width * scale) - 0.01));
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

    /// <summary>
    /// Places the thumbnails panel and its button for the position, the size and whether the panel is open, then
    /// lays the pages out in the room left to them.
    /// </summary>
    private void ApplyPanelLayout()
    {
        if (_panel is null)
        {
            // Called by a property set before the constructor ended.
            return;
        }

        var position = ThumbnailsPosition;
        var horizontal = position is PdfThumbnailsPosition.Top or PdfThumbnailsPosition.Bottom;
        var thickness = PdfThumbnails.Thickness(ResolvedThumbnailSize, horizontal);
        var hasDocument = _session is not null;
        var open = IsThumbnailsOpen && hasDocument;
        var docked = open && IsPanelDocked;

        Thickness Side(double value) => position switch
        {
            PdfThumbnailsPosition.Top => new Thickness(0, value, 0, 0),
            PdfThumbnailsPosition.Left => new Thickness(value, 0, 0, 0),
            PdfThumbnailsPosition.Right => new Thickness(0, 0, value, 0),
            _ => new Thickness(0, 0, 0, value),
        };

        _panel.Orientation = horizontal ? ScrollOrientation.Horizontal : ScrollOrientation.Vertical;
        _panel.HorizontalOptions = position switch
        {
            PdfThumbnailsPosition.Left => LayoutOptions.Start,
            PdfThumbnailsPosition.Right => LayoutOptions.End,
            _ => LayoutOptions.Fill,
        };
        _panel.VerticalOptions = position switch
        {
            PdfThumbnailsPosition.Top => LayoutOptions.Start,
            PdfThumbnailsPosition.Bottom => LayoutOptions.End,
            _ => LayoutOptions.Fill,
        };
        _panel.WidthRequest = horizontal ? -1 : thickness;
        _panel.HeightRequest = horizontal ? thickness : -1;
        _panel.IsVisible = open;

        // Raised above the pages: the shadow falls on them, on the side away from the edge the panel sits on.
        const double lift = 4;
        _panel.Shadow = new Shadow
        {
            Brush = Colors.Black,
            Opacity = 0.45f,
            Radius = 12,
            Offset = position switch
            {
                PdfThumbnailsPosition.Top => new Point(0, lift),
                PdfThumbnailsPosition.Left => new Point(lift, 0),
                PdfThumbnailsPosition.Right => new Point(-lift, 0),
                _ => new Point(0, -lift),
            },
        };
        _pagesArea.Margin = docked ? Side(thickness) : new Thickness(0);

        // The button sits in a corner on the side of the panel, and moves out of its way when it is open.
        const double margin = 12;
        _button.IsVisible = ShowThumbnailsButton && hasDocument;
        _button.HorizontalOptions = position == PdfThumbnailsPosition.Left ? LayoutOptions.Start : LayoutOptions.End;
        _button.VerticalOptions = position == PdfThumbnailsPosition.Top ? LayoutOptions.Start : LayoutOptions.End;
        var shift = Side(open ? thickness : 0);
        _button.Margin = new Thickness(margin + shift.Left, margin + shift.Top, margin + shift.Right, margin + shift.Bottom);

        UpdateLayout();
    }

    /// <summary>A thumbnail was chosen: a panel over the pages makes way for them, as long as the button can bring it back.</summary>
    private void OnThumbnailTapped()
    {
        if (!IsPanelDocked)
        {
            IsThumbnailsOpen = false;
        }
    }

    private static bool ReadIsPhone()
    {
        try
        {
            return DeviceInfo.Current.Idiom == DeviceIdiom.Phone;
        }
        catch (Exception exception) when (exception is NotImplementedException or InvalidOperationException)
        {
            return false;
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

    private static double Cross(Viewport layout, Point offset) => layout.IsHorizontal ? offset.Y : offset.X;

    private static Point ToPoint(Viewport layout, double along, double cross)
        => layout.IsHorizontal ? new Point(along, cross) : new Point(cross, along);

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
        LoadingProgress = 1;
        PageCount = document.PageCount;
        IsLoading = false;
        DocumentLoaded?.Invoke(this, new PdfDocumentLoadedEventArgs(document));
    }

    internal void RaisePasswordRequested(PdfPasswordRequestedEventArgs args) => PasswordRequested?.Invoke(this, args);

    internal void RaiseLoadFailed(PdfLoadFailedReason reason, Exception? exception)
    {
        IsLoading = false;
        LoadingProgress = 0;
        LoadFailed?.Invoke(this, new PdfLoadFailedEventArgs(reason, exception));
    }
}

/// <summary>An <see cref="IProgress{T}"/> that calls an action on the thread that reports, without capturing a context.</summary>
internal sealed class ReportProgress(Action<double> report) : IProgress<double>
{
    public void Report(double value) => report(value);
}
