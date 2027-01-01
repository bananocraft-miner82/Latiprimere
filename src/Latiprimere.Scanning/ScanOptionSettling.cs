using System.Globalization;
using Latiprimere.Scanning.Resources;

namespace Latiprimere.Scanning;

/// <summary>
/// Settles a scan's options for one scanner: fills in what they leave to it, and refuses what it can't do.
/// </summary>
internal static class ScanOptionSettling
{
	/// <summary>
	/// Tells whether where to scan from depends on there being paper in the feeder.
	/// </summary>
	/// <param name="options">The options asked for.</param>
	/// <param name="capabilities">What the scanner can do.</param>
	/// <returns>Whether the feeder's state is needed to settle them.</returns>
	internal static bool NeedsFeederState(ScanOptions options, ScannerCapabilities capabilities)
	{
		return options.Source == ScanSource.Automatic
			     && !options.Duplex && capabilities.Flatbed is not null
				 && ScanOptionSettling.HasFeeder(capabilities);
	}

	/// <summary>
	/// Settles a scan's options.
	/// </summary>
	/// <param name="scannerId">The scanner's ID, for messages.</param>
	/// <param name="options">The options asked for.</param>
	/// <param name="capabilities">What the scanner can do.</param>
	/// <param name="feederState">The feeder's state, where <see cref="NeedsFeederState"/> says it matters.</param>
	/// <returns>The options, with none left to the scanner.</returns>
	/// <exception cref="NotSupportedException">The scanner can't do something they ask for.</exception>
	internal static ScanOptions Settle(string scannerId, ScanOptions options, ScannerCapabilities capabilities, ScanFeederState feederState)
	{
		string id = PrinterIdRedaction.WithoutUserInfo(scannerId);
		ScanSource source = ScanOptionSettling.ChooseSource(id, options, capabilities, feederState);
		ScanSourceCapabilities offered = ScanOptionSettling.GetOffered(id, source, options.Duplex, capabilities);
		string sourceName = source == ScanSource.Flatbed ? ExceptionMessages.SourceFlatbed : ExceptionMessages.SourceFeeder;

		ScanColorMode colorMode = options.ColorMode == ScanColorMode.Automatic ? ScanOptionSettling.ChooseColorMode(offered.ColorModes) : options.ColorMode;
		int resolution = options.Resolution ?? ScanOptionSettling.ChooseResolution(offered.Resolutions);

		// A scanner that lists none of something is asked and left to answer
		if (!ScanOptionSettling.Offers(offered.ColorModes, colorMode))
		{
			throw new NotSupportedException(ExceptionMessages.FormatColorModeNotSupported(id, colorMode, sourceName, string.Join(", ", offered.ColorModes)));
		}

		if (!ScanOptionSettling.Offers(offered.Resolutions, resolution))
		{
			string resolutions = string.Join(", ", offered.Resolutions.Select(value => value.ToString(CultureInfo.InvariantCulture)));

			throw new NotSupportedException(ExceptionMessages.FormatResolutionNotSupported(id, resolution, sourceName, resolutions));
		}

		if (!ScanOptionSettling.Offers(offered.Formats, options.Format))
		{
			throw new NotSupportedException(ExceptionMessages.FormatFormatNotSupported(id, options.Format, sourceName, string.Join(", ", offered.Formats)));
		}

		if (options.MediaSize is not null && !offered.Fits(options.MediaSize))
		{
			string message = ExceptionMessages.FormatMediaSizeNotSupported
			(
				id,
				options.MediaSize.DisplayName,
				sourceName,
				ScanOptionSettling.FormatLength(offered.MinimumWidthMillimeters),
				ScanOptionSettling.FormatLength(offered.MinimumHeightMillimeters),
				ScanOptionSettling.FormatLength(offered.MaximumWidthMillimeters),
				ScanOptionSettling.FormatLength(offered.MaximumHeightMillimeters)
			);

			throw new NotSupportedException(message);
		}

		return options with { Source = source, ColorMode = colorMode, Resolution = resolution };
	}

