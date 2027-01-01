using System.Xml.Linq;

namespace Latiprimere.Scanning.Escl.Protocol;

/// <summary>
/// What a scanner says it is and can do, from its <c>ScannerCapabilities</c>.
/// </summary>
internal sealed record EsclCapabilities
{
	/// <summary>The name of the answer's root.</summary>
	internal const string RootName = "ScannerCapabilities";

	/// <summary>The version asked with when a scanner doesn't say which it speaks.</summary>
	private const string DefaultVersion = "2.0";

	/// <summary>Gets the version of eSCL it speaks.</summary>
	public string Version { get; init; } = EsclCapabilities.DefaultVersion;

	/// <summary>Gets its make and model, if it gives them.</summary>
	public string? MakeAndModel { get; init; }

	/// <summary>Gets its UUID, normalised, if it gives one. It announces the same one.</summary>
	public string? Uuid { get; init; }

	/// <summary>Gets what its glass does, or <see langword="null"/> without one.</summary>
	public EsclSource? Platen { get; init; }

	/// <summary>Gets what its feeder does with one side, or <see langword="null"/> without a feeder.</summary>
	public EsclSource? FeederSimplex { get; init; }

	/// <summary>Gets what its feeder does with both sides, or <see langword="null"/> if it can't.</summary>
	public EsclSource? FeederDuplex { get; init; }

	/// <summary>Gets how many sheets its feeder holds, if it says.</summary>
	public int? FeederCapacity { get; init; }

	/// <summary>
	/// Reads a scanner's answer.
	/// </summary>
	/// <param name="root">Its root.</param>
	/// <returns>What it says. What isn't recognised is left out.</returns>
	internal static EsclCapabilities Read(XElement root)
	{
		string? version = EsclXml.GetText(root, "Version");

		return new EsclCapabilities
		{
			// It goes back in the scan's settings, so only what a version can be
			Version        = version is not null && version.All(character => char.IsAsciiDigit(character) || character == '.') ? version : EsclCapabilities.DefaultVersion,
			MakeAndModel   = EsclXml.GetText(root, "MakeAndModel"),
			Uuid           = DnsSdText.NormalizeUuid(EsclXml.GetText(root, "UUID")),
			Platen         = EsclCapabilities.ReadSource(root, "PlatenInputCaps"),
			FeederSimplex  = EsclCapabilities.ReadSource(root, "AdfSimplexInputCaps"),
			FeederDuplex   = EsclCapabilities.ReadSource(root, "AdfDuplexInputCaps"),
			FeederCapacity = EsclXml.GetNumber(root, "FeederCapacity")
		};
	}

	/// <summary>
	/// Gives what the scanner can do as an application sees it.
	/// </summary>
	/// <returns>The capabilities.</returns>
	internal ScannerCapabilities ToScannerCapabilities()
	{
		return new ScannerCapabilities
		{
			Flatbed        = this.Platen?.Capabilities,
			Feeder         = this.FeederSimplex?.Capabilities,
			FeederDuplex   = this.FeederDuplex?.Capabilities,
			FeederCapacity = this.FeederCapacity
		};
	}

	/// <summary>
	/// Reads what the scanner can do from one place.
	/// </summary>
	/// <param name="root">The answer's root.</param>
	/// <param name="name">The place's element.</param>
	/// <returns>What it can do; or <see langword="null"/> if it isn't there, or doesn't say how large an area it scans,
	/// without which no scan can be asked for.</returns>
	private static EsclSource? ReadSource(XElement root, string name)
	{
		XElement? source = EsclXml.FindAll(root, name).FirstOrDefault();

		if (source is null)
		{
			return null;
		}

		int maximumWidth = EsclXml.GetNumber(source, "MaxWidth") ?? 0;
		int maximumHeight = EsclXml.GetNumber(source, "MaxHeight") ?? 0;

		if (maximumWidth == 0 || maximumHeight == 0)
		{
			return null;
		}

		(int Minimum, int Maximum) width = (Math.Min(EsclXml.GetNumber(source, "MinWidth") ?? 0, maximumWidth), maximumWidth);
		(int Minimum, int Maximum) height = (Math.Min(EsclXml.GetNumber(source, "MinHeight") ?? 0, maximumHeight), maximumHeight);

		return new EsclSource
		{
			Width        = width,
			Height       = height,
			Capabilities = new ScanSourceCapabilities
			{
				MinimumWidthMillimeters  = EsclSource.ToMillimeters(width.Minimum),
				MaximumWidthMillimeters  = EsclSource.ToMillimeters(width.Maximum),
				MinimumHeightMillimeters = EsclSource.ToMillimeters(height.Minimum),
				MaximumHeightMillimeters = EsclSource.ToMillimeters(height.Maximum),
				ColorModes               = EsclCapabilities.ReadList(source, ["ColorMode"], EsclNames.ToColorMode),
				Resolutions              = EsclCapabilities.ReadResolutions(source),
				Formats                  = EsclCapabilities.ReadList(source, ["DocumentFormat", "DocumentFormatExt"], EsclNames.ToFormat)
			}
		};
	}

	/// <summary>
	/// Reads a list of values.
	/// </summary>
	/// <typeparam name="T">What they are.</typeparam>
	/// <param name="source">Where to look.</param>
	/// <param name="names">The names each may have.</param>
	/// <param name="read">Reads one, or gives <see langword="null"/> for one not known.</param>
	/// <returns>The values known, each once.</returns>
	private static List<T> ReadList<T>(XElement source, string[] names, Func<string, T?> read)
		where T : struct
	{
		return names
			.SelectMany(name => EsclXml.FindAll(source, name))
			.Select(element => read(element.Value.Trim()))
			.OfType<T>()
			.Distinct()
			.ToList();
	}

	/// <summary>
	/// Reads the resolutions that are the same across the page and down it. A Kyocera lists others, for faxes.
	/// </summary>
	/// <param name="source">Where to look.</param>
	/// <returns>The resolutions, lowest first.</returns>
	private static List<int> ReadResolutions(XElement source)
	{
		return EsclXml.FindAll(source, "DiscreteResolution")
			.Select(resolution => (X: EsclXml.GetNumber(resolution, "XResolution"), Y: EsclXml.GetNumber(resolution, "YResolution")))
			.Where(resolution => resolution.X > 0 && resolution.X == resolution.Y)
			.Select(resolution => resolution.X!.Value)
			.Distinct()
			.Order()
			.ToList();
	}
}
