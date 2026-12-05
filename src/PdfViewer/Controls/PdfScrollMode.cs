namespace Mafesoft.Maui.PdfViewer;

/// <summary>How the pages are laid out and scrolled.</summary>
public enum PdfScrollMode
{
    /// <summary>Pages one below the other, scrolled up and down. The default.</summary>
    Vertical,

    /// <summary>Pages side by side, scrolled left and right.</summary>
    Horizontal,

    /// <summary>One page at a time, turned with a swipe.</summary>
    SinglePage,
}
