# Platforms

Every renderer is part of the operating system: none adds a native library to the app. Every platform is supported from 1.0.0; Android and iOS are the reference platforms for quality and testing.

| Feature | Android | iOS | macOS | Windows |
|---|---|---|---|---|
| Minimum version | Android 5.0 (API 21) | iOS 15 | Mac Catalyst 15 | Windows 10 1809 |
| Page rendering | yes | yes | yes | yes |
| Password | Android 15+ | yes | yes | yes |
| Night mode | Android 10+ | yes | yes | yes |
| Text, for search (1.3.0) | Android 15+ | yes | yes | alternative renderer |
| Test priority | high | high | medium | medium |
| Available from | 1.0.0 | 1.0.0 | 1.0.0 | 1.0.0 |

## Android (reference)

- `android.graphics.pdf.PdfRenderer` needs a seekable file: this is why `DocumentLoader` copies streams and downloads to the cache.
- The renderer keeps **one page open at a time** and is not thread-safe: the scheduler serializes the requests on a single worker per document.
- Before Android 15 the system renderer does not support password-protected PDFs: the viewer reports it with `LoadFailed`, reason `NotSupported`, instead of hanging.
- Bitmaps take a lot of memory (4 bytes per pixel): the cache ceiling is computed from the memory available to the app, and images that leave the cache are released at once.
- When the system asks the app to trim its memory (`OnTrimMemory` from `RunningLow`, `OnLowMemory`), the cache of the pages off screen is emptied: `UsePdfViewer()` listens to it.
- Night mode needs Android 10 (API 29), where `Paint` gains blend modes; on older versions the background darkens but the pages keep their colors.

## iOS (reference)

- PDFKit (`PDFDocument`, `PDFPage`) draws the page into a graphics context. Only the drawing is used, not `PDFView`, so the experience stays the one of the shared engine.
- Page sizes come from the crop box, with the page's rotation applied. `DocumentLoaded` carries the title and the author from the document's attributes.
- Access to the document is serialized as on Android, for predictability.
- When the system reports low memory (`UIApplicationDidReceiveMemoryWarning`), the cache is emptied except for the visible pages.
- PDFKit handles passwords and text natively: it is the platform where search arrives first.

## macOS (Mac Catalyst)

Same PDFKit renderer as iOS: the code is shared (`Rendering/Apple`). Scrolling works with the trackpad and the scroll bars; zoom gestures on the trackpad, the mouse wheel and keyboard shortcuts arrive in 1.2.0.

## Windows

`Windows.Data.Pdf` reads the document from a stream on the local file, so it works in packaged and unpackaged apps alike, with passwords. A page is rendered to a PNG at the requested width and decoded by Win2D, as Microsoft.Maui.Graphics draws on Windows. It does not expose the text, so search on Windows needs an [alternative renderer](extending.md#custom-renderer). The mouse wheel scrolls; Ctrl+wheel to zoom and keyboard shortcuts arrive in 1.2.0. Windows has no low-memory warning for desktop apps: the cache ceiling is the only bound.
