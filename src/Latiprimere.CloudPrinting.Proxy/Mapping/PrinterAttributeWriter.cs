using System.Globalization;
using Latiprimere.Ipp.Mapping;
using Latiprimere.Ipp.Raw;
using SharpIpp.Protocol.Models;
using IppRange = SharpIpp.Protocol.Models.Range;
using IppPrinterState = SharpIpp.Protocol.Models.PrinterState;

namespace Latiprimere.CloudPrinting.Proxy.Mapping;

/// <summary>
/// Describes a printer of the office to the cloud end, as IPP does: what it is, what it can do, and how it is. What
/// would tell how the office's network is made is left out: the printer's ID and address, and messages of Latiprimere's
/// own that name them.
/// </summary>
internal static class PrinterAttributeWriter
{
	private const int DefaultMaxCopies = 999;            // For a printer that doesn't say how many copies it makes
	private const int MaxText = 127;                     // IPP's limit for a printer's name and place

	private static readonly string[] Margins = ["media-top-margin", "media-bottom-margin", "media-left-margin", "media-right-margin"];

	// The job's settings that a printer takes if it lists values for them
	private static readonly string[] PaperSettings = ["media-source", "media-type", "media-tracking"];
	private static readonly string[] PageSettings = ["sides", "orientation-requested", "number-up"];
	private static readonly string[] ColorSettings = ["print-color-mode", "print-quality", "printer-resolution", "print-content-optimize"];
	private static readonly string[] Scalings = ["auto", "auto-fit", "fit", "fill", "none"];
	private static readonly string[] SheetSettings = ["output-bin", "job-sheets"];

	/// <summary>
	/// Describes a printer and what it can do.
	/// </summary>
	/// <param name="printer">The printer.</param>
	/// <param name="capabilities">What it can do.</param>
	/// <param name="cloudName">Its name in the cloud.</param>
	/// <param name="deviceId">Its identifier as a device, a UUID as a URN.</param>
	/// <returns>The attributes.</returns>
	internal static IppAttributeSet Describe(IPrinter printer, PrinterCapabilities capabilities, string cloudName, string deviceId)
	{
		PrintOptionKinds applied = printer.AppliedOptions;
		IppAttributeSet set = new IppAttributeSet();
		List<string> settings = ["job-name"];  // The job's settings it takes

		PrinterAttributeWriter.AddIdentity(set, printer.Info, cloudName, deviceId);
		PrinterAttributeWriter.AddFormats(set, capabilities);
		PrinterAttributeWriter.AddPaper(set, settings, capabilities, applied);
		PrinterAttributeWriter.AddSizes(set, capabilities);
		PrinterAttributeWriter.AddMargins(set, capabilities);
		PrinterAttributeWriter.AddPages(set, settings, capabilities, applied);
		PrinterAttributeWriter.AddColor(set, settings, capabilities);
		PrinterAttributeWriter.AddFinishing(set, settings, capabilities);
		PrinterAttributeWriter.AddLabel(set, settings, capabilities);
		PrinterAttributeWriter.AddVendorOptions(set, settings, capabilities);

		foreach (string setting in settings.Distinct(StringComparer.Ordinal))
		{
			set.Add(Tag.Keyword, "job-creation-attributes-supported", setting);
		}

		return set;
	}

