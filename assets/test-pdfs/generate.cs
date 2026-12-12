// PDFsharp 6.2.4 is the last MIT version (6.5 is AGPL-3.0): keep this version.
#:package PDFsharp@6.2.4
// PDFsharp 6.2.4 references System.Security.Cryptography.Pkcs 8.0.1, which has known vulnerabilities.
#:package System.Security.Cryptography.Pkcs@10.0.16

// Generates the test documents of PdfViewer (see README.md in this folder).
//
//   dotnet run generate.cs            writes the documents in the current folder
//   dotnet run generate.cs -- --large also writes large-100mb.pdf (not committed)
//
// The pages are drawn with shapes only (no fonts), so the documents are the same on every operating system.
// The content is deterministic: the same script gives the same pages.

using System.Buffers.Binary;
using System.IO.Compression;
using PdfSharp.Drawing;
using PdfSharp.Pdf;
using PdfSharp.Pdf.Security;

var large = args.Contains("--large");
var folder = args.FirstOrDefault(a => !a.StartsWith("--")) ?? Directory.GetCurrentDirectory();
Directory.CreateDirectory(folder);
string PathOf(string name) => Path.Combine(folder, name);

// Points: 1 pt = 1/72 inch.
var a4 = new XSize(595.28, 841.89);
var a3 = new XSize(841.89, 1190.55);
var letter = new XSize(612, 792);

Save(ThousandPages(), "1000-pages.pdf");
Save(MixedFormats(), "mixed-formats.pdf");
Save(Landscape(), "landscape.pdf");
Save(ScannedHighRes(), "scanned-high-res.pdf");
Save(Password(), "password.pdf");
Corrupted("corrupted.pdf");
if (large)
{
    Large("large-100mb.pdf");
}

void Save(PdfDocument document, string name)
{
    document.Info.Title = Path.GetFileNameWithoutExtension(name);
    document.Info.Author = "PdfViewer test documents";
    document.Info.Creator = "assets/test-pdfs/generate.cs";
    var path = PathOf(name);
    var pages = document.PageCount;
    document.Save(path);
    Console.WriteLine($"{name}: {pages} pages, {new FileInfo(path).Length / 1024.0:0} KB");
}

// 1000 A4 pages, each with its number: virtualization, scroll extent, thumbnails panel speed.
PdfDocument ThousandPages()
{
    var document = new PdfDocument();
    for (var number = 1; number <= 1000; number++)
    {
        var page = AddPage(document, a4, PdfSharp.PageOrientation.Portrait);
        using var g = XGraphics.FromPdfPage(page);
        DrawFrame(g, page, Hue(number));
        DrawNumber(g, number, new XPoint(page.Width.Point / 2, page.Height.Point / 2), 120);
    }
    return document;
}

// A4, A3 and letter pages, portrait and landscape, in one document.
PdfDocument MixedFormats()
{
    var document = new PdfDocument();
    var formats = new (XSize Size, PdfSharp.PageOrientation Orientation)[]
    {
        (a4, PdfSharp.PageOrientation.Portrait),
        (a3, PdfSharp.PageOrientation.Portrait),
        (letter, PdfSharp.PageOrientation.Portrait),
        (a4, PdfSharp.PageOrientation.Landscape),
        (a3, PdfSharp.PageOrientation.Landscape),
        (letter, PdfSharp.PageOrientation.Landscape),
    };
    var number = 0;
    for (var round = 0; round < 2; round++)
    {
        foreach (var (size, orientation) in formats)
        {
            number++;
            var page = AddPage(document, size, orientation);
            using var g = XGraphics.FromPdfPage(page);
            DrawFrame(g, page, Hue(number));
            DrawNumber(g, number, new XPoint(page.Width.Point / 2, page.Height.Point / 2), 120);
        }
    }
    return document;
}

