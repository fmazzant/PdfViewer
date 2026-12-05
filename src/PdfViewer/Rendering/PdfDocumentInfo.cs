namespace Mafesoft.Maui.PdfViewer;

/// <summary>An open document: page count and metadata.</summary>
/// <param name="PageCount">The number of pages.</param>
/// <param name="Title">The title in the document's metadata, if any.</param>
/// <param name="Author">The author in the document's metadata, if any.</param>
public sealed record PdfDocumentInfo(int PageCount, string? Title = null, string? Author = null);
