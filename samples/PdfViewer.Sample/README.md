# PdfViewer.Sample

A .NET MAUI app for Android, iOS, macOS and Windows that shows `Resources/Raw/sample.pdf` with `<pdf:PdfViewer Source="sample.pdf" />`.

It grows with the library into a gallery of use cases: every source type, binding, thumbnails on each side, night mode, password-protected documents and overlays.

> [!NOTE]
> The rendering engine arrives in 1.0.0. Until then the app builds and starts, but the viewer is empty.

## Run it

```bash
dotnet build samples/PdfViewer.Sample -t:Run -f net10.0-android                  # on a running emulator or device
dotnet build samples/PdfViewer.Sample -t:Run -f net10.0-windows10.0.19041.0      # on Windows
dotnet build samples/PdfViewer.Sample -t:Run -f net10.0-ios                      # on a Mac, or from Windows with a paired Mac
dotnet build samples/PdfViewer.Sample -t:Run -f net10.0-maccatalyst              # on a Mac
```

The viewer's options and events are described in [Getting started](../../docs/getting-started.md) and in the [API reference](../../docs/api.md).
