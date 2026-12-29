using System.Globalization;
using Latiprimere.CloudPrinting.Proxy.Connections;
using Latiprimere.CloudPrinting.Proxy.Resources;
using Latiprimere.Ipp.Mapping;
using Latiprimere.Ipp.Raw;
using SharpIpp.Protocol.Models;
using IppRange = SharpIpp.Protocol.Models.Range;

namespace Latiprimere.CloudPrinting.Proxy.Mapping;

/// <summary>
/// Reads how a job is to be printed from what the cloud end says of it. A setting that can't be applied refuses the
/// job, rather than printing it otherwise than was asked. Nothing the cloud end says can name a file, an address or
/// another printer here.
/// </summary>
internal static class JobTicketReader
{
	private const int MaxCopies = 9999;          // The most copies, for a printer that doesn't say
	private const int MaxNameBytes = 255;        // The most of a setting's name to show
	private const int MaxPageRanges = 1000;      // More than anyone asks for
	private const double SizeTolerance = 0.5;    // How far a size or margin can be from one the printer lists, in millimetres

	// Say what the job is, not how to print it
	private static readonly HashSet<string> Descriptive = new HashSet<string>(StringComparer.Ordinal)
	{
		"compression",
		"compression-supplied",
		"date-time-at-completed",
		"date-time-at-creation",
		"date-time-at-processing",
		"document-charset",
		"document-charset-supplied",
		"document-format",
		"document-format-detected",
		"document-format-supplied",
		"document-name",
		"document-name-supplied",
		"document-natural-language",
		"errors-count",
		"ipp-attribute-fidelity",
		"job-detailed-status-messages",
		"job-document-access-errors",
		"job-id",
		"job-impressions",
		"job-impressions-completed",
		"job-k-octets",
		"job-k-octets-processed",
		"job-mandatory-attributes",
		"job-media-sheets",
		"job-media-sheets-completed",
		"job-message-from-operator",
		"job-more-info",
		"job-name",
		"job-originating-user-name",
		"job-originating-user-uri",
		"job-pages",
		"job-pages-completed",
		"job-printer-up-time",
		"job-printer-uri",
		"job-priority",
		"job-state",
		"job-state-message",
		"job-state-reasons",
		"job-uri",
		"job-uuid",
		"number-of-documents",
		"number-of-intervening-jobs",
		"original-requesting-user-name",
		"output-device-assigned",
		"output-device-uuid-assigned",
		"time-at-completed",
		"time-at-creation",
		"time-at-processing",
		"warnings-count",
	};

	// Secrets the outbox doesn't keep, and holding, which the cloud end does before the job comes here
	private static readonly string[] RefusedPrefixes = ["job-password", "job-account", "job-hold", "job-delay", "document-password"];

	/// <summary>
	/// Tells whether a setting isn't taken from the cloud, whatever the printer can do.
	/// </summary>
	/// <param name="name">The attribute's name.</param>
	/// <returns>Whether it is refused.</returns>
	internal static bool IsRefused(string name)
	{
		return JobTicketReader.RefusedPrefixes.Any(prefix => name.StartsWith(prefix, StringComparison.Ordinal));
	}

	/// <summary>
	/// Reads how a job is to be printed.
	/// </summary>
	/// <param name="job">The job's attributes.</param>
	/// <param name="capabilities">What the printer can do, or <see langword="null"/> if that isn't known.</param>
	/// <returns>The settings.</returns>
	/// <exception cref="DocumentRefusedException">A setting can't be applied.</exception>
	internal static PrintOptions Read(IppAttributeSet job, PrinterCapabilities? capabilities)
	{
		PrintOptions options = new PrintOptions { JobName = IppText.Clean(job.GetText("job-name"), PrintOptions.MaximumJobTextLength) };

		foreach (string name in job.Names.Where(name => !JobTicketReader.Descriptive.Contains(name)))
		{
			// A hold that isn't one says nothing
			if ((name, job.GetText(name)) is ("job-hold-until", "no-hold") or ("job-delay-output-until", "no-delay-output"))
			{
				continue;
			}

			PrintOptions? applied;

			try
			{
				applied = JobTicketReader.IsRefused(name) ? null : JobTicketReader.Apply(options, name, job, capabilities);
			}
			catch (Exception exception) when (exception is ArgumentException or FormatException or OverflowException)
			{
				throw new DocumentRefusedException(JobTicketReader.ExplainRefusal(name), exception);
			}

			options = applied ?? throw new DocumentRefusedException(JobTicketReader.ExplainRefusal(name));
		}

		return options;
	}

