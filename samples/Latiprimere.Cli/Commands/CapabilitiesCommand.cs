using System.Globalization;
using Latiprimere.Cli.Resources;

namespace Latiprimere.Cli.Commands;

/// <summary>
/// The <c>caps</c> command: shows what a printer can do.
/// </summary>
internal static class CapabilitiesCommand
{
	/// <summary>The command name.</summary>
	internal const string Name = "caps";

	/// <summary>
	/// Reads and shows a printer's capabilities, marking the defaults.
	/// </summary>
	/// <param name="catalog">The printer catalog.</param>
	/// <param name="arguments">The arguments after the command name: the printer ID.</param>
	/// <returns>The process exit code.</returns>
	internal static async Task<int> RunAsync(IPrinterCatalog catalog, string[] arguments)
	{
		if (arguments.Length != 1)
		{
			ConsoleOutput.WriteError(CliMessages.InvalidArguments, CliMessages.MissingCapabilitiesArguments);

			return ExitCodes.InvalidArguments;
		}

		IPrinter printer = await catalog.GetPrinterAsync(arguments[0], CancellationToken.None);
		PrinterCapabilities capabilities = await printer.GetCapabilitiesAsync(CancellationToken.None);

		ConsoleOutput.Write(CliMessages.CapabilitiesHeading, printer.Info.Name, printer.Info.Id);

		CapabilitiesCommand.WriteLine
		(
			CliMessages.CapabilityPaperSizes,
			capabilities.MediaSizes.Select(size => CapabilitiesCommand.Mark
			(
				CliMessages.FormatPaperSizeValue(size.DisplayName, size.Name),
				size.Name == capabilities.DefaultMediaSize?.Name
			))
		);

		CapabilitiesCommand.WriteLine
		(
			CliMessages.CapabilityDuplex,
			capabilities.DuplexModes.Select
			(
				mode => CapabilitiesCommand.Mark
				(
					mode.ToString(),
					mode == capabilities.DefaultDuplexMode
				)
			)
		);

		CapabilitiesCommand.WriteLine
		(
			CliMessages.CapabilityColour,
			capabilities.ColorModes.Select
			(
				mode => CapabilitiesCommand.Mark
				(
					mode.ToString(),
					mode == capabilities.DefaultColorMode
				)
			)
		);

		CapabilitiesCommand.WriteLine
		(
			CliMessages.CapabilityCopies,
			capabilities.MaxCopies is int maxCopies
				? new[] { CliMessages.FormatMaxCopiesValue(maxCopies) }
				: Array.Empty<string>()
		);

		CapabilitiesCommand.WriteLine
		(
			CliMessages.CapabilityOrientations,
			capabilities.Orientations.Select(orientation => orientation.ToString())
		);

		CapabilitiesCommand.WriteLine
		(
			CliMessages.CapabilityTrays,
			capabilities.InputTrays.Select(tray => CliMessages.FormatTrayValue(tray.Name, tray.Id))
		);

		CapabilitiesCommand.WriteLine
		(
			CliMessages.CapabilityCustomSizes,
			capabilities.CustomMediaSizes.Select(CapabilitiesCommand.FormatRange)
		);

		CapabilitiesCommand.WriteLine
		(
			CliMessages.CapabilityPrintableAreas,
			capabilities.PrintableAreas.Select(CapabilitiesCommand.FormatPrintableArea)
		);

		CapabilitiesCommand.WriteLine
		(
			CliMessages.CapabilityMediaTypes,
			capabilities.MediaTypes.Select(type => CliMessages.FormatNamedValue(type.Name, type.Id))
		);

		CapabilitiesCommand.WriteLine
		(
			CliMessages.CapabilityQuality,
			capabilities.PrintQualities.Select
			(
				quality => CapabilitiesCommand.Mark
				(
					quality.ToString(),
					quality == capabilities.DefaultPrintQuality
				)
			)
		);

		CapabilitiesCommand.WriteLine
		(
			CliMessages.CapabilityResolutions,
			capabilities.Resolutions.Select
			(
				resolution => CapabilitiesCommand.Mark(resolution.ToString(), resolution == capabilities.DefaultResolution)
			)
		);

		// The counts the printer places, and any count to a limit where Latiprimere places them (ADR 0083)
		IEnumerable<string> pagesPerSheet = capabilities.PagesPerSheet.Select(count => count.ToString(CultureInfo.InvariantCulture));

		if (capabilities.MaxPagesPerSheet is int maximum)
		{
			pagesPerSheet = pagesPerSheet.Append(CliMessages.FormatPagesPerSheetUpTo(maximum));
		}

		CapabilitiesCommand.WriteLine(CliMessages.CapabilityPagesPerSheet, pagesPerSheet);

		CapabilitiesCommand.WriteLine
		(
			CliMessages.CapabilityFinishings,
			capabilities.Finishings.Select(finishing => finishing.ToString())
		);

		CapabilitiesCommand.WriteLine
		(
			CliMessages.CapabilityOutputBins,
			capabilities.OutputBins.Select(bin => CliMessages.FormatNamedValue(bin.Name, bin.Id))
		);

		CapabilitiesCommand.WriteLine
		(
			CliMessages.CapabilityPageRanges,
			capabilities.SupportsPageRanges is bool supportsPageRanges
				? new[] { supportsPageRanges ? CliMessages.YesValue : CliMessages.NoValue }
				: Array.Empty<string>()
		);

		// A PIN, accounting, banner pages, what the pages hold and booklets (ADR 0084)
		CapabilitiesCommand.WriteLine
		(
			CliMessages.CapabilityReleasePin,
			capabilities.MaxReleasePinLength is int pinLength ? [CliMessages.FormatReleasePinUpTo(pinLength)] : []
		);

		CapabilitiesCommand.WriteYesNo(CliMessages.CapabilityAccountId, capabilities.SupportsAccountId);
		CapabilitiesCommand.WriteYesNo(CliMessages.CapabilityAccountingUserId, capabilities.SupportsAccountingUserId);
		CapabilitiesCommand.WriteLine(CliMessages.CapabilityBannerPages, capabilities.BannerPages.Select(banner => banner.ToString()));
		CapabilitiesCommand.WriteLine(CliMessages.CapabilityOptimizeFor, capabilities.ContentOptimizations.Select(optimization => optimization.ToString()));
		CapabilitiesCommand.WriteYesNo(CliMessages.CapabilityBooklet, capabilities.SupportsBooklet);

		// A label printer's darkness, speeds and how it finds each label (ADR 0084)
		CapabilitiesCommand.WriteLine
		(
			CliMessages.CapabilityDarkness,
			capabilities.DarknessLevels is int levels ? [CliMessages.FormatDarknessLevels(levels)] : []
		);

		CapabilitiesCommand.WriteLine
		(
			CliMessages.CapabilityPrintSpeeds,
			capabilities.PrintSpeeds.Select
			(
				range => range.MinMillimetersPerSecond == range.MaxMillimetersPerSecond
					? CliMessages.FormatPrintSpeed(range.MinMillimetersPerSecond.ToString("0.##", CultureInfo.CurrentCulture))
					: CliMessages.FormatPrintSpeedRange
					(
						range.MinMillimetersPerSecond.ToString("0.##", CultureInfo.CurrentCulture),
						range.MaxMillimetersPerSecond.ToString("0.##", CultureInfo.CurrentCulture)
					)
			)
		);

		CapabilitiesCommand.WriteLine(CliMessages.CapabilityMediaTracking, capabilities.MediaTrackings.Select(tracking => tracking.ToString()));

		// Whether jobs can be held, ordered and printed again (ADR 0077)
		CapabilitiesCommand.WriteYesNo(CliMessages.CapabilityHolding, capabilities.SupportsHoldingJobs);
		CapabilitiesCommand.WriteYesNo(CliMessages.CapabilityPriority, capabilities.SupportsJobPriority);
		CapabilitiesCommand.WriteYesNo(CliMessages.CapabilityRestarting, capabilities.SupportsRestartingJobs);

		CapabilitiesCommand.WriteLine
		(
			CliMessages.CapabilityFormats,
			capabilities.DocumentFormats.Select(format => format.ToString())
		);

		CapabilitiesCommand.WriteVendorOptions(capabilities.VendorOptions);

		return ExitCodes.Success;
	}

