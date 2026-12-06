namespace Mafesoft.Maui.PdfViewer;

/// <summary>The round button that opens the thumbnails: four small pages on a dark, translucent disc.</summary>
internal sealed class ThumbnailsButtonDrawable : IDrawable
{
    /// <summary>The side of the button, large enough for a finger.</summary>
    public const double Size = 44;

    /// <inheritdoc />
    public void Draw(ICanvas canvas, RectF dirtyRect)
    {
        var side = Math.Min(dirtyRect.Width, dirtyRect.Height);
        var center = new PointF(dirtyRect.Center.X, dirtyRect.Center.Y);

        canvas.FillColor = Color.FromArgb("#99000000");
        canvas.FillCircle(center, side / 2);

        // Four page icons in a 2 × 2 grid.
        var page = side * 0.17f;
        var height = page * 1.3f;
        var gap = side * 0.07f;
        canvas.FillColor = Colors.White;
        for (var row = 0; row < 2; row++)
        {
            for (var column = 0; column < 2; column++)
            {
                var x = center.X - page - (gap / 2) + (column * (page + gap));
                var y = center.Y - height - (gap / 2) + (row * (height + gap));
                canvas.FillRoundedRectangle(x, y, page, height, 1.5f);
            }
        }
    }
}