	/// <summary>
	/// Says that a setting can't be applied. The name is the cloud end's, and is logged.
	/// </summary>
	/// <param name="name">The setting.</param>
	/// <returns>The explanation.</returns>
	private static string ExplainRefusal(string name)
	{
		return ExceptionMessages.FormatSettingNotApplied(IppText.Clean(name, JobTicketReader.MaxNameBytes));
	}

	/// <summary>
	/// Applies one setting.
	/// </summary>
	/// <param name="options">The settings so far.</param>
	/// <param name="name">The attribute's name.</param>
	/// <param name="job">The job's attributes.</param>
	/// <param name="capabilities">What the printer can do, or <see langword="null"/>.</param>
	/// <returns>The settings with it, or <see langword="null"/> if it can't be applied.</returns>
	private static PrintOptions? Apply(PrintOptions options, string name, IppAttributeSet job, PrinterCapabilities? capabilities)
	{
		string? text = job.GetText(name);
		int? number = job.GetInteger(name);

		return name switch
		{
			"copies" => number is int copies && copies >= 1 && copies <= (capabilities?.MaxCopies ?? JobTicketReader.MaxCopies) ? options with { Copies = copies } : null,
			"sides" => JobTicketReader.ReadSides(text) is { } duplex ? options with { Duplex = duplex } : null,
			"orientation-requested" => JobTicketReader.ReadOrientation(number) is { } orientation ? options with { Orientation = orientation } : null,
			"print-color-mode" => JobTicketReader.ReadColorMode(text) is { } color ? options with { ColorMode = color } : null,
			"print-quality" => JobTicketReader.ReadQuality(number) is { } quality ? options with { Quality = quality } : null,
			"print-scaling" => JobTicketReader.ReadScaling(text) is { } scaling ? options with { Scaling = scaling } : null,
			"media" => text is not null && JobTicketReader.FindSize(text, capabilities) is { } size ? options with { MediaSize = size } : null,
			"media-col" => job.GetCollections(name) is [IppAttributeSet paper, ..] ? JobTicketReader.ApplyPaper(options, paper, capabilities) : null,
			"page-ranges" => JobTicketReader.ReadPageRanges(job.GetRanges(name)) is { } ranges ? options with { PageRanges = ranges } : null,
			"multiple-document-handling" => JobTicketReader.ReadCollate(text) is { } collate ? options with { Collate = collate } : null,
			"finishings" => JobTicketReader.ApplyFinishings(options, job.GetIntegers(name), capabilities),
			"output-bin" => PrinterChoices.Find(capabilities?.OutputBins, bin => (bin.Id, bin.Name), text, id => new OutputBin { Id = id, Name = id }) is { } bin ? options with { OutputBin = bin } : null,
			"number-up" => number is int pages ? options with { PagesPerSheet = pages } : null,
			"printer-resolution" => job.GetResolution(name) is { } resolution && IppCapabilitiesMapper.ToPrintResolution(resolution) is { } dots ? options with { Resolution = dots } : null,
			"job-sheets" => job.GetTexts(name).Count == 1 && BannerSheets.FromKeyword(text) is { } banner ? JobTicketReader.ApplyBanner(options, banner, capabilities) : null,
			"print-content-optimize" => JobTicketReader.ReadOptimization(text) is { } optimization ? options with { OptimizeFor = optimization } : null,
			"imposition-template" => text switch { "none" => options, "booklet" => options with { Booklet = true }, _ => null },
			IppLabelSettings.PrintDarkness => number is int darkness ? options with { Darkness = darkness } : null,
			IppLabelSettings.PrintSpeed => number is int speed ? options with { PrintSpeed = Units.HundredthsToMillimetres(speed) } : null,
			_ => JobTicketReader.ApplyVendorOption(options, name, job, capabilities)
		};
	}

