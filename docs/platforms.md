# Platforms

Every renderer is part of the operating system: none adds a native library to the app. Every platform is supported from 1.0.0; Android and iOS are the reference platforms for quality and testing.

| Feature | Android | iOS | macOS | Windows |
|---|---|---|---|---|
| Minimum version | Android 5.0 (API 21) | iOS 15 | Mac Catalyst 15 | Windows 10 1809 |
| Page rendering | yes | yes | yes | yes |
| Password | Android 15+ | yes | yes | yes |
| Text and search | Android 15+ | yes | yes | alternative renderer |
| Test priority | high | high | medium | medium |
| Available from | 1.0.0 | 1.0.0 | 1.0.0 | 1.0.0 |

## Android (reference)

- `android.graphics.pdf.PdfRenderer` needs a seekable file: this is why `DocumentLoader` copies streams and downloads to the cache.
- The renderer keeps **one page open at a time** and is not thread-safe: the scheduler serializes the requests on a single worker per document.
- Before Android 15 the system renderer does not support password-protected PDFs: the viewer reports it with `LoadFailed`, reason `NotSupported`, instead of hanging.
- Bitmaps take a lot of memory (4 bytes per pixel): the cache ceiling is computed from the memory available to the app, and discarded bitmaps are recycled.

## iOS (reference)

- PDFKit (`PDFDocument`, `PDFPage`) draws the page into a graphics context. Only the drawing is used, not `PDFView`, so the experience stays the one of the shared engine.
- Access to the document is serialized as on Android, for predictability.
- When the system reports low memory, the cache is emptied except for the visible pages.
- PDFKit handles passwords and text natively: it is the platform where search arrives first.

## macOS (Mac Catalyst)

Same PDFKit renderer as iOS: the code is shared (`Rendering/Apple`). Desktop input arrives in 1.2.0: mouse wheel, trackpad zoom, keyboard shortcuts.

## Windows

`Windows.Data.Pdf` loads the document from a file or a stream (passwords supported) and renders a page into a stream at a given width. It does not expose the text, so search on Windows needs an [alternative renderer](extending.md#custom-renderer). Desktop input arrives in 1.2.0: mouse wheel, Ctrl+wheel to zoom, keyboard.