	/// <summary>
	/// Describes how a printer is.
	/// </summary>
	/// <param name="status">Its status, or <see langword="null"/> if it can't be reached.</param>
	/// <param name="unreachableMessage">What to say if it can't.</param>
	/// <returns>The attributes.</returns>
	internal static IppAttributeSet DescribeStatus(PrinterStatus? status, string unreachableMessage)
	{
		IppAttributeSet set = new IppAttributeSet();

		if (status is null or { State: PrinterState.Unknown })
		{
			return set
				.Add(Tag.Enum, "printer-state", (int)IppPrinterState.Stopped)
				.Add(Tag.Keyword, "printer-state-reasons", "offline-report")
				.Add(Tag.TextWithoutLanguage, "printer-state-message", unreachableMessage);
		}

		IppPrinterState state = status.State switch
		{
			PrinterState.Processing => IppPrinterState.Processing,
			PrinterState.Stopped    => IppPrinterState.Stopped,
			_                       => IppPrinterState.Idle
		};

		set.Add(Tag.Enum, "printer-state", (int)state);
		IReadOnlyList<string> reasons = status.StateReasons.Where(PrinterAttributeWriter.IsKeyword).DefaultIfEmpty("none").ToList();

		foreach (string reason in reasons)
		{
			set.Add(Tag.Keyword, "printer-state-reasons", reason);
		}

		// Always given, so one said before doesn't stay
		set.Add(Tag.TextWithoutLanguage, "printer-state-message", IppText.Clean(status.StateMessage, 1023) ?? string.Empty);
		PrinterAttributeWriter.AddSupplies(set, status.Supplies);

		return set;
	}

	/// <summary>
	/// Adds what the printer is.
	/// </summary>
	/// <param name="set">The attributes.</param>
	/// <param name="info">The printer.</param>
	/// <param name="cloudName">Its name in the cloud.</param>
	/// <param name="deviceId">Its identifier as a device.</param>
	private static void AddIdentity(IppAttributeSet set, PrinterInfo info, string cloudName, string deviceId)
	{
		// A network printer that doesn't say what it is called is named by its address, which stays in the office
		string name = new[] { info.Description, info.Name }.FirstOrDefault(text => !string.IsNullOrWhiteSpace(text) && !text.Contains("://", StringComparison.Ordinal)) ?? cloudName;

		set.Add(Tag.TextWithoutLanguage, "printer-info", IppText.Clean(name, PrinterAttributeWriter.MaxText) ?? cloudName);
		set.Add(Tag.Uri, "printer-uuid", deviceId);

		if (IppText.Clean(info.Location, PrinterAttributeWriter.MaxText) is { } location)
		{
			set.Add(Tag.TextWithoutLanguage, "printer-location", location);
		}

		if (IppText.Clean(info.MakeAndModel, PrinterAttributeWriter.MaxText) is { } model)
		{
			set.Add(Tag.TextWithoutLanguage, "printer-make-and-model", model);
		}
	}

	/// <summary>
	/// Adds the kinds of document the printer takes.
	/// </summary>
	/// <param name="set">The attributes.</param>
	/// <param name="capabilities">What the printer can do.</param>
	private static void AddFormats(IppAttributeSet set, PrinterCapabilities capabilities)
	{
		foreach (DocumentFormat format in capabilities.DocumentFormats)
		{
			if (DocumentFormats.ToMimeType(format) is { } type)
			{
				set.Add(Tag.MimeMediaType, "document-format-supported", type);
			}
		}

		if (set.GetTexts("document-format-supported") is [string first, ..])
		{
			set.Add(Tag.MimeMediaType, "document-format-default", first);
		}
	}

