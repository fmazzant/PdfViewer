# PdfViewer design document

[README](../README.md) · [Getting started](getting-started.md) · [API reference](api.md) · [Platforms](platforms.md) · [Extending](extending.md)

## Architecture

The only platform-specific code is the **renderer**: it receives a page number and a width and returns an image. Everything else is shared MAUI code, which is why the viewer behaves the same everywhere.

```
                         shared MAUI code
┌──────────────────────────────────────────────────────────────────────┐
│  PdfViewer  ──►  Viewport  ──►  RenderScheduler  ──►  PageCache      │
│  gestures,       visible        priority queue,       LRU with a     │
│  zoom, scroll    pages          cancellation          memory cap     │
│                                       │                              │
│  PdfSource  ──►  DocumentLoader  ──►  IPdfPageRenderer               │
│  file, stream,   local copy,          OpenAsync · GetPageSize ·      │
│  URL, bytes      password             RenderPageAsync                │
└───────────────────────────────────────┬──────────────────────────────┘
              ┌──────────────┬──────────┴───┬──────────────────┐
           Android          iOS          macOS             Windows
         PdfRenderer       PDFKit    PDFKit (Catalyst)  Windows.Data.Pdf
```

| Component | Responsibility |
|---|---|
| `PdfViewer` | The public control. Handles the bindable properties and the gestures: a pinch zooms around its center, a double tap zooms in around the point or back out to `MinZoom`; panning and inertia are the native scroll view's. |
| `Viewport` | Computes the position of every page from the page sizes alone, without rendering, and knows which pages are visible, which one is current and where a page starts at any zoom. In single-page mode each page sits, whole and centered, in a slot as wide as the viewer. |
| `RenderScheduler` | Priority queue: visible pages first, then their neighbors, then thumbnails, each in arrival order. One worker per document runs every call to the renderer, opening included, one at a time. A request cancelled while it waits never reaches the renderer; an image that arrives after its request was cancelled is disposed. Caps the width of an image so its longest side stays within `MaxRenderSize`. |
| `PageImageSet` | The images of the visible pages and of one page on each side, at the screen's resolution. Pages that leave the window are cancelled and their images go to the `PageCache`; a page whose width changes keeps its old image, scaled, until the sharper one arrives. A page that fails to render stays a placeholder. Images are handed over on the UI thread, so none is disposed while a frame is drawn. |
| `PageDrawable` | Draws the pages inside the window on one canvas the size of the viewer: a white page with a thin border, its image, then the overlays in PDF points. A native scroll view in front of it, whose content is an empty box as large as the document, gives the scroll extent, the scroll bars and the platform's own scrolling; the canvas follows its offset. |
| `PdfThumbnails` | The same structure as the viewer, in a strip: one canvas behind a native scroll view, one cell per page as tall as an A4 page of the thumbnail width, the page fitted in it. It renders the thumbnails on screen and three on each side at the lowest priority of the viewer's queue, and none while hidden. The viewer's built-in panel is this control, placed on the chosen side: beside the pages, which get the room left, or over them on phones. |
| `PageCache` | One per document. The images of the pages and thumbnails that left the window, least recently used first out, under `CacheMemoryLimit`; a page that comes back takes its image from it without rendering. The images on screen are not in it, so emptying it when the system reports low memory (`MemoryPressure`) keeps the visible pages. |
| `DocumentSession` | One open document: its scheduler and renderer, its metadata, the size of its pages. Opening asks for the password through `PasswordRequested` until it is right or the app gives up. The viewer keeps one session at a time: a new `Source` cancels the load in progress and closes the open document, and the renderer is released when the viewer leaves the screen. |
| `DocumentLoader` | Turns any source into a local seekable file: files as they are, a stream on a file in place, everything else (assets, streams, downloads, bytes) copied once to the cache by the hash of its content, with progress and cancellation. |
| `IPdfPageRenderer` | The only contract implemented per platform: open the document, read the page sizes, produce the image of a page. |

## Rendering strategy

- **Immediate layout.** Opening a document reads only the size of every page. The scroll extent is right from the first frame even for documents with thousands of pages, and pages of different formats (A4, A3, landscape) are laid out naturally.
- **Progressive rendering.** Each page appears first as a placeholder, then at full resolution for the screen density.
- **Current page.** The page that takes most of the window, the first one at the start of the document and the last one at its end. A page reached with `GoToPageAsync` or `CurrentPage` stays current even when the end of the document keeps it from reaching the top; a new size keeps the same place on the same page.
- **Two-step zoom.** During the gesture the existing image is scaled (smooth, 60 fps) and nothing is rendered; on release the zoom is set, the scroll extent grows or shrinks, and the page is rendered again at the resolution of the new zoom while the scaled image stays on screen. The point under the fingers stays under them. Content smaller than the viewer, zoomed out below the fit, is centered.
- **Image size cap.** Beyond a resolution (4096 px on the longest side by default, `PdfViewerOptions.MaxRenderSize`) the whole page is no longer rendered again.
- **Night mode.** Applied while drawing, without rendering again: a white fill in `Difference` blend mode over each page turns black on white into light on black. On Android it needs Android 10 (API 29), where `Paint` gains blend modes.

## Tests

The unit tests run on `net10.0`, without a device: the layout, the sources, the scheduler, the cache and the controls, with fake renderers. The native renderers have no automated tests and have not been verified on devices yet ([#1](https://github.com/fmazzant/PdfViewer/issues/1), [#2](https://github.com/fmazzant/PdfViewer/issues/2), [#3](https://github.com/fmazzant/PdfViewer/issues/3)); they are to be checked on the fixed set of PDFs in `assets/test-pdfs`, generated by its script `generate.cs`: a 1,000-page document, mixed page formats, landscape pages, a high-resolution scan, a password-protected PDF, a corrupted file and a very large PDF (over 100 MB, generated on demand and not committed).