// Landscape pages, and portrait pages with the /Rotate entry (90, 180, 270): an arrow points to the top of the content.
PdfDocument Landscape()
{
    var document = new PdfDocument();
    var number = 0;
    for (var i = 0; i < 4; i++)
    {
        number++;
        var page = AddPage(document, a4, PdfSharp.PageOrientation.Landscape);
        using var g = XGraphics.FromPdfPage(page);
        DrawFrame(g, page, Hue(number));
        DrawUpArrow(g, page);
        DrawNumber(g, number, new XPoint(page.Width.Point / 2, page.Height.Point / 2 + 60), 100);
    }
    foreach (var rotate in new[] { 90, 180, 270 })
    {
        number++;
        var page = AddPage(document, a4, PdfSharp.PageOrientation.Portrait);
        using (var g = XGraphics.FromPdfPage(page))
        {
            DrawFrame(g, page, Hue(number));
            DrawUpArrow(g, page);
            DrawNumber(g, number, new XPoint(page.Width.Point / 2, page.Height.Point / 2 + 60), 100);
        }
        page.Rotate = rotate;
    }
    return document;
}

// Pages that are one large image each, as a scanner makes them: 300 dpi A4 (2480 x 3508 pixels).
PdfDocument ScannedHighRes()
{
    var document = new PdfDocument();
    for (var number = 1; number <= 4; number++)
    {
        var page = AddPage(document, a4, PdfSharp.PageOrientation.Portrait);
        using var g = XGraphics.FromPdfPage(page);
        using var stream = new MemoryStream(ScanImage(2480, 3508, number));
        using var image = XImage.FromStream(stream);
        g.DrawImage(image, 0, 0, page.Width.Point, page.Height.Point);
        // A white label, so that the number stays readable on the content of the scan.
        g.DrawRectangle(XBrushes.White, page.Width.Point / 2 - 70, page.Height.Point / 2 - 90, 140, 180);
        DrawNumber(g, number, new XPoint(page.Width.Point / 2, page.Height.Point / 2), 120);
    }
    return document;
}

// Protected by a password (AES 128, opened by every engine; AES 256 is refused by Windows.Data.Pdf): user password "pdfviewer", owner password "owner".
PdfDocument Password()
{
    var document = new PdfDocument();
    for (var number = 1; number <= 3; number++)
    {
        var page = AddPage(document, a4, PdfSharp.PageOrientation.Portrait);
        using var g = XGraphics.FromPdfPage(page);
        DrawFrame(g, page, Hue(number));
        DrawLock(g, page);
        DrawNumber(g, number, new XPoint(page.Width.Point / 2, page.Height.Point / 2 + 120), 100);
    }
    document.SecurityHandler.SetEncryptionToV4UsingAES();
    document.SecuritySettings.UserPassword = "pdfviewer";
    document.SecuritySettings.OwnerPassword = "owner";
    return document;
}

// A valid document cut in the middle, with garbage in place of its end: no cross-reference table, no trailer.
void Corrupted(string name)
{
    var document = new PdfDocument();
    for (var number = 1; number <= 3; number++)
    {
        var page = AddPage(document, a4, PdfSharp.PageOrientation.Portrait);
        using var g = XGraphics.FromPdfPage(page);
        DrawFrame(g, page, Hue(number));
        DrawNumber(g, number, new XPoint(page.Width.Point / 2, page.Height.Point / 2), 120);
    }
    using var valid = new MemoryStream();
    document.Save(valid);
    var bytes = valid.ToArray();
    var cut = bytes.Length / 2;
    var random = new Random(42);
    for (var i = cut; i < bytes.Length; i++)
    {
        bytes[i] = (byte)random.Next(256);
    }
    File.WriteAllBytes(PathOf(name), bytes);
    Console.WriteLine($"{name}: {bytes.Length / 1024.0:0} KB");
}

// About 100 MB: pages of incompressible images, to measure the copy to the cache and the opening time.
void Large(string name)
{
    var document = new PdfDocument();
    var number = 0;
    // A different image on every page: the same image would be stored once.
    while (true)
    {
        number++;
        var page = AddPage(document, a4, PdfSharp.PageOrientation.Portrait);
        using (var g = XGraphics.FromPdfPage(page))
        {
            using var pageStream = new MemoryStream(NoiseImage(1600, 2263, number));
            using var pageImage = XImage.FromStream(pageStream);
            g.DrawImage(pageImage, 0, 0, page.Width.Point, page.Height.Point);
            DrawNumber(g, number, new XPoint(page.Width.Point / 2, page.Height.Point / 2), 120);
        }
        if (number * 1600L * 2263 * 3 >= 100L * 1024 * 1024)
        {
            break;
        }
    }
    Save(document, name);
}

