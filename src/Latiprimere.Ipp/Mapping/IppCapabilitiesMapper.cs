using SharpIpp.Protocol.Models;

namespace Latiprimere.Ipp.Mapping;

/// <summary>
/// Maps IPP printer description attributes to <see cref="PrinterCapabilities"/>.
/// </summary>
/// <remarks>
/// Values with no Latiprimere equivalent are left out, such as the colour mode <c>highlight</c>, as are media names
/// that aren't self-describing.
/// </remarks>
internal static class IppCapabilitiesMapper
{
	/// <summary>
	/// Creates capabilities from a printer's attributes.
	/// </summary>
	/// <param name="attributes">
	/// The attributes, read with <see cref="IppRequestedAttributes.CapabilityAttributes"/>.
	/// </param>
	/// <returns>The capabilities.</returns>
	internal static PrinterCapabilities ToCapabilities(PrinterDescriptionAttributes attributes)
	{
		ArgumentNullException.ThrowIfNull(attributes);

		Media? defaultMedia = IppValueReader.ReadValue(attributes.MediaDefault);
		Sides? defaultSides = IppValueReader.ReadValue(attributes.SidesDefault);
		PrintColorMode? defaultColorMode = IppValueReader.ReadValue(attributes.PrintColorModeDefault);
		SharpIpp.Protocol.Models.Range? copies = IppValueReader.ReadValue(attributes.CopiesSupported);
		IReadOnlyCollection<IppOperation>? operations = IppValueReader.ReadReference(attributes.OperationsSupported);

		return new PrinterCapabilities
		{
			MediaSizes        = IppCapabilitiesMapper.ToMediaSizes(attributes),
			DefaultMediaSize  = defaultMedia is null ? null : PwgMediaNames.ToMediaSize(defaultMedia.Value.Value),
			DuplexModes       = IppCapabilitiesMapper.ToDuplexModes(attributes),
			DefaultDuplexMode = defaultSides is null ? null : IppCapabilitiesMapper.ToDuplexMode(defaultSides.Value),
			ColorModes        = IppCapabilitiesMapper.ToColorModes(attributes, defaultColorMode),
			DefaultColorMode  = defaultColorMode is null ? null : IppCapabilitiesMapper.ToDefaultColorMode(defaultColorMode.Value),
			MaxCopies         = copies?.Upper,
			Orientations      = IppCapabilitiesMapper.ToOrientations(attributes),
			InputTrays        = IppCapabilitiesMapper.ToInputTrays(attributes),
			CustomMediaSizes  = PwgMediaNames.ToSizeRanges((IppValueReader.ReadReference(attributes.MediaSupported) ?? []).Select(medium => medium.Value)),
			MediaTypes        = IppCapabilitiesMapper.ToKeywordRecords
			(
				(IppValueReader.ReadReference(attributes.MediaTypeSupported) ?? []).Select(type => type.Value),
				(id, name) => new MediaType { Id = id, Name = name }
			),
			OutputBins        = IppCapabilitiesMapper.ToKeywordRecords
			(
				(IppValueReader.ReadReference(attributes.OutputBinSupported) ?? []).Select(bin => bin.Value),
				(id, name) => new OutputBin { Id = id, Name = name }
			),
			PrintQualities    = (IppValueReader.ReadReference(attributes.PrintQualitySupported) ?? [])
									.Select(IppJobTemplateMapper.ToPrintQuality)
									.Distinct()
									.Order()
									.ToList(),
			DefaultPrintQuality = IppValueReader.ReadValue(attributes.PrintQualityDefault) is { } quality
									? IppJobTemplateMapper.ToPrintQuality(quality)
									: null,
			Finishings        = (IppValueReader.ReadReference(attributes.FinishingsSupported) ?? [])
									.Select(IppJobTemplateMapper.ToFinishing)
									.OfType<Finishing>()
									.Distinct()
									.Order()
									.ToList(),
			Resolutions       = IppCapabilitiesMapper.ToResolutions(attributes),
			DefaultResolution = IppValueReader.ReadValue(attributes.PrinterResolutionDefault) is { } resolution
									? IppCapabilitiesMapper.ToPrintResolution(resolution)
									: null,
			PagesPerSheet     = IppCapabilitiesMapper.ToPagesPerSheet(attributes),
			SupportsPageRanges = IppValueReader.ReadValue(attributes.PageRangesSupported),
			SupportsHoldingJobs = operations is null ? null : IppCapabilitiesMapper.CanHoldJobs(attributes, operations, needsHoldJob: true),
			SupportsJobPriority = IppCapabilitiesMapper.HasJobPriorities(attributes) ? true : operations is null ? null : false,
			SupportsRestartingJobs = operations is null ? null : IppCapabilitiesMapper.CanRestartJobs(operations)
		};
	}