	/// <summary>
	/// Chooses where to scan from.
	/// </summary>
	/// <param name="id">The scanner's ID, for messages.</param>
	/// <param name="options">The options asked for.</param>
	/// <param name="capabilities">What the scanner can do.</param>
	/// <param name="feederState">The feeder's state.</param>
	/// <returns>The glass or the feeder.</returns>
	/// <exception cref="NotSupportedException">The scanner has neither.</exception>
	private static ScanSource ChooseSource(string id, ScanOptions options, ScannerCapabilities capabilities, ScanFeederState feederState)
	{
		if (options.Source != ScanSource.Automatic)
		{
			return options.Source;
		}

		bool hasFeeder = ScanOptionSettling.HasFeeder(capabilities);

		if (capabilities.Flatbed is null && !hasFeeder)
		{
			throw new NotSupportedException(ExceptionMessages.FormatNoSource(id));
		}

		// Both sides take a feeder, so a scanner without one is refused for that, not for its glass
		bool usesFeeder = options.Duplex || capabilities.Flatbed is null || (hasFeeder && feederState == ScanFeederState.Loaded);

		return usesFeeder ? ScanSource.Feeder : ScanSource.Flatbed;
	}

	/// <summary>
	/// Gets what the scanner can do from where the scan is from.
	/// </summary>
	/// <param name="id">The scanner's ID, for messages.</param>
	/// <param name="source">The glass or the feeder.</param>
	/// <param name="isDuplex">Whether both sides are asked for.</param>
	/// <param name="capabilities">What the scanner can do.</param>
	/// <returns>What it can do from there.</returns>
	/// <exception cref="NotSupportedException">The scanner can't scan from there, or not both sides.</exception>
	private static ScanSourceCapabilities GetOffered(string id, ScanSource source, bool isDuplex, ScannerCapabilities capabilities)
	{
		if (isDuplex)
		{
			if (source == ScanSource.Flatbed)
			{
				throw new NotSupportedException(ExceptionMessages.DuplexFromFlatbed);
			}

			return capabilities.FeederDuplex ?? throw new NotSupportedException(ExceptionMessages.FormatDuplexNotSupported(id));
		}

		ScanSourceCapabilities? offered = source == ScanSource.Flatbed ? capabilities.Flatbed : capabilities.Feeder;

		if (offered is null)
		{
			string sourceName = source == ScanSource.Flatbed ? ExceptionMessages.SourceFlatbed : ExceptionMessages.SourceFeeder;

			throw new NotSupportedException(ExceptionMessages.FormatSourceNotSupported(id, sourceName));
		}

		return offered;
	}

	/// <summary>
	/// Tells whether the scanner has a feeder to scan one side of each sheet from.
	/// </summary>
	/// <param name="capabilities">What the scanner can do.</param>
	/// <returns>Whether it has.</returns>
	private static bool HasFeeder(ScannerCapabilities capabilities)
	{
		return capabilities.Feeder is not null;
	}

	/// <summary>
	/// Chooses the most colourful mode offered.
	/// </summary>
	/// <param name="offered">The modes the scanner lists, or none.</param>
	/// <returns>The mode; colour if none is listed.</returns>
	private static ScanColorMode ChooseColorMode(IReadOnlyList<ScanColorMode> offered)
	{
		ScanColorMode[] preferred = [ScanColorMode.Color, ScanColorMode.Grayscale, ScanColorMode.BlackAndWhite];

		return preferred.FirstOrDefault(offered.Contains, ScanColorMode.Color);
	}

	/// <summary>
	/// Chooses the resolution nearest <see cref="ScanOptions.PreferredResolution"/>, the higher of two as near.
	/// </summary>
	/// <param name="offered">The resolutions the scanner lists, or none.</param>
	/// <returns>The resolution; the preferred one if none is listed.</returns>
	private static int ChooseResolution(IReadOnlyList<int> offered)
	{
		return offered
			.OrderBy(value => Math.Abs((long)value - ScanOptions.PreferredResolution))
			.ThenByDescending(value => value)
			.FirstOrDefault(ScanOptions.PreferredResolution);
	}

	/// <summary>
	/// Tells whether the scanner offers something, or doesn't say what it offers.
	/// </summary>
	/// <typeparam name="T">What kind of thing.</typeparam>
	/// <param name="offered">What it lists.</param>
	/// <param name="wanted">What is wanted.</param>
	/// <returns>Whether to ask it.</returns>
	private static bool Offers<T>(IReadOnlyList<T> offered, T wanted)
	{
		return offered.Count == 0 || offered.Contains(wanted);
	}

	/// <summary>
	/// Writes a length for a message.
	/// </summary>
	/// <param name="millimeters">The length.</param>
	/// <returns>It, to a tenth of a millimetre.</returns>
	private static string FormatLength(double millimeters)
	{
		return millimeters.ToString("0.#", CultureInfo.CurrentCulture);
	}
}
