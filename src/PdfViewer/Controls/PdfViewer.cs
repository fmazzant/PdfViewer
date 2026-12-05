using System.Collections.ObjectModel;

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
        nameof(Source), typeof(PdfSource), typeof(PdfViewer));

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
        nameof(ScrollMode), typeof(PdfScrollMode), typeof(PdfViewer), PdfScrollMode.Vertical);

    /// <summary>Bindable property for <see cref="FitMode"/>.</summary>
    public static readonly BindableProperty FitModeProperty = BindableProperty.Create(
        nameof(FitMode), typeof(PdfFitMode), typeof(PdfViewer), PdfFitMode.Width);

    /// <summary>Bindable property for <see cref="PageSpacing"/>.</summary>
    public static readonly BindableProperty PageSpacingProperty = BindableProperty.Create(
        nameof(PageSpacing), typeof(double), typeof(PdfViewer), 8d);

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

    /// <summary>Opens a document from code. Same as setting <see cref="Source"/>, but awaitable.</summary>
    public Task LoadAsync(PdfSource source, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(source);
        // The loading pipeline (DocumentLoader, renderer, Viewport) arrives in 1.0.0, see the roadmap.
        throw new NotImplementedException("Loading documents arrives in 1.0.0.");
    }

    /// <summary>Scrolls to a page, starting from 1. Out-of-range values are clamped to the document.</summary>
    public Task GoToPageAsync(int page, bool animate = true)
    {
        if (PageCount > 0)
        {
            CurrentPage = Math.Clamp(page, 1, PageCount);
        }

        // Scrolling the viewport to the page arrives with the engine in 1.0.0.
        return Task.CompletedTask;
    }

    /// <summary>Sets the zoom factor, clamped between <see cref="MinZoom"/> and <see cref="MaxZoom"/>.</summary>
    public void ZoomTo(double zoom) => Zoom = Math.Clamp(zoom, MinZoom, MaxZoom);

    private void OnCurrentPageChanged(int oldPage, int newPage)
        => PageChanged?.Invoke(this, new PdfPageChangedEventArgs(oldPage, newPage));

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
