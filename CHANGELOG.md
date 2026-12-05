# Changelog

All notable changes to the `Mafesoft.Maui.PdfViewer` package are documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/),
and this project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [1.0.0] - Unreleased

### Added

- `PdfViewer`, a cross-platform PDF viewer control for .NET MAUI, registered with `UsePdfViewer()`.
- Renderers built on the PDF engines of the operating system: `PdfRenderer` on Android, PDFKit on iOS and
  Mac Catalyst, `Windows.Data.Pdf` on Windows.
- Documents from a file on the device or an app asset in `Resources/Raw`.
- Virtualized vertical scrolling, pinch zoom and double tap.
