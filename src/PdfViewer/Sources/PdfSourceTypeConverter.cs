using System.ComponentModel;
using System.Globalization;

namespace Mafesoft.Maui.PdfViewer;

/// <summary>Lets XAML set <see cref="PdfViewer.Source"/> with a string: <c>Source="contract.pdf"</c>.</summary>
public sealed class PdfSourceTypeConverter : TypeConverter
{
    /// <inheritdoc />
    public override bool CanConvertFrom(ITypeDescriptorContext? context, Type sourceType)
        => sourceType == typeof(string) || sourceType == typeof(Uri) || base.CanConvertFrom(context, sourceType);

    /// <inheritdoc />
    public override object? ConvertFrom(ITypeDescriptorContext? context, CultureInfo? culture, object value) => value switch
    {
        string s => PdfSource.FromString(s),
        Uri uri => PdfSource.FromUri(uri),
        _ => base.ConvertFrom(context, culture, value),
    };
}