	/// <summary>
	/// Adds the paper the printer takes, and where from.
	/// </summary>
	/// <param name="set">The attributes.</param>
	/// <param name="settings">The job's settings it takes, to add to.</param>
	/// <param name="capabilities">What the printer can do.</param>
	/// <param name="applied">The settings it applies.</param>
	private static void AddPaper(IppAttributeSet set, List<string> settings, PrinterCapabilities capabilities, PrintOptionKinds applied)
	{
		foreach (MediaSize size in capabilities.MediaSizes)
		{
			set.Add(PrinterAttributeWriter.IsKeyword(size.Name) ? Tag.Keyword : Tag.NameWithoutLanguage, "media-supported", size.Name);
		}

		foreach (MediaSizeRange range in capabilities.CustomMediaSizes)
		{
			string kind = range.IsRoll ? "roll" : "custom";
			set.Add(Tag.Keyword, "media-supported", string.Create(CultureInfo.InvariantCulture, $"{kind}_min_{range.MinWidthMillimeters:0.##}x{range.MinHeightMillimeters:0.##}mm"));
			set.Add(Tag.Keyword, "media-supported", string.Create(CultureInfo.InvariantCulture, $"{kind}_max_{range.MaxWidthMillimeters:0.##}x{range.MaxHeightMillimeters:0.##}mm"));
		}

		if (capabilities.DefaultMediaSize is { } usual)
		{
			set.Add(Tag.Keyword, "media-default", usual.Name);
		}

		PrinterAttributeWriter.AddChoices(set, "media-source-supported", capabilities.InputTrays, tray => (tray.Id, tray.Name));

		PrinterAttributeWriter.AddChoices(set, "media-type-supported", capabilities.MediaTypes, type => (type.Id, type.Name));

		foreach (MediaTracking tracking in capabilities.MediaTrackings)
		{
			if (IppLabelSettings.ToKeyword(tracking) is { } keyword)
			{
				set.Add(Tag.Keyword, "media-tracking-supported", keyword);
			}
		}

		if (!applied.HasFlag(PrintOptionKinds.MediaSize))
		{
			return;
		}

		settings.AddRange(["media", "media-col"]);
		set.Add(Tag.Keyword, "media-col-supported", "media-size");

		foreach (string member in PrinterAttributeWriter.PaperSettings.Where(member => set.Has(member + "-supported")))
		{
			set.Add(Tag.Keyword, "media-col-supported", member);
		}

		foreach (string margin in PrinterAttributeWriter.Margins)
		{
			set.Add(Tag.Keyword, "media-col-supported", margin);
		}
	}

	/// <summary>
	/// Adds the paper sizes as measurements, which IPP 2.0's clients read rather than the names.
	/// </summary>
	/// <param name="set">The attributes to add them to.</param>
	/// <param name="capabilities">What the printer can do.</param>
	private static void AddSizes(IppAttributeSet set, PrinterCapabilities capabilities)
	{
		foreach (MediaSize size in capabilities.MediaSizes)
		{
			set.Add("media-size-supported", PrinterAttributeWriter.Measure(size));
		}

		foreach (MediaSizeRange range in capabilities.CustomMediaSizes)
		{
			set.Add
			(
				"media-size-supported",
				new IppAttributeSet()
					.Add("x-dimension", new IppRange((int)Units.ToHundredths(range.MinWidthMillimeters), (int)Units.ToHundredths(range.MaxWidthMillimeters)))
					.Add("y-dimension", new IppRange((int)Units.ToHundredths(range.MinHeightMillimeters), (int)Units.ToHundredths(range.MaxHeightMillimeters)))
			);
		}

		if (capabilities.DefaultMediaSize is { } usual)
		{
			set.Add("media-col-default", new IppAttributeSet().Add("media-size", PrinterAttributeWriter.Measure(usual)));
		}
	}

	/// <summary>
	/// Describes a paper size by its measurements.
	/// </summary>
	/// <param name="size">The size.</param>
	/// <returns>Its width and height.</returns>
	private static IppAttributeSet Measure(MediaSize size)
	{
		return new IppAttributeSet()
			.Add(Tag.Integer, "x-dimension", (int)Units.ToHundredths(size.WidthMillimeters))
			.Add(Tag.Integer, "y-dimension", (int)Units.ToHundredths(size.HeightMillimeters));
	}

	/// <summary>
	/// Adds where on each paper the printer can print.
	/// </summary>
	/// <param name="set">The attributes.</param>
	/// <param name="capabilities">What the printer can do.</param>
	private static void AddMargins(IppAttributeSet set, PrinterCapabilities capabilities)
	{
		HashSet<(string Name, int Margin)> listed = [];

		foreach (PrintableArea area in capabilities.PrintableAreas)
		{
			int[] margins = new[] { area.Margins.TopMillimeters, area.Margins.BottomMillimeters, area.Margins.LeftMillimeters, area.Margins.RightMillimeters }
				.Select(margin => (int)Units.ToHundredths(margin))
				.ToArray();

			foreach (int[] entry in area.CanPrintBorderless && margins.Any(margin => margin > 0) ? new[] { margins, new int[4] } : [margins])
			{
				IppAttributeSet paper = new IppAttributeSet().Add("media-size", PrinterAttributeWriter.Measure(area.Size));

				foreach ((string name, int margin) in PrinterAttributeWriter.Margins.Zip(entry))
				{
					paper.Add(Tag.Integer, name, margin);

					if (listed.Add((name, margin)))
					{
						set.Add(Tag.Integer, name + "-supported", margin);
					}
				}

				set.Add("media-col-database", paper);
			}
		}
	}

