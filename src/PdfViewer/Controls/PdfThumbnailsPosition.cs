namespace Mafesoft.Maui.PdfViewer;

/// <summary>The side of the viewer where the thumbnails panel opens.</summary>
public enum PdfThumbnailsPosition
{
    /// <summary>A horizontal strip at the top.</summary>
    Top,

    /// <summary>A vertical column on the left; suits tablets and desktops.</summary>
    Left,

    /// <summary>A vertical column on the right; suits tablets and desktops.</summary>
    Right,

    /// <summary>A horizontal strip at the bottom; suits phones held upright. The default.</summary>
    Bottom,
}