	/// <summary>
	/// Applies the paper, given as a collection.
	/// </summary>
	/// <param name="options">The settings so far.</param>
	/// <param name="paper">The collection's members.</param>
	/// <param name="capabilities">What the printer can do, or <see langword="null"/>.</param>
	/// <returns>The settings with it, or <see langword="null"/> if a member can't be applied.</returns>
	private static PrintOptions? ApplyPaper(PrintOptions options, IppAttributeSet paper, PrinterCapabilities? capabilities)
	{
		PrintOptions? result = options;
		string[] margins = paper.Names.Where(name => name.EndsWith("-margin", StringComparison.Ordinal)).ToArray();
		bool isBorderless = margins.Length == 4 && margins.All(name => paper.GetInteger(name) == 0);

		foreach (string name in paper.Names)
		{
			string? text = paper.GetText(name);

			result = name switch
			{
				"media-size" => JobTicketReader.ReadSize(paper.GetCollections(name), capabilities) is { } size ? result with { MediaSize = size } : null,
				"media-size-name" => text is not null && JobTicketReader.FindSize(text, capabilities) is { } named ? result with { MediaSize = named } : null,
				"media-source" => PrinterChoices.Find(capabilities?.InputTrays, tray => (tray.Id, tray.Name), text, id => new InputTray { Id = id, Name = id }) is { } tray ? result with { InputTray = tray } : null,
				"media-type" => PrinterChoices.Find(capabilities?.MediaTypes, type => (type.Id, type.Name), text, id => new MediaType { Id = id, Name = id }) is { } type ? result with { MediaType = type } : null,
				IppLabelSettings.MediaTrackingMember => JobTicketReader.ReadTracking(text) is { } tracking ? result with { MediaTracking = tracking } : null,

				// Without any margin it is borderless. CUPS always says the printer's own, which asks for nothing; others can't be chosen
				"media-top-margin" or "media-bottom-margin" or "media-left-margin" or "media-right-margin" => isBorderless ? result with { Borderless = true } : JobTicketReader.IsOwnMargin(name, paper.GetInteger(name), capabilities) ? result : null,
				_ => null
			};

			if (result is null)
			{
				return null;
			}
		}

		return result;
	}

	/// <summary>
	/// Checks whether a margin is one that the printer leaves by itself.
	/// </summary>
	/// <param name="name">Which margin, as IPP names it.</param>
	/// <param name="value">Its size, in hundredths of a millimetre.</param>
	/// <param name="capabilities">What the printer can do, or <see langword="null"/> if that isn't known.</param>
	/// <returns><see langword="true"/> if it is.</returns>
	private static bool IsOwnMargin(string name, int? value, PrinterCapabilities? capabilities)
	{
		return value is int margin && (capabilities?.PrintableAreas ?? []).Any
		(
			area =>
			{
				double own = name switch
				{
					"media-top-margin"    => area.Margins.TopMillimeters,
					"media-bottom-margin" => area.Margins.BottomMillimeters,
					"media-left-margin"   => area.Margins.LeftMillimeters,
					_                     => area.Margins.RightMillimeters
				};

				return Math.Abs(own - Units.HundredthsToMillimetres(margin)) <= JobTicketReader.SizeTolerance;
			}
		);
	}

	/// <summary>
	/// Finds a paper size by its name.
	/// </summary>
	/// <param name="name">The name.</param>
	/// <param name="capabilities">What the printer can do, or <see langword="null"/>.</param>
	/// <returns>The size, or <see langword="null"/> if it isn't one.</returns>
	private static MediaSize? FindSize(string name, PrinterCapabilities? capabilities)
	{
		return capabilities?.MediaSizes.FirstOrDefault(size => size.Name == name) ?? PwgMediaNames.ToMediaSize(name);
	}

	/// <summary>
	/// Reads a paper size given by its width and height.
	/// </summary>
	/// <param name="sizes">The size's collection.</param>
	/// <param name="capabilities">What the printer can do, or <see langword="null"/>.</param>
	/// <returns>The printer's size nearest it, or a custom one; or <see langword="null"/> if it can't be read.</returns>
	private static MediaSize? ReadSize(IReadOnlyList<IppAttributeSet> sizes, PrinterCapabilities? capabilities)
	{
		if (sizes is not [IppAttributeSet size]
			|| size.GetRanges("x-dimension") is not [IppRange x]
			|| size.GetRanges("y-dimension") is not [IppRange y]
			|| x.Lower != x.Upper
			|| y.Lower != y.Upper)
		{
			return null;
		}

		double width = Units.HundredthsToMillimetres(x.Lower);
		double height = Units.HundredthsToMillimetres(y.Lower);

		return capabilities?.MediaSizes
				.Where(listed => Math.Abs(listed.WidthMillimeters - width) <= JobTicketReader.SizeTolerance && Math.Abs(listed.HeightMillimeters - height) <= JobTicketReader.SizeTolerance)
				.MinBy(listed => Math.Abs(listed.WidthMillimeters - width) + Math.Abs(listed.HeightMillimeters - height))
			?? MediaSize.Custom(width, height);
	}

