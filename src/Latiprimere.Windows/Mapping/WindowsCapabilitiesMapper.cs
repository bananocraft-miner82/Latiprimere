using System.Globalization;
using System.Xml;
using Latiprimere.Windows.Interop;
using Latiprimere.Windows.PrintTickets;
using Latiprimere.Windows.Spooler;

namespace Latiprimere.Windows.Mapping;

/// <summary>
/// Maps a Windows printer driver's capabilities to <see cref="PrinterCapabilities"/>.
/// </summary>
internal static class WindowsCapabilitiesMapper
{
	/// <summary>Tenths of a millimetre in a millimetre.</summary>
	private const double TenthsPerMillimetre = 10.0;

	/// <summary>
	/// Creates capabilities from a driver's capabilities.
	/// </summary>
	/// <param name="record">The driver's capabilities and defaults.</param>
	/// <returns>The capabilities.</returns>
	internal static PrinterCapabilities ToCapabilities(WindowsCapabilitiesRecord record)
	{
		ArgumentNullException.ThrowIfNull(record);

		// Name each size once, by its standard name; the first of several driver entries for one size wins
		List<(short Id, MediaSize Size)> papers = record.Papers
			.Where(WindowsCapabilitiesMapper.HasSize)
			.Select(paper => (paper.Id, Size: WindowsCapabilitiesMapper.ToMediaSize(paper)))
			.DistinctBy(paper => paper.Size.Name, StringComparer.Ordinal)
			.ToList();

		MediaSize? defaultSize = papers
			.Where(paper => paper.Id == record.DefaultPaperId)
			.Select(paper => paper.Size)
			.FirstOrDefault();

		return new PrinterCapabilities
		{
			MediaSizes        = papers.Select(paper => paper.Size).ToList(),
			DefaultMediaSize  = defaultSize,
			DuplexModes       = record.CanDuplex
				? new[] { DuplexMode.OneSided, DuplexMode.LongEdge, DuplexMode.ShortEdge }
				: new[] { DuplexMode.OneSided },
			DefaultDuplexMode = record.DefaultDuplex switch
			{
				DevModeConstants.DuplexSimplex => DuplexMode.OneSided,
				DevModeConstants.DuplexVertical => DuplexMode.LongEdge,
				DevModeConstants.DuplexHorizontal => DuplexMode.ShortEdge,
				_ => null,
			},
			// Latiprimere renders black and white itself, checks each page's colour for auto, and turns the pages for
			// the reverse orientations, so any driver can (ADR 0067)
			ColorModes        = record.IsColorDevice
				? new[] { ColorMode.Monochrome, ColorMode.Color, ColorMode.Auto, ColorMode.BiLevel }
				: new[] { ColorMode.Monochrome, ColorMode.BiLevel },
			DefaultColorMode  = record.DefaultColor switch
			{
				DevModeConstants.ColorMonochrome => ColorMode.Monochrome,
				DevModeConstants.ColorColor => ColorMode.Color,
				_ => null,
			},
			MaxCopies         = record.MaxCopies,
			Orientations      = record.CanPrintLandscape
				? new[] { PageOrientation.Portrait, PageOrientation.Landscape, PageOrientation.ReverseLandscape, PageOrientation.ReversePortrait }
				: new[] { PageOrientation.Portrait, PageOrientation.ReversePortrait },
			InputTrays        = record.Bins
				.Select(bin => new InputTray { Id = bin.Id.ToString(CultureInfo.InvariantCulture), Name = bin.Name })
				.ToList(),
			MediaTypes        = record.MediaTypes
				.Select(type => new MediaType { Id = type.Id.ToString(CultureInfo.InvariantCulture), Name = type.Name })
				.ToList(),
			CustomMediaSizes  = WindowsCapabilitiesMapper.ToCustomRange(record) is { } range ? [range] : [],
			Resolutions       = WindowsCapabilitiesMapper.ToResolutions(record),
			// Latiprimere places the pages on the GDI path, so every driver takes any count (ADR 0083)
			MaxPagesPerSheet  = PrintOptions.MaximumPagesPerSheet,
			// And lays out booklets there, for a driver that prints them two-sided: one that prints one side would
			// put each side on a sheet of its own, which can't be folded (ADR 0084)
			SupportsBooklet   = record.CanDuplex,
			DefaultResolution = record.DefaultResolution is { } resolution ? new PrintResolution(resolution.Across, resolution.Down) : null,

			// The spooler pauses, resumes, restarts and orders any queue's jobs (ADR 0077)
			SupportsHoldingJobs    = true,
			SupportsJobPriority    = true,
			SupportsRestartingJobs = true
		};
	}

