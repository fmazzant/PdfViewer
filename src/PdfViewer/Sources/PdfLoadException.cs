namespace Mafesoft.Maui.PdfViewer;

/// <summary>
/// A document could not be opened, for the given <see cref="Reason"/>. Thrown by the source resolvers and the
/// renderers; the viewer turns it into <see cref="PdfViewer.LoadFailed"/>, or into
/// <see cref="PdfViewer.PasswordRequested"/> when the reason is <see cref="PdfLoadFailedReason.WrongPassword"/>.
/// </summary>
/// <remarks>
/// A custom renderer or resolver throws it to report a precise reason; any other exception is reported as
/// <see cref="PdfLoadFailedReason.Corrupted"/> when opening, and as <see cref="PdfLoadFailedReason.NotFound"/> or
/// <see cref="PdfLoadFailedReason.Network"/> when resolving.
/// </remarks>
public sealed class PdfLoadException : Exception
{
    /// <summary>Creates the exception.</summary>
    /// <param name="reason">Why the document could not be opened.</param>
    /// <param name="message">A description for the developer.</param>
    /// <param name="innerException">The underlying error, if any.</param>
    public PdfLoadException(PdfLoadFailedReason reason, string message, Exception? innerException = null)
        : base(message, innerException)
        => Reason = reason;

    /// <summary>Why the document could not be opened.</summary>
    public PdfLoadFailedReason Reason { get; }
}