	/// <summary>
	/// Reads <c>printer-resolution-supported</c>, in dots per inch, without repeats (ADR 0083).
	/// </summary>
	/// <param name="attributes">The attributes.</param>
	/// <returns>The resolutions, coarsest first.</returns>
	internal static List<PrintResolution> ToResolutions(PrinterDescriptionAttributes attributes)
	{
		return (IppValueReader.ReadReference(attributes.PrinterResolutionSupported) ?? [])
			.Select(IppCapabilitiesMapper.ToPrintResolution)
			.OfType<PrintResolution>()
			.Distinct()
			.OrderBy(resolution => Math.Max(resolution.Across, resolution.Down))
			.ThenBy(resolution => resolution.Across)
			.ToList();
	}

	/// <summary>
	/// Converts a printer's resolution to dots per inch, from dots per centimetre if need be, rounded to the nearest.
	/// </summary>
	/// <param name="resolution">The resolution, as the printer gives it.</param>
	/// <returns>The resolution, or <see langword="null"/> for one with no dots, or more than an <see langword="int"/>
	/// holds once converted.</returns>
	internal static PrintResolution? ToPrintResolution(Resolution resolution)
	{
		const double centimetresPerInch = 2.54;
		double scale = resolution.Units == ResolutionUnit.DotsPerCm ? centimetresPerInch : 1;
		double across = Math.Round(resolution.Width * scale, MidpointRounding.AwayFromZero);
		double down = Math.Round(resolution.Height * scale, MidpointRounding.AwayFromZero);

		return across is >= 1 and <= int.MaxValue && down is >= 1 and <= int.MaxValue
			? new PrintResolution((int)across, (int)down)
			: null;
	}

	/// <summary>
	/// Reads <c>number-up-supported</c>, a list of counts or a range, as the counts from 1 to
	/// <see cref="PrintOptions.MaximumPagesPerSheet"/> it holds (ADR 0083).
	/// </summary>
	/// <param name="attributes">The attributes.</param>
	/// <returns>The counts, in order.</returns>
	internal static List<int> ToPagesPerSheet(PrinterDescriptionAttributes attributes)
	{
		SharpIpp.Protocol.Models.Range[] ranges = IppValueReader.ReadReference(attributes.NumberUpSupported) ?? [];
		SortedSet<int> counts = new SortedSet<int>();

		foreach (SharpIpp.Protocol.Models.Range range in ranges)
		{
			int lower = Math.Max(1, range.Lower);
			int upper = Math.Min(PrintOptions.MaximumPagesPerSheet, range.Upper);

			for (int count = lower; count <= upper; count++)
			{
				counts.Add(count);
			}
		}

		return counts.ToList();
	}

	/// <summary>
	/// Tells whether a printer holds a job until Release-Job: it lists <c>indefinite</c> among its
	/// <c>job-hold-until-supported</c> values and Release-Job among its operations, and, for
	/// <see cref="PrinterCapabilities.SupportsHoldingJobs"/>, Hold-Job too (ADR 0077).
	/// </summary>
	/// <param name="attributes">The printer's attributes, with <c>job-hold-until-supported</c>.</param>
	/// <param name="operations">Its <c>operations-supported</c>.</param>
	/// <param name="needsHoldJob">Whether Hold-Job is needed too, as it isn't to hold a job when it's submitted.</param>
	/// <returns>Whether it does.</returns>
	internal static bool CanHoldJobs(PrinterDescriptionAttributes attributes, IReadOnlyCollection<IppOperation> operations, bool needsHoldJob)
	{
		JobHoldUntil[] holds = IppValueReader.ReadReference(attributes.JobHoldUntilSupported) ?? [];

		return holds.Any(hold => hold.Value == JobHoldUntil.Indefinite.Value)
			   && operations.Contains(IppOperation.ReleaseJob)
			   && (!needsHoldJob || operations.Contains(IppOperation.HoldJob));
	}

