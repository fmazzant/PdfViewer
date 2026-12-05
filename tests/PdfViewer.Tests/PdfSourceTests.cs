namespace PdfViewer.Tests;

public class PdfSourceTests
{
    [Theory]
    [InlineData("https://example.com/manual.pdf")]
    [InlineData("http://example.com/manual.pdf")]
    public void Http_urls_become_uri_sources(string value)
    {
        var source = PdfSource.FromString(value);

        var uri = Assert.IsType<UriPdfSource>(source);
        Assert.Equal(new Uri(value), uri.Uri);
    }

    [Fact]
    public void Rooted_paths_become_file_sources()
    {
        var path = Path.Combine(Path.GetTempPath(), "contract.pdf");

        var source = PdfSource.FromString(path);

        Assert.Equal(path, Assert.IsType<FilePdfSource>(source).Path);
    }

    [Theory]
    [InlineData("contract.pdf")]
    [InlineData("docs/contract.pdf")]
    public void Other_strings_become_asset_sources(string value)
    {
        PdfSource source = value;

        Assert.Equal(value, Assert.IsType<AssetPdfSource>(source).Name);
    }

    [Fact]
    public void Type_converter_reads_xaml_strings()
    {
        var converter = new PdfSourceTypeConverter();

        Assert.True(converter.CanConvertFrom(null, typeof(string)));
        Assert.IsType<AssetPdfSource>(converter.ConvertFrom(null, null, "contract.pdf"));
    }

    [Fact]
    public void Relative_uris_are_rejected()
        => Assert.Throws<ArgumentException>(() => PdfSource.FromUri(new Uri("manual.pdf", UriKind.Relative)));
}