	/// <summary>
	/// Applies finishings: as Latiprimere's own if it has them all, else as the printer's.
	/// </summary>
	/// <param name="options">The settings so far.</param>
	/// <param name="values">The finishings.</param>
	/// <param name="capabilities">What the printer can do, or <see langword="null"/>.</param>
	/// <returns>The settings with them, or <see langword="null"/> if one can't be applied.</returns>
	private static PrintOptions? ApplyFinishings(PrintOptions options, IReadOnlyList<int> values, PrinterCapabilities? capabilities)
	{
		int[] asked = values.Where(value => value != 3).Distinct().ToArray();
		List<Finishing> known = asked.Select(value => IppJobTemplateMapper.ToFinishing((Finishings)value)).OfType<Finishing>().ToList();

		if (known.Count == asked.Length)
		{
			return options with { Finishings = known };
		}

		string[] texts = asked.Select(value => value.ToString(CultureInfo.InvariantCulture)).ToArray();

		return JobTicketReader.WithVendorOption(options, "finishings", texts, capabilities);
	}

	/// <summary>
	/// Applies banner pages. None at all is what a printer without them prints.
	/// </summary>
	/// <param name="options">The settings so far.</param>
	/// <param name="banner">The banner pages.</param>
	/// <param name="capabilities">What the printer can do, or <see langword="null"/>.</param>
	/// <returns>The settings with them.</returns>
	private static PrintOptions ApplyBanner(PrintOptions options, BannerPages banner, PrinterCapabilities? capabilities)
	{
		return banner == BannerPages.None && capabilities?.BannerPages.Contains(BannerPages.None) != true ? options : options with { BannerPages = banner };
	}

	/// <summary>
	/// Applies a setting Latiprimere has none of its own for, if the printer lists it, and each value.
	/// </summary>
	/// <param name="options">The settings so far.</param>
	/// <param name="name">The attribute's name.</param>
	/// <param name="job">The job's attributes.</param>
	/// <param name="capabilities">What the printer can do, or <see langword="null"/>.</param>
	/// <returns>The settings with it, or <see langword="null"/>.</returns>
	private static PrintOptions? ApplyVendorOption(PrintOptions options, string name, IppAttributeSet job, PrinterCapabilities? capabilities)
	{
		string?[] values = job.GetPlainAttributes(name).Select(IppVendorOptionMapper.FormatValue).ToArray();

		return values.Length == 0 || values.Contains(null) ? null : JobTicketReader.WithVendorOption(options, name, values.OfType<string>().ToArray(), capabilities);
	}

	/// <summary>
	/// Sets one of the printer's own settings, if it lists it, and each value.
	/// </summary>
	/// <param name="options">The settings so far.</param>
	/// <param name="name">The attribute's name.</param>
	/// <param name="values">The values.</param>
	/// <param name="capabilities">What the printer can do, or <see langword="null"/>.</param>
	/// <returns>The settings with it, or <see langword="null"/>.</returns>
	private static PrintOptions? WithVendorOption(PrintOptions options, string name, string[] values, PrinterCapabilities? capabilities)
	{
		string key = IppVendorAttributeMapper.IppPrefix + name;
		VendorOption? option = capabilities?.VendorOptions.FirstOrDefault(candidate => candidate.Key == key);

		if (option is null || (values.Length > 1 && !option.AllowsSeveralValues) || !values.All(value => JobTicketReader.IsListed(option, value)))
		{
			return null;
		}

		Dictionary<string, string> vendor = new Dictionary<string, string>(options.VendorOptions, StringComparer.Ordinal) { [key] = string.Join(',', values) };

		return options with { VendorOptions = vendor };
	}

	/// <summary>
	/// Tells whether the printer lists a value for one of its own settings.
	/// </summary>
	/// <param name="option">The setting.</param>
	/// <param name="value">The value.</param>
	/// <returns>Whether it does.</returns>
	private static bool IsListed(VendorOption option, string value)
	{
		return option.Kind switch
		{
			VendorOptionKind.Choice => option.Choices.Any(choice => choice.Value == value),
			VendorOptionKind.Number => long.TryParse(value, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out long number)
									   && number >= (option.MinValue ?? long.MinValue)
									   && number <= (option.MaxValue ?? long.MaxValue),
			_                       => false
		};
	}

	/// <summary>
	/// Reads page ranges.
	/// </summary>
	/// <param name="ranges">The ranges.</param>
	/// <returns>The ranges, or <see langword="null"/> if there are none, or too many.</returns>
	private static List<PageRange>? ReadPageRanges(IReadOnlyList<IppRange> ranges)
	{
		return ranges.Count is 0 or > JobTicketReader.MaxPageRanges ? null : ranges.Select(range => new PageRange(range.Lower, range.Upper)).ToList();
	}

