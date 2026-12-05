# PdfViewer.Sample

A .NET MAUI app for Android and iOS that shows `Resources/Raw/sample.pdf` with `<pdf:PdfViewer Source="sample.pdf" />`.

It grows with the roadmap into a gallery of use cases: every source type, binding, thumbnails on each side, night mode, password-protected documents and overlays.

> [!NOTE]
> The rendering engine arrives in 1.0.0. Until then the app builds and starts, but the viewer is empty.

## Run it

```bash
dotnet build samples/PdfViewer.Sample -t:Run -f net10.0-android
```

iOS needs a Mac, or Visual Studio paired with one.
