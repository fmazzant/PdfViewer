namespace Mafesoft.Maui.PdfViewer;

/// <summary>Data of <see cref="PdfViewer.DocumentLoaded"/>.</summary>
public sealed class PdfDocumentLoadedEventArgs(PdfDocumentInfo document) : EventArgs
{
    /// <summary>The document that was opened: page count and metadata.</summary>
    public PdfDocumentInfo Document { get; } = document;
}

/// <summary>Data of <see cref="PdfViewer.PageChanged"/>.</summary>
public sealed class PdfPageChangedEventArgs(int oldPage, int newPage) : EventArgs
{
    /// <summary>The previous current page, starting from 1.</summary>
    public int OldPage { get; } = oldPage;

    /// <summary>The new current page, starting from 1.</summary>
    public int NewPage { get; } = newPage;
}

/// <summary>
/// Data of <see cref="PdfViewer.PasswordRequested"/>. Set <see cref="Password"/> to open the document;
/// leave it <see langword="null"/> to give up.
/// </summary>
public sealed class PdfPasswordRequestedEventArgs(bool isRetry) : EventArgs
{
    /// <summary>True when a password was already given and it was wrong.</summary>
    public bool IsRetry { get; } = isRetry;

    /// <summary>The password to try.</summary>
    public string? Password { get; set; }

    /// <summary>
    /// Lets the handler ask the user asynchronously: the viewer waits for this task before reading <see cref="Password"/>.
    /// </summary>
    public Task? Deferral { get; set; }
}

/// <summary>Why a document could not be opened.</summary>
public enum PdfLoadFailedReason
{
    /// <summary>The file is not a valid PDF, or it is damaged.</summary>
    Corrupted,

    /// <summary>The download failed.</summary>
    Network,

    /// <summary>The password is wrong, or none was given.</summary>
    WrongPassword,

    /// <summary>The platform renderer cannot open this document, e.g. password-protected PDFs before Android 15.</summary>
    NotSupported,

    /// <summary>The source could not be found.</summary>
    NotFound,
}

/// <summary>Data of <see cref="PdfViewer.LoadFailed"/>.</summary>
public sealed class PdfLoadFailedEventArgs(PdfLoadFailedReason reason, Exception? exception) : EventArgs
{
    /// <summary>Why the document could not be opened.</summary>
    public PdfLoadFailedReason Reason { get; } = reason;

    /// <summary>The underlying error, if any.</summary>
    public Exception? Exception { get; } = exception;
}