	/// <summary>
	/// Reads which sides to print on.
	/// </summary>
	/// <param name="keyword">The keyword.</param>
	/// <returns>The sides, or <see langword="null"/> if it is another.</returns>
	private static DuplexMode? ReadSides(string? keyword)
	{
		return keyword switch
		{
			"one-sided"            => DuplexMode.OneSided,
			"two-sided-long-edge"  => DuplexMode.LongEdge,
			"two-sided-short-edge" => DuplexMode.ShortEdge,
			_                      => null
		};
	}

	/// <summary>
	/// Reads which way to print.
	/// </summary>
	/// <param name="value">The value.</param>
	/// <returns>The orientation, or <see langword="null"/> if it is another.</returns>
	private static PageOrientation? ReadOrientation(int? value)
	{
		return value switch
		{
			3 => PageOrientation.Portrait,
			4 => PageOrientation.Landscape,
			5 => PageOrientation.ReverseLandscape,
			6 => PageOrientation.ReversePortrait,
			7 => PageOrientation.PrinterDefault,
			_ => null
		};
	}

	/// <summary>
	/// Reads which colours to print.
	/// </summary>
	/// <param name="keyword">The keyword.</param>
	/// <returns>The colours, or <see langword="null"/> if it is another.</returns>
	private static ColorMode? ReadColorMode(string? keyword)
	{
		return keyword switch
		{
			"auto"                                                    => ColorMode.Auto,
			"color"                                                   => ColorMode.Color,
			"monochrome" or "process-monochrome" or "auto-monochrome" => ColorMode.Monochrome,
			"bi-level" or "process-bi-level"                          => ColorMode.BiLevel,
			_                                                         => null
		};
	}

	/// <summary>
	/// Reads how well to print.
	/// </summary>
	/// <param name="value">The value.</param>
	/// <returns>The quality, or <see langword="null"/> if it is another.</returns>
	private static PrintQuality? ReadQuality(int? value)
	{
		return value switch
		{
			3 => PrintQuality.Draft,
			4 => PrintQuality.Normal,
			5 => PrintQuality.High,
			_ => null
		};
	}

	/// <summary>
	/// Reads how to size pages.
	/// </summary>
	/// <param name="keyword">The keyword.</param>
	/// <returns>The scaling, or <see langword="null"/> if it is another.</returns>
	private static ScalingMode? ReadScaling(string? keyword)
	{
		return keyword switch
		{
			// With auto-fit a page that doesn't fit is shrunk, as Latiprimere asks itself for a PDF the printer turns
			"auto" or "auto-fit" => ScalingMode.PrinterDefault,
			"fit"                => ScalingMode.Fit,
			"fill"               => ScalingMode.Fill,
			"none"               => ScalingMode.None,
			_                    => null
		};
	}

	/// <summary>
	/// Reads whether copies are collated.
	/// </summary>
	/// <param name="keyword">The keyword.</param>
	/// <returns>Whether they are, or <see langword="null"/> if it is another.</returns>
	private static bool? ReadCollate(string? keyword)
	{
		return keyword switch
		{
			"separate-documents-collated-copies" or "single-document" or "single-document-new-sheet" => true,
			"separate-documents-uncollated-copies"                                                  => false,
			_                                                                                       => null
		};
	}

	/// <summary>
	/// Reads what the printer is to print best.
	/// </summary>
	/// <param name="keyword">The keyword.</param>
	/// <returns>What it is, or <see langword="null"/> if it is another.</returns>
	private static ContentOptimization? ReadOptimization(string? keyword)
	{
		return keyword is null ? null : Enum.GetValues<ContentOptimization>().Select(value => (ContentOptimization?)value).FirstOrDefault(value => IppOfficeSettings.ToKeywords(value!.Value).Contains(keyword));
	}

	/// <summary>
	/// Reads how a label printer finds where a label starts.
	/// </summary>
	/// <param name="keyword">The keyword.</param>
	/// <returns>How, or <see langword="null"/> if it is another.</returns>
	private static MediaTracking? ReadTracking(string? keyword)
	{
		return keyword is null ? null : Enum.GetValues<MediaTracking>().Select(value => (MediaTracking?)value).FirstOrDefault(value => IppLabelSettings.ToKeyword(value!.Value) == keyword);
	}
}
