namespace Mafesoft.Maui.PdfViewer;

/// <summary>
/// The thumbnails of a <see cref="PdfViewer"/>, as a separate control for fully custom layouts:
/// <c>&lt;pdf:PdfThumbnails Viewer="{x:Reference Viewer}" /&gt;</c>.
/// </summary>
/// <remarks>
/// It scrolls through the whole document, highlights the current page and goes to the tapped page.
/// Thumbnails share the viewer's render queue, at a lower priority than the visible pages.
/// </remarks>
public class PdfThumbnails : ContentView
{
    /// <summary>Bindable property for <see cref="Viewer"/>.</summary>
    public static readonly BindableProperty ViewerProperty = BindableProperty.Create(
        nameof(Viewer), typeof(PdfViewer), typeof(PdfThumbnails));

    /// <summary>Bindable property for <see cref="Orientation"/>.</summary>
    public static readonly BindableProperty OrientationProperty = BindableProperty.Create(
        nameof(Orientation), typeof(ScrollOrientation), typeof(PdfThumbnails), ScrollOrientation.Horizontal);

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
}