	/// <summary>
	/// Adds how the printer lays pages out and copies them.
	/// </summary>
	/// <param name="set">The attributes.</param>
	/// <param name="settings">The job's settings it takes, to add to.</param>
	/// <param name="capabilities">What the printer can do.</param>
	/// <param name="applied">The settings it applies.</param>
	private static void AddPages(IppAttributeSet set, List<string> settings, PrinterCapabilities capabilities, PrintOptionKinds applied)
	{
		if (applied.HasFlag(PrintOptionKinds.Copies))
		{
			set.Add("copies-supported", new IppRange(1, Math.Max(1, capabilities.MaxCopies ?? PrinterAttributeWriter.DefaultMaxCopies)));
			set.Add(Tag.Integer, "copies-default", 1);
			settings.Add("copies");
		}

		foreach (DuplexMode mode in capabilities.DuplexModes)
		{
			if (IppJobTemplateMapper.ToSides(mode) is { } sides)
			{
				set.Add(Tag.Keyword, "sides-supported", sides.Value);
			}
		}

		if (capabilities.DefaultDuplexMode is { } usual && IppJobTemplateMapper.ToSides(usual) is { } usualSides)
		{
			set.Add(Tag.Keyword, "sides-default", usualSides.Value);
		}

		foreach (PageOrientation orientation in capabilities.Orientations)
		{
			if (IppJobTemplateMapper.ToOrientation(orientation) is { } turned)
			{
				set.Add(Tag.Enum, "orientation-requested-supported", (int)turned);
			}
		}

		foreach (int count in capabilities.PagesPerSheet)
		{
			set.Add(Tag.Integer, "number-up-supported", count);
		}

		if (capabilities.SupportsPageRanges is bool ranges)
		{
			set.Add("page-ranges-supported", ranges);

			if (ranges)
			{
				settings.Add("page-ranges");
			}
		}

		if (applied.HasFlag(PrintOptionKinds.Collate))
		{
			set.Add(Tag.Keyword, "multiple-document-handling-supported", "separate-documents-collated-copies");
			set.Add(Tag.Keyword, "multiple-document-handling-supported", "separate-documents-uncollated-copies");
			settings.Add("multiple-document-handling");
		}

		if (applied.HasFlag(PrintOptionKinds.Scaling))
		{
			foreach (string scaling in PrinterAttributeWriter.Scalings)
			{
				set.Add(Tag.Keyword, "print-scaling-supported", scaling);
			}

			set.Add(Tag.Keyword, "print-scaling-default", "auto");
			settings.Add("print-scaling");
		}

		if (capabilities.SupportsBooklet == true)
		{
			set.Add(Tag.Keyword, "imposition-template-supported", "none");
			set.Add(Tag.Keyword, "imposition-template-supported", "booklet");
			settings.Add("imposition-template");
		}

		settings.AddRange(PrinterAttributeWriter.PageSettings.Where(name => set.Has(name + "-supported")));
	}