static PdfPage AddPage(PdfDocument document, XSize size, PdfSharp.PageOrientation orientation)
{
    var page = document.AddPage();
    page.Width = XUnit.FromPoint(size.Width);
    page.Height = XUnit.FromPoint(size.Height);
    page.Orientation = orientation;
    return page;
}

static XColor Hue(int number)
{
    // Twelve well distinct colors, so that neighboring pages differ at a glance.
    var hues = new[]
    {
        XColor.FromArgb(230, 25, 75), XColor.FromArgb(60, 180, 75), XColor.FromArgb(0, 130, 200),
        XColor.FromArgb(245, 130, 48), XColor.FromArgb(145, 30, 180), XColor.FromArgb(70, 240, 240),
        XColor.FromArgb(240, 50, 230), XColor.FromArgb(210, 245, 60), XColor.FromArgb(250, 190, 212),
        XColor.FromArgb(0, 128, 128), XColor.FromArgb(170, 110, 40), XColor.FromArgb(128, 0, 0),
    };
    return hues[(number - 1) % hues.Length];
}

// A colored border and a marker in the top-left corner, to see the orientation and the edges of the page.
static void DrawFrame(XGraphics g, PdfPage page, XColor color)
{
    var width = page.Width.Point;
    var height = page.Height.Point;
    g.DrawRectangle(new XPen(color, 12), 6, 6, width - 12, height - 12);
    g.DrawRectangle(new XSolidBrush(color), 24, 24, 48, 48);
}

// The page number as seven-segment digits, centered on the point.
static void DrawNumber(XGraphics g, int number, XPoint center, double digitHeight)
{
    var text = number.ToString(System.Globalization.CultureInfo.InvariantCulture);
    var digitWidth = digitHeight / 2;
    var gap = digitHeight / 5;
    var total = text.Length * digitWidth + (text.Length - 1) * gap;
    var x = center.X - total / 2;
    var y = center.Y - digitHeight / 2;
    var thickness = digitHeight / 10;
    var brush = XBrushes.Black;
    // Segments: a top, b top-right, c bottom-right, d bottom, e bottom-left, f top-left, g middle.
    string[] segments = ["abcdef", "bc", "abged", "abgcd", "fgbc", "afgcd", "afgedc", "abc", "abcdefg", "abcdfg"];
    foreach (var c in text)
    {
        var on = segments[c - '0'];
        var half = digitHeight / 2;
        if (on.Contains('a')) g.DrawRectangle(brush, x, y, digitWidth, thickness);
        if (on.Contains('g')) g.DrawRectangle(brush, x, y + half - thickness / 2, digitWidth, thickness);
        if (on.Contains('d')) g.DrawRectangle(brush, x, y + digitHeight - thickness, digitWidth, thickness);
        if (on.Contains('f')) g.DrawRectangle(brush, x, y, thickness, half);
        if (on.Contains('b')) g.DrawRectangle(brush, x + digitWidth - thickness, y, thickness, half);
        if (on.Contains('e')) g.DrawRectangle(brush, x, y + half, thickness, half);
        if (on.Contains('c')) g.DrawRectangle(brush, x + digitWidth - thickness, y + half, thickness, half);
        x += digitWidth + gap;
    }
}

// An arrow that points to the top of the content: on a rotated page it shows where the top went.
static void DrawUpArrow(XGraphics g, PdfPage page)
{
    var cx = page.Width.Point / 2;
    var top = 90.0;
    XPoint[] head = [new(cx, top), new(cx - 60, top + 80), new(cx + 60, top + 80)];
    g.DrawPolygon(XBrushes.DarkSlateGray, head, XFillMode.Winding);
    g.DrawRectangle(XBrushes.DarkSlateGray, cx - 20, top + 80, 40, 90);
}

