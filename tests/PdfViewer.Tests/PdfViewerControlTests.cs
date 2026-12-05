namespace PdfViewer.Tests;

public class PdfViewerControlTests
{
    [Fact]
    public void Defaults_match_the_documentation()
    {
        var viewer = new Mafesoft.Maui.PdfViewer.PdfViewer();

        Assert.Equal(1, viewer.CurrentPage);
        Assert.Equal(1, viewer.Zoom);
        Assert.Equal(1, viewer.MinZoom);
        Assert.Equal(5, viewer.MaxZoom);
        Assert.Equal(PdfScrollMode.Vertical, viewer.ScrollMode);
        Assert.Equal(PdfFitMode.Width, viewer.FitMode);
        Assert.Equal(8, viewer.PageSpacing);
        Assert.True(viewer.ShowThumbnailsButton);
        Assert.Equal(PdfThumbnailsPosition.Bottom, viewer.ThumbnailsPosition);
        Assert.False(viewer.IsThumbnailsOpen);
        Assert.Equal(0, viewer.PageCount);
    }

    [Theory]
    [InlineData(0.2, 1)]
    [InlineData(2.5, 2.5)]
    [InlineData(9, 5)]
    public void ZoomTo_clamps_to_the_limits(double requested, double expected)
    {
        var viewer = new Mafesoft.Maui.PdfViewer.PdfViewer();

        viewer.ZoomTo(requested);

        Assert.Equal(expected, viewer.Zoom);
    }

    [Fact]
    public void Changing_the_current_page_raises_PageChanged()
    {
        var viewer = new Mafesoft.Maui.PdfViewer.PdfViewer();
        PdfPageChangedEventArgs? args = null;
        viewer.PageChanged += (_, e) => args = e;

        viewer.CurrentPage = 3;

        Assert.NotNull(args);
        Assert.Equal(1, args.OldPage);
        Assert.Equal(3, args.NewPage);
    }
}
