using System.Globalization;
using Avalonia.Data.Converters;
using Avalonia.Media;

namespace Latiprimere.Documents.Designer;

/// <summary>
/// Makes an icon's geometry from its path data, once for each icon, so the view models hold only text and are
/// tested without Avalonia's platform.
/// </summary>
internal sealed class IconGeometry : IValueConverter
{
	/// <summary>The icons made so far, by their path data.</summary>
	private readonly Dictionary<string, Geometry> made = new Dictionary<string, Geometry>(StringComparer.Ordinal);

	/// <summary>Gets the converter.</summary>
	public static IconGeometry Converter { get; } = new IconGeometry();

	/// <inheritdoc/>
	public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
	{
		if (value is not string data)
		{
			return null;
		}

		if (!this.made.TryGetValue(data, out Geometry? geometry))
		{
			geometry = StreamGeometry.Parse(data);
			this.made[data] = geometry;
		}

		return geometry;
	}

	/// <inheritdoc/>
	public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
	{
		throw new NotSupportedException();
	}
}