	/// <summary>
	/// Gets the custom sizes a driver takes: its DC_MINEXTENT to DC_MAXEXTENT, when it lists DMPAPER_USER among its
	/// papers, as drivers that take no custom size may still give extents (ADR 0056).
	/// </summary>
	/// <param name="record">The driver's capabilities.</param>
	/// <returns>The range, or <see langword="null"/> if the driver takes no custom size.</returns>
	internal static MediaSizeRange? ToCustomRange(WindowsCapabilitiesRecord record)
	{
		ArgumentNullException.ThrowIfNull(record);

		bool takesCustom = record.Papers.Any(paper => paper.Id == DevModeConstants.PaperUser);

		if (!takesCustom || record.MinExtent is not { } min || record.MaxExtent is not { } max)
		{
			return null;
		}

		return new MediaSizeRange
		{
			MinWidthMillimeters  = min.Width / 10.0,
			MaxWidthMillimeters  = max.Width / 10.0,
			MinHeightMillimeters = min.Length / 10.0,
			MaxHeightMillimeters = max.Length / 10.0
		};
	}

	/// <summary>
	/// Gets the resolutions a driver lists, coarsest first (ADR 0083).
	/// </summary>
	/// <param name="record">The driver's capabilities.</param>
	/// <returns>The resolutions.</returns>
	internal static List<PrintResolution> ToResolutions(WindowsCapabilitiesRecord record)
	{
		ArgumentNullException.ThrowIfNull(record);

		return record.Resolutions
			.Where(resolution => resolution.Across > 0 && resolution.Down > 0)
			.Select(resolution => new PrintResolution(resolution.Across, resolution.Down))
			.Distinct()
			.OrderBy(resolution => Math.Max(resolution.Across, resolution.Down))
			.ThenBy(resolution => resolution.Across)
			.ToList();
	}

	/// <summary>
	/// Finds the driver's paper type with a given ID, as <see cref="ToCapabilities"/> gives it.
	/// </summary>
	/// <param name="record">The driver's capabilities.</param>
	/// <param name="typeId">The type's ID.</param>
	/// <returns>The DMMEDIA_* number, or <see langword="null"/> if the driver has no such type.</returns>
	internal static uint? FindMediaTypeId(WindowsCapabilitiesRecord record, string typeId)
	{
		ArgumentNullException.ThrowIfNull(record);
		ArgumentNullException.ThrowIfNull(typeId);

		if (!uint.TryParse(typeId, NumberStyles.None, CultureInfo.InvariantCulture, out uint id))
		{
			return null;
		}

		return record.MediaTypes.Any(type => type.Id == id) ? id : null;
	}

	/// <summary>
	/// Finds the driver's paper with a given PWG name, named as <see cref="ToCapabilities"/> names it.
	/// </summary>
	/// <param name="record">The driver's capabilities.</param>
	/// <param name="mediaSizeName">The PWG name, such as <c>iso_a4_210x297mm</c>.</param>
	/// <returns>The DMPAPER_* number, or <see langword="null"/> if the driver has no such paper.</returns>
	internal static short? FindPaperId(WindowsCapabilitiesRecord record, string mediaSizeName)
	{
		ArgumentNullException.ThrowIfNull(record);
		ArgumentNullException.ThrowIfNull(mediaSizeName);

		// The first of several driver entries for one size, as in the capabilities
		return record.Papers
			.Where(WindowsCapabilitiesMapper.HasSize)
			.Where(paper => string.Equals(WindowsCapabilitiesMapper.ToMediaSize(paper).Name, mediaSizeName, StringComparison.Ordinal))
			.Select(paper => (short?)paper.Id)
			.FirstOrDefault();
	}