	/// <summary>
	/// Tells whether a printer orders jobs by priority: its <c>job-priority-supported</c>, the number of levels it has
	/// (RFC 8011 section 5.2.2.1), is more than one. A printer with one level gives every job the same priority, as
	/// <c>ippeveprinter</c> and many IPP Everywhere printers do, so it doesn't order them.
	/// </summary>
	/// <param name="attributes">The printer's attributes, with <c>job-priority-supported</c>.</param>
	/// <returns>Whether it does.</returns>
	internal static bool HasJobPriorities(PrinterDescriptionAttributes attributes)
	{
		return IppValueReader.ReadValue(attributes.JobPrioritySupported) is > 1;
	}

	/// <summary>
	/// Tells whether a printer lists Restart-Job, which RFC 8011 deprecates (ADR 0077).
	/// </summary>
	/// <param name="operations">Its <c>operations-supported</c>.</param>
	/// <returns>Whether it does.</returns>
	private static bool CanRestartJobs(IReadOnlyCollection<IppOperation> operations)
	{
#pragma warning disable CS0618 // Restart-Job is deprecated by RFC 8011, but CUPS supports it (ADR 0077)
		return operations.Contains(IppOperation.RestartJob);
#pragma warning restore CS0618
	}

	/// <summary>
	/// Makes records of keywords a printer lists, with names to show people, skipping blanks and repeats.
	/// </summary>
	/// <typeparam name="T">The record.</typeparam>
	/// <param name="keywords">The keywords.</param>
	/// <param name="create">Makes a record from a keyword and its name.</param>
	/// <returns>The records.</returns>
	private static List<T> ToKeywordRecords<T>(IEnumerable<string> keywords, Func<string, string, T> create)
	{
		return keywords
			.Where(keyword => !string.IsNullOrWhiteSpace(keyword))
			.Distinct(StringComparer.Ordinal)
			.Select(keyword => create(keyword, IppKeywords.Describe(keyword)))
			.ToList();
	}

	/// <summary>
	/// Reads <c>media-supported</c>.
	/// </summary>
	/// <param name="attributes">The attributes.</param>
	/// <returns>The sizes, without duplicates.</returns>
	internal static List<MediaSize> ToMediaSizes(PrinterDescriptionAttributes attributes)
	{
		Media[] media = IppValueReader.ReadReference(attributes.MediaSupported) ?? [];

		return media
			.Select(medium => PwgMediaNames.ToMediaSize(medium.Value))
			.OfType<MediaSize>()
			.DistinctBy(size => size.Name, StringComparer.Ordinal)
			.ToList();
	}

	/// <summary>
	/// Reads <c>sides-supported</c>.
	/// </summary>
	/// <param name="attributes">The attributes.</param>
	/// <returns>The duplex modes.</returns>
	private static List<DuplexMode> ToDuplexModes(PrinterDescriptionAttributes attributes)
	{
		Sides[] sides = IppValueReader.ReadReference(attributes.SidesSupported) ?? [];

		return sides
			.Select(IppCapabilitiesMapper.ToDuplexMode)
			.OfType<DuplexMode>()
			.Distinct()
			.ToList();
	}

	/// <summary>
	/// Maps a <c>sides</c> keyword.
	/// </summary>
	/// <param name="sides">The keyword.</param>
	/// <returns>The duplex mode, or <see langword="null"/> for an unknown keyword.</returns>
	private static DuplexMode? ToDuplexMode(Sides sides)
	{
		return sides.Value switch
		{
			"one-sided" => DuplexMode.OneSided,
			"two-sided-long-edge" => DuplexMode.LongEdge,
			"two-sided-short-edge" => DuplexMode.ShortEdge,
			_ => null,
		};
	}