	/// <summary>
	/// Adds the colours and qualities the printer prints.
	/// </summary>
	/// <param name="set">The attributes.</param>
	/// <param name="settings">The job's settings it takes, to add to.</param>
	/// <param name="capabilities">What the printer can do.</param>
	private static void AddColor(IppAttributeSet set, List<string> settings, PrinterCapabilities capabilities)
	{
		foreach (ColorMode mode in capabilities.ColorModes)
		{
			if (IppJobTemplateMapper.ToPrintColorMode(mode, supported: null) is { } color)
			{
				set.Add(Tag.Keyword, "print-color-mode-supported", color.Value);
			}
		}

		if (capabilities.DefaultColorMode is { } usual && IppJobTemplateMapper.ToPrintColorMode(usual, supported: null) is { } usualColor)
		{
			set.Add(Tag.Keyword, "print-color-mode-default", usualColor.Value);
		}

		if (capabilities.ColorModes.Count > 0)
		{
			set.Add("color-supported", capabilities.ColorModes.Contains(ColorMode.Color));
		}

		foreach (PrintQuality quality in capabilities.PrintQualities)
		{
			if (IppJobTemplateMapper.ToPrintQuality(quality) is { } value)
			{
				set.Add(Tag.Enum, "print-quality-supported", (int)value);
			}
		}

		if (capabilities.DefaultPrintQuality is { } usualQuality && IppJobTemplateMapper.ToPrintQuality(usualQuality) is { } usualValue)
		{
			set.Add(Tag.Enum, "print-quality-default", (int)usualValue);
		}

		foreach (PrintResolution resolution in capabilities.Resolutions)
		{
			set.Add("printer-resolution-supported", new Resolution(resolution.Across, resolution.Down, ResolutionUnit.DotsPerInch));
		}

		if (capabilities.DefaultResolution is { } usualResolution)
		{
			set.Add("printer-resolution-default", new Resolution(usualResolution.Across, usualResolution.Down, ResolutionUnit.DotsPerInch));
		}

		foreach (ContentOptimization optimization in capabilities.ContentOptimizations)
		{
			if (IppOfficeSettings.ToKeywords(optimization) is [string keyword, ..])
			{
				set.Add(Tag.Keyword, "print-content-optimize-supported", keyword);
			}
		}

		settings.AddRange(PrinterAttributeWriter.ColorSettings.Where(name => set.Has(name + "-supported")));
	}

	/// <summary>
	/// Adds what the printer does with printed sheets.
	/// </summary>
	/// <param name="set">The attributes.</param>
	/// <param name="settings">The job's settings it takes, to add to.</param>
	/// <param name="capabilities">What the printer can do.</param>
	private static void AddFinishing(IppAttributeSet set, List<string> settings, PrinterCapabilities capabilities)
	{
		// Its vendor option lists more than PrintOptions has, so it is preferred
		if (capabilities.Finishings.Count > 0 && !capabilities.VendorOptions.Any(option => option.Key == IppVendorAttributeMapper.IppPrefix + "finishings"))
		{
			set.Add(Tag.Enum, "finishings-supported", 3);
			set.Add(Tag.Enum, "finishings-default", 3);

			foreach (Finishing finishing in capabilities.Finishings)
			{
				set.Add(Tag.Enum, "finishings-supported", (int)IppJobTemplateMapper.ToFinishings(finishing));
			}

			settings.Add("finishings");
		}

		PrinterAttributeWriter.AddChoices(set, "output-bin-supported", capabilities.OutputBins, bin => (bin.Id, bin.Name));

		foreach (BannerPages banner in capabilities.BannerPages)
		{
			if (BannerSheets.ToKeyword(banner) is { } keyword)
			{
				set.Add(Tag.Keyword, "job-sheets-supported", keyword);
			}
		}

		settings.AddRange(PrinterAttributeWriter.SheetSettings.Where(name => set.Has(name + "-supported")));
	}

	/// <summary>
	/// Adds a label printer's own settings.
	/// </summary>
	/// <param name="set">The attributes.</param>
	/// <param name="settings">The job's settings it takes, to add to.</param>
	/// <param name="capabilities">What the printer can do.</param>
	private static void AddLabel(IppAttributeSet set, List<string> settings, PrinterCapabilities capabilities)
	{
		if (capabilities.DarknessLevels is int levels)
		{
			set.Add(Tag.Integer, IppLabelSettings.PrintDarknessSupported, levels);
			settings.Add(IppLabelSettings.PrintDarkness);
		}

		foreach (PrintSpeedRange speed in capabilities.PrintSpeeds)
		{
			set.Add(IppLabelSettings.PrintSpeedSupported, new IppRange((int)Units.ToHundredths(speed.MinMillimetersPerSecond), (int)Units.ToHundredths(speed.MaxMillimetersPerSecond)));
		}

		if (capabilities.PrintSpeeds.Count > 0)
		{
			settings.Add(IppLabelSettings.PrintSpeed);
		}
	}