	/// <summary>
	/// Finds the driver's paper source with a given tray ID.
	/// </summary>
	/// <param name="record">The driver's capabilities.</param>
	/// <param name="trayId">The tray ID, a DMBIN_* number as <see cref="ToCapabilities"/> writes it.</param>
	/// <returns>The DMBIN_* number, or <see langword="null"/> if the driver has no such source.</returns>
	internal static short? FindBinId(WindowsCapabilitiesRecord record, string trayId)
	{
		ArgumentNullException.ThrowIfNull(record);
		ArgumentNullException.ThrowIfNull(trayId);

		if (!short.TryParse(trayId, NumberStyles.None, CultureInfo.InvariantCulture, out short binId))
		{
			return null;
		}

		return record.Bins.Any(bin => bin.Id == binId) ? binId : null;
	}

	/// <summary>
	/// Checks a driver's paper has a size a paper can have, more than 0 and at most 100 metres each way, as
	/// <see cref="MediaSize"/> requires; some drivers list a custom entry as 0 by 0.
	/// </summary>
	/// <param name="paper">The driver's paper.</param>
	/// <returns>Whether it has.</returns>
	private static bool HasSize(WindowsPaperRecord paper)
	{
		const int maxTenths = 1_000_000; // 100 metres

		return paper.WidthTenthsOfMillimetre is > 0 and <= maxTenths && paper.HeightTenthsOfMillimetre is > 0 and <= maxTenths;
	}

	/// <summary>
	/// Names a driver's paper size by its PWG name, turned to portrait.
	/// </summary>
	/// <param name="paper">The driver's paper.</param>
	/// <returns>
	/// The size, with the standard PWG name if it is a common size, or a <c>custom_</c> name built from its
	/// dimensions; and the driver's own name to show people.
	/// </returns>
	private static MediaSize ToMediaSize(WindowsPaperRecord paper)
	{
		double first = paper.WidthTenthsOfMillimetre / WindowsCapabilitiesMapper.TenthsPerMillimetre;
		double second = paper.HeightTenthsOfMillimetre / WindowsCapabilitiesMapper.TenthsPerMillimetre;
		double width = Math.Min(first, second);
		double height = Math.Max(first, second);

		string dimensions = string.Format(CultureInfo.InvariantCulture, "{0:0.##}x{1:0.##}mm", width, height);
		string name = StandardMediaSizes.FindName(width, height) ?? "custom_" + dimensions + "_" + dimensions;

		return new MediaSize
		{
			Name              = name,
			DisplayName       = paper.Name,
			WidthMillimeters  = width,
			HeightMillimeters = height
		};
	}

	/// <summary>
	/// Lists the driver's Print Capabilities features and parameters as vendor options (ADR 0032).
	/// </summary>
	/// <param name="record">The driver's capabilities, with its Print Capabilities document if it has one.</param>
	/// <param name="withDefaults">Whether to read each option's default from the default Print Ticket.</param>
	/// <returns>The vendor options; empty without Print Ticket support.</returns>
	/// <exception cref="XmlException">The Print Capabilities, or with <paramref name="withDefaults"/> the default
	/// ticket, aren't XML.</exception>
	internal static IReadOnlyList<VendorOption> ToVendorOptions(WindowsCapabilitiesRecord record, bool withDefaults)
	{
		ArgumentNullException.ThrowIfNull(record);

		return record.PrintCapabilities is null
			? Array.Empty<VendorOption>()
			: PrintCapabilitiesDocument.Parse(record.PrintCapabilities).ToVendorOptions(withDefaults ? record.DefaultPrintTicket : null);
	}
}