	/// <summary>
	/// Reads <c>print-color-mode-supported</c>, falling back to <c>color-supported</c> and then the default for
	/// printers and queues that don't report it.
	/// </summary>
	/// <param name="attributes">The attributes.</param>
	/// <param name="defaultColorMode">The <c>print-color-mode-default</c> value, if reported.</param>
	/// <returns>The colour modes, monochrome first.</returns>
	private static List<ColorMode> ToColorModes
	(
		PrinterDescriptionAttributes attributes,
		PrintColorMode?              defaultColorMode
	)
	{
		PrintColorMode[]? supported = IppValueReader.ReadReference(attributes.PrintColorModeSupported);
		IEnumerable<ColorMode?> modes;

		if (supported is not null)
		{
			modes = supported.SelectMany(IppCapabilitiesMapper.ToColorModes);
		}
		else if (IppValueReader.ReadValue(attributes.ColorSupported) is bool isColor)
		{
			modes = isColor
				? new ColorMode?[] { ColorMode.Monochrome, ColorMode.Color }
				: new ColorMode?[] { ColorMode.Monochrome };
		}
		else
		{
			modes = defaultColorMode is null
				? Array.Empty<ColorMode?>()
				: IppCapabilitiesMapper.ToColorModes(defaultColorMode.Value);
		}

		return modes
			.OfType<ColorMode>()
			.Distinct()
			.Order()
			.ToList();
	}

	/// <summary>
	/// Maps a <c>print-color-mode</c> keyword the printer lists to the modes it gives. <c>bi-level</c> gives
	/// <see cref="ColorMode.Monochrome"/> as well as <see cref="ColorMode.BiLevel"/>, as monochrome is sent to such a
	/// printer as <c>bi-level</c>; the monochrome variants give <see cref="ColorMode.Monochrome"/>.
	/// </summary>
	/// <param name="colorMode">The keyword.</param>
	/// <returns>The colour modes, or none for one with no equivalent, such as <c>highlight</c>.</returns>
	private static ColorMode?[] ToColorModes(PrintColorMode colorMode)
	{
		return colorMode.Value switch
		{
			"bi-level" or "process-bi-level" => [ColorMode.Monochrome, ColorMode.BiLevel],
			_ => [IppCapabilitiesMapper.ToDefaultColorMode(colorMode)],
		};
	}

	/// <summary>
	/// Maps a <c>print-color-mode</c> keyword to the one mode it means, as a printer's default does.
	/// </summary>
	/// <param name="colorMode">The keyword.</param>
	/// <returns>The colour mode, or <see langword="null"/> for one with no equivalent, such as <c>highlight</c>.</returns>
	private static ColorMode? ToDefaultColorMode(PrintColorMode colorMode)
	{
		return colorMode.Value switch
		{
			"color" => ColorMode.Color,
			"auto" => ColorMode.Auto,
			"bi-level" or "process-bi-level" => ColorMode.BiLevel,
			"monochrome" or "process-monochrome" or "auto-monochrome" => ColorMode.Monochrome,
			_ => null,
		};
	}

	/// <summary>
	/// Reads <c>orientation-requested-supported</c>.
	/// </summary>
	/// <param name="attributes">The attributes.</param>
	/// <returns>The orientations, where supported, in the printer's order.</returns>
	private static List<PageOrientation> ToOrientations(PrinterDescriptionAttributes attributes)
	{
		Orientation[] orientations = IppValueReader.ReadReference(attributes.OrientationRequestedSupported) ?? [];

		return orientations
			.Select(orientation => orientation switch
			{
				Orientation.Portrait => PageOrientation.Portrait,
				Orientation.Landscape => PageOrientation.Landscape,
				Orientation.ReverseLandscape => PageOrientation.ReverseLandscape,
				Orientation.ReversePortrait => PageOrientation.ReversePortrait,
				_ => (PageOrientation?)null,
			})
			.OfType<PageOrientation>()
			.Distinct()
			.ToList();
	}

	/// <summary>
	/// Reads <c>media-source-supported</c>.
	/// </summary>
	/// <param name="attributes">The attributes.</param>
	/// <returns>The trays, identified by keyword and named from it ("by-pass-tray" becomes "By pass tray").</returns>
	private static List<InputTray> ToInputTrays(PrinterDescriptionAttributes attributes)
	{
		MediaSource[] sources = IppValueReader.ReadReference(attributes.MediaSourceSupported) ?? [];

		return sources
			.Select(source => source.Value)
			.Where(keyword => !string.IsNullOrWhiteSpace(keyword))
			.Distinct(StringComparer.Ordinal)
			.Select(keyword => new InputTray
			{
				Id   = keyword,
				Name = IppKeywords.Describe(keyword)
			})
			.ToList();
	}
}
