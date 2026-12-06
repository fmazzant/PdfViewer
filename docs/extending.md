# Extending PdfViewer

Three extension points, all optional.

## Custom renderer

The renderer is the only platform-specific contract. Replace it to use another engine:

```csharp
public interface IPdfPageRenderer : IAsyncDisposable
{
    ValueTask<PdfDocumentInfo> OpenAsync(string localPath, string? password, CancellationToken ct);
    Size GetPageSize(int pageIndex);                                    // in PDF points
    ValueTask<PdfPageImage> RenderPageAsync(int pageIndex, int widthPx, CancellationToken ct);
}

builder.UsePdfViewer(o => o.UseRenderer<MyRenderer>());
```

Page indexes start from 0. Calls for one document are serialized on a single worker, so implementations do not need to be thread-safe. This leaves room for an alternative package built on a cross-platform engine (for example PDFium), for apps that want identical text search everywhere and accept one more native library.

When a document cannot be opened, throw `PdfLoadException` with its reason: `WrongPassword` makes the viewer raise `PasswordRequested` and call `OpenAsync` again with the password, `NotSupported` and `Corrupted` end in `LoadFailed`. Any other exception from `OpenAsync` is reported as `Corrupted`.

## Custom sources

A resolver turns a source into a local, seekable file:

```csharp
public interface IPdfSourceResolver
{
    bool CanResolve(PdfSource source);
    ValueTask<string> ResolveToLocalFileAsync(PdfSource source, IProgress<double>? progress, CancellationToken ct);
}

builder.UsePdfViewer(o => o.AddSourceResolver<CompanyApiResolver>());
```

Resolvers are created by the dependency injection container and tried in registration order, before the built-in ones. Useful for authenticated downloads, files encrypted on the device or documents served by a company API.

The built-in sources open files, app assets, streams, URLs and bytes; a resolver takes over any of them when `CanResolve` says so, or a `PdfSource` subclass of the app's own. Report progress from 0 to 1 when the length is known: the viewer shows it in `LoadingProgress`. Throw `PdfLoadException` for a precise reason; any other exception is reported as `NotFound`, or `Network` for an `HttpRequestException`. The built-in sources store what is not already a file once in `{CacheDirectory}/PdfViewer/documents`, named by the hash of its content.

## Overlays

An overlay draws on top of a page:

```csharp
public interface IPdfPageOverlay
{
    void Draw(ICanvas canvas, PdfPageContext page);   // coordinates already in PDF points
}

Viewer.Overlays.Add(new WatermarkOverlay("DRAFT"));
```

`PdfPageContext` carries the page index, the page size in PDF points and the current zoom. Watermarks, search highlights and, later, annotations all go through overlays, without touching the rendering engine.
