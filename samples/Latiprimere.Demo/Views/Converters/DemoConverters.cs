using Avalonia;
using Avalonia.Data.Converters;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Latiprimere.Demo.Presentation;

namespace Latiprimere.Demo.Views.Converters;

/// <summary>
/// The demo's value converters, used from its views with <c>x:Static</c>.
/// </summary>
internal static class DemoConverters
{
	/// <summary>How wide a printer's picture is shown, in pixels; it is decoded at this width, whatever its size.</summary>
	public const int IconWidth = 128;

	/// <summary>Colours a printer's state dot: idle green, printing blue, stopped red, unknown grey.</summary>
	public static readonly FuncValueConverter<PrinterState, IBrush> PrinterStateBrush =
		new FuncValueConverter<PrinterState, IBrush>(state => state switch
		{
			PrinterState.Idle => Brushes.SeaGreen,
			PrinterState.Processing => Brushes.DodgerBlue,
			PrinterState.Stopped => Brushes.Firebrick,
			_ => Brushes.Gray,
		});

	/// <summary>Colours a reason's dot by how serious it is.</summary>
	public static readonly FuncValueConverter<ReasonSeverity, IBrush> SeverityBrush =
		new FuncValueConverter<ReasonSeverity, IBrush>(severity => severity switch
		{
			ReasonSeverity.Error => Brushes.Firebrick,
			ReasonSeverity.Warning => Brushes.Orange,
			ReasonSeverity.Report => Brushes.DodgerBlue,
			_ => Brushes.Gray,
		});

	/// <summary>
	/// Decodes a printer's picture, at <see cref="IconWidth"/> pixels wide, so a picture claiming to be huge can't
	/// take the memory its full size would. One that isn't an image gives none, and the generic picture is shown.
	/// </summary>
	public static readonly FuncValueConverter<byte[]?, Bitmap?> IconBitmap =
		new FuncValueConverter<byte[]?, Bitmap?>(DemoConverters.DecodeIcon);

	/// <summary>Fades a supply's bar whose level isn't known.</summary>
	public static readonly FuncValueConverter<bool, double> KnownOpacity =
		new FuncValueConverter<bool, double>(known => known ? 1.0 : 0.35);

	/// <summary>
	/// Colours a supply's bar in its colours: one colour plain, several in equal stripes along the bar, none grey.
	/// </summary>
	public static readonly FuncValueConverter<IReadOnlyList<string>?, IBrush> SupplyBrush =
		new FuncValueConverter<IReadOnlyList<string>?, IBrush>(DemoConverters.SupplyColors);

	/// <summary>
	/// Decodes a picture's bytes.
	/// </summary>
	/// <param name="bytes">The picture, as fetched, or null.</param>
	/// <returns>The picture, or null when there is none or it can't be decoded.</returns>
	private static Bitmap? DecodeIcon(byte[]? bytes)
	{
		if (bytes == null || bytes.Length == 0)
		{
			return null;
		}

		try
		{
			using MemoryStream stream = new MemoryStream(bytes);

			return Bitmap.DecodeToWidth(stream, DemoConverters.IconWidth, BitmapInterpolationMode.HighQuality);
		}
		catch (Exception exception) when (exception is ArgumentException or InvalidOperationException or NotSupportedException or IOException)
		{
			// Not an image the decoder takes: the printer's say-so, no more
			return null;
		}
	}

	/// <summary>
	/// Makes the brush for a supply's colours.
	/// </summary>
	/// <param name="colors">Its colours, as <c>#RRGGBB</c>.</param>
	/// <returns>The brush.</returns>
	private static IBrush SupplyColors(IReadOnlyList<string>? colors)
	{
		List<Color> parsed = [];

		foreach (string color in colors ?? [])
		{
			if (Color.TryParse(color, out Color value))
			{
				parsed.Add(value);
			}
		}

		if (parsed.Count == 0)
		{
			return Brushes.Gray;
		}

		if (parsed.Count == 1)
		{
			return new SolidColorBrush(parsed[0]);
		}

		// Hard stops, so each colour is a band of its own
		LinearGradientBrush stripes = new LinearGradientBrush
		{
			StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative),
			EndPoint = new RelativePoint(1, 0, RelativeUnit.Relative),
		};

		for (int index = 0; index < parsed.Count; index++)
		{
			stripes.GradientStops.Add(new GradientStop(parsed[index], (double)index / parsed.Count));
			stripes.GradientStops.Add(new GradientStop(parsed[index], (double)(index + 1) / parsed.Count));
		}

		return stripes;
	}
}
