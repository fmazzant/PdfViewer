#if IOS || MACCATALYST
using CoreGraphics;
using Foundation;
using Microsoft.Maui.Graphics.Platform;
using PdfKit;
using UIKit;
using Size = Microsoft.Maui.Graphics.Size;

namespace Mafesoft.Maui.PdfViewer.Platforms;

/// <summary>
/// Renderer built on PDFKit (<c>PDFDocument</c>, <c>PDFPage</c>), shared by iOS and Mac Catalyst
/// (it lives outside <c>Platforms/</c> so both targets compile it):
/// native, no extra dependency. Only the drawing is used, not <c>PDFView</c>, so the experience
/// stays the one of the shared engine.
/// </summary>
/// <remarks>
/// Sizes come from the crop box with the page's rotation applied, as a reader sees the page; a page is drawn by
/// PDFKit into an image of the requested width, on a white background. The title and the author come from the
/// document's attributes.
/// </remarks>
internal sealed class PdfKitRenderer : IPdfPageRenderer
{
    private PdfDocument? _document;
    private Size[] _pageSizes = [];

    public ValueTask<PdfDocumentInfo> OpenAsync(string localPath, string? password, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrEmpty(localPath);
        cancellationToken.ThrowIfCancellationRequested();
        Close();

        if (!File.Exists(localPath))
        {
            throw new PdfLoadException(PdfLoadFailedReason.NotFound, $"The file '{localPath}' does not exist.");
        }

        PdfDocument? document;
        try
        {
            document = new PdfDocument(NSUrl.FromFilename(localPath));
        }
        catch (Exception exception) when (exception is ArgumentException or ObjCRuntime.ObjCException)
        {
            throw new PdfLoadException(PdfLoadFailedReason.Corrupted, "The file is not a valid PDF, or it is damaged.", exception);
        }

        if (document.Handle == IntPtr.Zero)
        {
            throw new PdfLoadException(PdfLoadFailedReason.Corrupted, "The file is not a valid PDF, or it is damaged.");
        }

        if (document.IsLocked && (password is null || !document.Unlock(password)))
        {
            document.Dispose();
            throw new PdfLoadException(
                PdfLoadFailedReason.WrongPassword,
                password is null ? "The document is protected by a password." : "The password is wrong.");
        }

        try
        {
            var sizes = new Size[(int)document.PageCount];
            for (var index = 0; index < sizes.Length; index++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                using var page = document.GetPage(index)
                    ?? throw new PdfLoadException(PdfLoadFailedReason.Corrupted, $"Page {index + 1} cannot be read.");
                var box = page.GetBoundsForBox(PdfDisplayBox.Crop);
                var turned = Math.Abs(page.Rotation % 180) == 90;
                sizes[index] = turned ? new Size(box.Height, box.Width) : new Size(box.Width, box.Height);
            }

            _document = document;
            _pageSizes = sizes;

            var attributes = document.DocumentAttributes;
            return ValueTask.FromResult(new PdfDocumentInfo(
                sizes.Length,
                Title: Attribute(attributes, "Title"),
                Author: Attribute(attributes, "Author")));
        }
        catch
        {
            document.Dispose();
            throw;
        }
    }

    public Size GetPageSize(int pageIndex)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(pageIndex);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(pageIndex, _pageSizes.Length);
        return _pageSizes[pageIndex];
    }

    public ValueTask<PdfPageImage> RenderPageAsync(int pageIndex, int widthPx, CancellationToken cancellationToken)
    {
        var document = _document ?? throw new InvalidOperationException("No document is open: call OpenAsync first.");
        var size = GetPageSize(pageIndex);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(widthPx);
        cancellationToken.ThrowIfCancellationRequested();

        var heightPx = Math.Max(1, (int)Math.Round(widthPx * size.Height / size.Width));
        using var page = document.GetPage(pageIndex)
            ?? throw new PdfLoadException(PdfLoadFailedReason.Corrupted, $"Page {pageIndex + 1} cannot be read.");

        // One point per pixel: the width asked for is already in pixels.
        var format = new UIGraphicsImageRendererFormat { Scale = 1, Opaque = true };
        using var renderer = new UIGraphicsImageRenderer(new CGSize(widthPx, heightPx), format);
        var image = renderer.CreateImage(context =>
        {
            var cg = context.CGContext;
            cg.SetFillColor(UIColor.White.CGColor);
            cg.FillRect(new CGRect(0, 0, widthPx, heightPx));

            // PDF space grows upwards; the page's own transform applies the crop box and the rotation.
            cg.SaveState();
            cg.TranslateCTM(0, heightPx);
            cg.ScaleCTM((nfloat)(widthPx / size.Width), (nfloat)(-heightPx / size.Height));
            page.TransformContext(cg, PdfDisplayBox.Crop);
            page.Draw(PdfDisplayBox.Crop, cg);
            cg.RestoreState();
        });

        cancellationToken.ThrowIfCancellationRequested();
        return ValueTask.FromResult(new PdfPageImage(pageIndex, new PlatformImage(image)));
    }

    public ValueTask DisposeAsync()
    {
        Close();
        return default;
    }

    // The raw values of PDFDocumentAttribute: PDFDocumentTitleAttribute is "Title", and so on.
    private static string? Attribute(NSDictionary? attributes, string key)
        => attributes?[new NSString(key)] is NSString value && value.Length > 0 ? value.ToString() : null;

    private void Close()
    {
        _document?.Dispose();
        _document = null;
        _pageSizes = [];
    }
}
#endif