// A padlock, to recognize the protected document once it is open.
static void DrawLock(XGraphics g, PdfPage page)
{
    var cx = page.Width.Point / 2;
    var cy = page.Height.Point / 2 - 100;
    g.DrawArc(new XPen(XColors.DarkGoldenrod, 18), cx - 50, cy - 110, 100, 120, 180, 180);
    g.DrawRectangle(XBrushes.Goldenrod, cx - 80, cy - 40, 160, 130);
}

// A scanned page: paper with a light grain, gray text lines and a large photo-like gradient. Compresses well.
static byte[] ScanImage(int width, int height, int seed)
{
    var pixels = new byte[width * height * 3];
    for (var y = 0; y < height; y++)
    {
        var line = y / 60 + seed;
        var inText = y > 400 && y < height - 1600 && y % 60 < 22 && line % 7 != 6;
        for (var x = 0; x < width; x++)
        {
            byte r, g, b;
            if (y >= height - 1400 && y < height - 300 && x >= 300 && x < width - 300)
            {
                // The "photo": a smooth gradient.
                r = (byte)(40 + 180 * x / width);
                g = (byte)(60 + 120 * (y - (height - 1400)) / 1100);
                b = (byte)(160 - 100 * x / width);
            }
            else if (inText && x > 250 && x < width - 250 - (line * 97 % 400))
            {
                r = g = b = 70;
            }
            else
            {
                // Paper, slightly warm, with a faint regular grain (random grain would not compress).
                var grain = (byte)((x * 7 + y * 13) % 5 == 0 ? 3 : 0);
                r = (byte)(250 - grain);
                g = (byte)(247 - grain);
                b = (byte)(238 - grain);
            }
            var i = (y * width + x) * 3;
            pixels[i] = r;
            pixels[i + 1] = g;
            pixels[i + 2] = b;
        }
    }
    return Png(width, height, pixels);
}

// Random pixels: they do not compress, so the size of the file is about the size of the pixels.
static byte[] NoiseImage(int width, int height, int seed)
{
    var pixels = new byte[width * height * 3];
    new Random(seed).NextBytes(pixels);
    return Png(width, height, pixels);
}

// A minimal PNG encoder (8-bit RGB, no filter), so no imaging library is needed.
static byte[] Png(int width, int height, byte[] rgb)
{
    using var output = new MemoryStream();
    output.Write([0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A]);

    var header = new byte[13];
    BinaryPrimitives.WriteInt32BigEndian(header.AsSpan(0), width);
    BinaryPrimitives.WriteInt32BigEndian(header.AsSpan(4), height);
    header[8] = 8; // bit depth
    header[9] = 2; // RGB
    WriteChunk(output, "IHDR", header);

    using var compressed = new MemoryStream();
    using (var zlib = new ZLibStream(compressed, CompressionLevel.Optimal, leaveOpen: true))
    {
        var stride = width * 3;
        for (var y = 0; y < height; y++)
        {
            zlib.WriteByte(0); // filter: none
            zlib.Write(rgb, y * stride, stride);
        }
    }
    WriteChunk(output, "IDAT", compressed.ToArray());
    WriteChunk(output, "IEND", []);
    return output.ToArray();
}

static void WriteChunk(Stream output, string type, byte[] data)
{
    Span<byte> number = stackalloc byte[4];
    BinaryPrimitives.WriteInt32BigEndian(number, data.Length);
    output.Write(number);
    var typeBytes = System.Text.Encoding.ASCII.GetBytes(type);
    output.Write(typeBytes);
    output.Write(data);
    BinaryPrimitives.WriteUInt32BigEndian(number, Crc32(typeBytes, data));
    output.Write(number);
}

static uint Crc32(byte[] type, byte[] data)
{
    var crc = 0xFFFFFFFFu;
    foreach (var b in type.Concat(data))
    {
        crc ^= b;
        for (var k = 0; k < 8; k++)
        {
            crc = (crc & 1) != 0 ? (crc >> 1) ^ 0xEDB88320u : crc >> 1;
        }
    }
    return ~crc;
}
