using System.Globalization;
using System.Xml.Linq;

namespace Latiprimere.FakeEsclScanner;

/// <summary>
/// A scan as a client asked for it, read from its <c>ScanSettings</c>.
/// </summary>
public sealed record FakeScanSettings
{
	/// <summary>The unit sizes are given in, whatever the resolution: 300ths of an inch.</summary>
	internal const int UnitsPerInch = 300;

	/// <summary>Gets where from: <c>Platen</c> or <c>Feeder</c>.</summary>
	public required string InputSource { get; init; }

	/// <summary>Gets a value indicating whether both sides are asked for.</summary>
	public bool Duplex { get; init; }

	/// <summary>Gets the colour mode.</summary>
	public required string ColorMode { get; init; }

	/// <summary>Gets the format, as a MIME type.</summary>
	public required string DocumentFormat { get; init; }

	/// <summary>Gets the resolution across the page.</summary>
	public required int XResolution { get; init; }

	/// <summary>Gets the resolution down the page.</summary>
	public required int YResolution { get; init; }

	/// <summary>Gets the area's width, in 300ths of an inch.</summary>
	public required int Width { get; init; }

	/// <summary>Gets the area's height, in 300ths of an inch.</summary>
	public required int Height { get; init; }

	/// <summary>Gets the area's distance from the left, in 300ths of an inch.</summary>
	public int XOffset { get; init; }

	/// <summary>Gets the area's distance from the top, in 300ths of an inch.</summary>
	public int YOffset { get; init; }

	/// <summary>
	/// Reads a client's request.
	/// </summary>
	/// <param name="document">The request.</param>
	/// <returns>The settings, or <see langword="null"/> if it isn't a <c>ScanSettings</c> with every setting needed.</returns>
	internal static FakeScanSettings? Read(XDocument document)
	{
		if (document.Root?.Name.LocalName != "ScanSettings")
		{
			return null;
		}

		string? source = FakeScanSettings.GetText(document, "InputSource");
		string? colorMode = FakeScanSettings.GetText(document, "ColorMode");
		string? format = FakeScanSettings.GetText(document, "DocumentFormatExt") ?? FakeScanSettings.GetText(document, "DocumentFormat");
		int? xResolution = FakeScanSettings.GetNumber(document, "XResolution");
		int? yResolution = FakeScanSettings.GetNumber(document, "YResolution");
		int? width = FakeScanSettings.GetNumber(document, "Width");
		int? height = FakeScanSettings.GetNumber(document, "Height");

		if (source is null || colorMode is null || format is null || xResolution is null || yResolution is null || width is null || height is null)
		{
			return null;
		}

		return new FakeScanSettings
		{
			InputSource    = source,
			Duplex         = FakeScanSettings.GetText(document, "Duplex") == "true",
			ColorMode      = colorMode,
			DocumentFormat = format,
			XResolution    = xResolution.Value,
			YResolution    = yResolution.Value,
			Width          = width.Value,
			Height         = height.Value,
			XOffset        = FakeScanSettings.GetNumber(document, "XOffset") ?? 0,
			YOffset        = FakeScanSettings.GetNumber(document, "YOffset") ?? 0
		};
	}

	/// <summary>
	/// Tells whether a scanner can do it.
	/// </summary>
	/// <param name="profile">The scanner.</param>
	/// <returns>Whether every setting is one it lists.</returns>
	internal bool IsOfferedBy(FakeScannerProfile profile)
	{
		FakeScannerSource? source = (this.InputSource, this.Duplex) switch
		{
			("Platen", false) => profile.Platen,
			("Feeder", false) => profile.FeederSimplex,
			("Feeder", true)  => profile.FeederDuplex,
			_                 => null
		};

		return source is not null
			   && source.ColorModes.Contains(this.ColorMode)
			   && source.Formats.Contains(this.DocumentFormat)
			   && source.Resolutions.Contains((this.XResolution, this.YResolution))
			   && this.XOffset >= 0
			   && this.YOffset >= 0
			   && this.Width >= source.Minimum.Width
			   && this.Height >= source.Minimum.Height
			   && this.XOffset + this.Width <= source.Maximum.Width
			   && this.YOffset + this.Height <= source.Maximum.Height;
	}

	/// <summary>
	/// Gets the text of the first element with a name, in any namespace.
	/// </summary>
	/// <param name="document">The request.</param>
	/// <param name="name">The element's name.</param>
	/// <returns>Its text, or <see langword="null"/>.</returns>
	private static string? GetText(XDocument document, string name)
	{
		return document.Descendants().FirstOrDefault(element => element.Name.LocalName == name)?.Value.Trim();
	}

	/// <summary>
	/// Gets the number in the first element with a name.
	/// </summary>
	/// <param name="document">The request.</param>
	/// <param name="name">The element's name.</param>
	/// <returns>The number, or <see langword="null"/>.</returns>
	private static int? GetNumber(XDocument document, string name)
	{
		return int.TryParse(FakeScanSettings.GetText(document, name), NumberStyles.None, CultureInfo.InvariantCulture, out int number) ? number : null;
	}
}