	/// <summary>
	/// Writes the vendor options, one per line, with the values each takes; the default is marked.
	/// </summary>
	/// <param name="options">The vendor options.</param>
	private static void WriteVendorOptions(IReadOnlyList<VendorOption> options)
	{
		if (options.Count == 0)
		{
			ConsoleOutput.Write(CliMessages.CapabilityLine, CliMessages.CapabilityVendorOptions, CliMessages.NotReported);

			return;
		}

		ConsoleOutput.Write(CliMessages.CapabilityLine, CliMessages.CapabilityVendorOptions, string.Empty);

		foreach (VendorOption option in options)
		{
			string values = option.Kind switch
			{
				VendorOptionKind.Choice => string.Join
				(
					", ",
					option.Choices.Select(choice => CapabilitiesCommand.Mark
					(
						CliMessages.FormatVendorChoiceValue(choice.Value, choice.DisplayName),
						choice.Value == option.DefaultValue
					))
				) + (option.AllowsSeveralValues ? CliMessages.VendorSeveralValues : string.Empty),
				VendorOptionKind.Number => CliMessages.FormatVendorNumberValue
				(
					option.MinValue?.ToString(System.Globalization.CultureInfo.InvariantCulture) ?? "…",
					option.MaxValue?.ToString(System.Globalization.CultureInfo.InvariantCulture) ?? "…"
				),
				_ => CliMessages.VendorTextValue,
			};

			if (option.Kind != VendorOptionKind.Choice && option.DefaultValue is not null)
			{
				values += CliMessages.DefaultMarker + " " + option.DefaultValue;
			}

			ConsoleOutput.Write(CliMessages.VendorOptionLine, option.Key, option.DisplayName, values);
		}
	}