	/// <summary>
	/// Adds the printer's IPP settings that Latiprimere has no setting of its own for. Those of other print systems have
	/// no meaning in the cloud.
	/// </summary>
	/// <param name="set">The attributes.</param>
	/// <param name="settings">The job's settings it takes, to add to.</param>
	/// <param name="capabilities">What the printer can do.</param>
	private static void AddVendorOptions(IppAttributeSet set, List<string> settings, PrinterCapabilities capabilities)
	{
		foreach (VendorOption option in capabilities.VendorOptions.Where(option => option.Key.StartsWith(IppVendorAttributeMapper.IppPrefix, StringComparison.Ordinal)))
		{
			string name = option.Key[IppVendorAttributeMapper.IppPrefix.Length..];

			// Added already, or one that the cloud end or the outbox refuses
			if (set.Has(name + "-supported") || JobTicketReader.IsRefused(name))
			{
				continue;
			}

			if (option is { Kind: VendorOptionKind.Number, MinValue: long min, MaxValue: long max } && min >= int.MinValue && max <= int.MaxValue && min <= max)
			{
				set.Add(name + "-supported", new IppRange((int)min, (int)max));
			}

			foreach (VendorOptionChoice choice in option.Choices)
			{
				foreach (IppAttribute value in IppVendorAttributeMapper.ToValues(option.Key, name, choice.Value))
				{
					set.Add(name + "-supported", value);
				}
			}

			if (!set.Has(name + "-supported"))
			{
				continue;
			}

			settings.Add(name);

			if (!string.IsNullOrEmpty(option.DefaultValue))
			{
				foreach (IppAttribute value in IppVendorAttributeMapper.ToValues(option.Key, name, option.DefaultValue))
				{
					set.Add(name + "-default", value);
				}
			}
		}
	}

	/// <summary>
	/// Adds how full the printer's supplies are.
	/// </summary>
	/// <param name="set">The attributes.</param>
	/// <param name="supplies">The supplies.</param>
	private static void AddSupplies(IppAttributeSet set, IReadOnlyList<PrinterSupply> supplies)
	{
		foreach (PrinterSupply supply in supplies)
		{
			set.Add(Tag.NameWithoutLanguage, IppPrinterSupplyMapper.MarkerNames, IppText.Clean(supply.Name, 255) ?? "supply");
			set.Add(Tag.Keyword, IppPrinterSupplyMapper.MarkerTypes, PrinterAttributeWriter.IsKeyword(supply.Type) ? supply.Type : "other");
			set.Add(Tag.NameWithoutLanguage, IppPrinterSupplyMapper.MarkerColors, supply.Colors.Count > 0 ? string.Concat(supply.Colors) : "none");
			set.Add(Tag.Integer, IppPrinterSupplyMapper.MarkerLevels, supply.Level ?? -2);
		}
	}

	/// <summary>
	/// Adds the printer's own choices, such as its trays.
	/// </summary>
	/// <typeparam name="T">What is chosen.</typeparam>
	/// <param name="set">The attributes.</param>
	/// <param name="name">The attribute's name.</param>
	/// <param name="choices">The choices.</param>
	/// <param name="read">Gets a choice's identifier and name.</param>
	private static void AddChoices<T>(IppAttributeSet set, string name, IReadOnlyList<T> choices, Func<T, (string Id, string Name)> read)
	{
		foreach ((string keyword, T _) in PrinterChoices.Name(choices, read))
		{
			set.Add(Tag.Keyword, name, keyword);
		}
	}

	/// <summary>
	/// Tells whether text is a keyword, as IPP has them.
	/// </summary>
	/// <param name="text">The text.</param>
	/// <returns>Whether it is.</returns>
	private static bool IsKeyword(string text)
	{
		return text.Length is > 0 and <= 255 && text.All(character => char.IsAsciiLetterOrDigit(character) || character is '-' or '_' or '.');
	}
}