	/// <summary>
	/// Describes a range of custom paper sizes, in millimetres.
	/// </summary>
	/// <param name="range">The range.</param>
	/// <returns>The description.</returns>
	private static string FormatRange(MediaSizeRange range)
	{
		string[] bounds =
		[
			CapabilitiesCommand.FormatMillimetres(range.MinWidthMillimeters),
			CapabilitiesCommand.FormatMillimetres(range.MaxWidthMillimeters),
			CapabilitiesCommand.FormatMillimetres(range.MinHeightMillimeters),
			CapabilitiesCommand.FormatMillimetres(range.MaxHeightMillimeters),
		];

		return range.IsRoll
			? CliMessages.FormatRollSizeValue(bounds[0], bounds[1], bounds[2], bounds[3])
			: CliMessages.FormatCustomSizeValue(bounds[0], bounds[1], bounds[2], bounds[3]);
	}

	/// <summary>
	/// Describes a paper size's margins, top, bottom, left and right, and whether it can print to the edge.
	/// </summary>
	/// <param name="area">The printable area.</param>
	/// <returns>The description.</returns>
	private static string FormatPrintableArea(PrintableArea area)
	{
		string margins = CliMessages.FormatPrintableAreaValue
		(
			area.Size.DisplayName,
			CapabilitiesCommand.FormatMillimetres(area.Margins.TopMillimeters),
			CapabilitiesCommand.FormatMillimetres(area.Margins.BottomMillimeters),
			CapabilitiesCommand.FormatMillimetres(area.Margins.LeftMillimeters),
			CapabilitiesCommand.FormatMillimetres(area.Margins.RightMillimeters)
		);

		return area.CanPrintBorderless ? margins + CliMessages.BorderlessSuffix : margins;
	}

	/// <summary>
	/// Writes a length in millimetres with at most two decimals.
	/// </summary>
	/// <param name="millimetres">The length.</param>
	/// <returns>The length as text, such as <c>25.4</c>.</returns>
	private static string FormatMillimetres(double millimetres)
	{
		return millimetres.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture);
	}

	/// <summary>
	/// Writes a capability a printer has or hasn't, or says it isn't reported.
	/// </summary>
	/// <param name="label">The capability's label.</param>
	/// <param name="value">Whether it has it, or <see langword="null"/> if it doesn't say.</param>
	private static void WriteYesNo(string label, bool? value)
	{
		CapabilitiesCommand.WriteLine(label, value is bool known ? [known ? CliMessages.YesValue : CliMessages.NoValue] : []);
	}

	/// <summary>
	/// Writes one capability with its values, or says it isn't reported.
	/// </summary>
	/// <param name="label">The capability's label.</param>
	/// <param name="values">The values to list.</param>
	private static void WriteLine(string label, IEnumerable<string> values)
	{
		string text = string.Join(", ", values);

		ConsoleOutput.Write(CliMessages.CapabilityLine, label, text.Length > 0 ? text : CliMessages.NotReported);
	}

	/// <summary>
	/// Adds the default marker to a value when it is the default.
	/// </summary>
	/// <param name="value">The value.</param>
	/// <param name="isDefault">Whether it is the default.</param>
	/// <returns>The value, marked if it is the default.</returns>
	private static string Mark(string value, bool isDefault)
	{
		return isDefault ? value + CliMessages.DefaultMarker : value;
	}
}
