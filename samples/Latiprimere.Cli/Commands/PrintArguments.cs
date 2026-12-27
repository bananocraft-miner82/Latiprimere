using System.Globalization;
using Latiprimere.Cli.Resources;

namespace Latiprimere.Cli.Commands;

/// <summary>
/// The parsed arguments of the <c>print</c> command.
/// </summary>
internal sealed record PrintArguments
{
	/// <summary>Option: send the file as raw printer data.</summary>
	private const string RawOption = "--raw";

	/// <summary>Option: number of copies.</summary>
	private const string CopiesOption = "--copies";

	/// <summary>Option: duplex mode.</summary>
	private const string DuplexOption = "--duplex";

	/// <summary>Option: landscape orientation.</summary>
	private const string LandscapeOption = "--landscape";

	/// <summary>Option: orientation, any of the four.</summary>
	private const string OrientationOption = "--orientation";

	/// <summary>Option: cancel straight after submitting.</summary>
	private const string CancelOption = "--cancel";

	/// <summary>Option: print to a file instead of the device.</summary>
	private const string OutputOption = "--output";

	/// <summary>Option: report timing and memory use.</summary>
	private const string StatsOption = "--stats";

	/// <summary>Option: paper size, by PWG name.</summary>
	private const string PaperOption = "--paper";

	/// <summary>Option: colour mode.</summary>
	private const string ColorOption = "--color";

	/// <summary>Option: paper tray, by ID.</summary>
	private const string TrayOption = "--tray";

	/// <summary>Option: a vendor option, KEY=VALUE; may be repeated.</summary>
	private const string VendorOption = "--option";

	/// <summary>Option: a Print Ticket file, sent as the vendor option <c>windows:print-ticket</c>.</summary>
	private const string TicketOption = "--ticket";

	/// <summary>Option: pages to print, such as <c>1-3,5</c>.</summary>
	private const string PagesOption = "--pages";

	/// <summary>Option: print quality.</summary>
	private const string QualityOption = "--quality";

	/// <summary>Option: the resolution, as 600 or 600x1200 dots per inch (ADR 0083).</summary>
	private const string ResolutionOption = "--resolution";

	/// <summary>Option: the pages on each sheet (ADR 0083).</summary>
	private const string PagesPerSheetOption = "--pages-per-sheet";

	/// <summary>The '--hold' option: holds the job until it's released (ADR 0077).</summary>
	private const string HoldOption = "--hold";

	/// <summary>The '--priority' option: the job's priority, from 1 to 100 (ADR 0077).</summary>
	private const string PriorityOption = "--priority";

	/// <summary>The vendor option a Print Ticket file is sent as.</summary>
	private const string AccountOption = "--account";

	private const string AccountingUserOption = "--accounting-user";

	private const string BannerPagesOption = "--banner-pages";

	private const string OptimizeForOption = "--optimize-for";

	private const string BookletOption = "--booklet";

	private const string DarknessOption = "--darkness";

	private const string PrintSpeedOption = "--print-speed";

	private const string MediaTrackingOption = "--media-tracking";

	/// <summary>
	/// Where a PIN to release the job at the printer comes from: never an argument, which the shell's history and the
	/// list of processes would keep (ADR 0084).
	/// </summary>
	private const string ReleasePinVariable = "LATIPRIMERE_RELEASE_PIN";

	private const string PrintTicketKey = "windows:print-ticket";

	/// <summary>Gets the ID of the printer to print to.</summary>
	public required string PrinterId { get; init; }

	/// <summary>Gets the path of the file to print.</summary>
	public required string FilePath { get; init; }

	/// <summary>Gets the paths of the files after the first, printed with it in one job, or none (ADR 0087).</summary>
	public IReadOnlyList<string> MoreFilePaths { get; init; } = [];

	/// <summary>Gets the paths of every file to print, the first one first.</summary>
	public IReadOnlyList<string> FilePaths
	{
		get
		{
			return [this.FilePath, .. this.MoreFilePaths];
		}
	}

	/// <summary>Gets a value indicating whether to send the file as raw printer data.</summary>
	public bool IsRaw { get; init; }

	/// <summary>Gets a value indicating whether to cancel the job straight after submitting it.</summary>
	public bool CancelAfterSubmit { get; init; }

	/// <summary>Gets a value indicating whether to report timing and memory use.</summary>
	public bool ShowStatistics { get; init; }

	/// <summary>Gets the PWG name of the paper size to look up in the printer's capabilities, or <see langword="null"/>.</summary>
	public string? PaperName { get; init; }

	/// <summary>Gets the ID of the tray to look up in the printer's capabilities, or <see langword="null"/>.</summary>
	public string? TrayId { get; init; }

	/// <summary>Gets the print options.</summary>
	public PrintOptions Options { get; init; } = PrintOptions.Default;

	/// <summary>
	/// Parses the arguments that follow <c>print</c>.
	/// </summary>
	/// <param name="arguments">The arguments.</param>
	/// <param name="error">Describes the problem when parsing fails.</param>
	/// <param name="takesMoreFiles">Whether more files may follow the first, before the options, to print in one job, as
	/// <c>print</c> takes.</param>
	/// <returns>The parsed arguments, or <see langword="null"/> if they are invalid.</returns>
	internal static PrintArguments? Parse(string[] arguments, out string? error, bool takesMoreFiles = false)
	{
		error = null;

		if (arguments.Length < 2)
		{
			error = CliMessages.MissingPrintArguments;

			return null;
		}

		int index = 2;
		List<string> moreFiles = [];

		while (takesMoreFiles && index < arguments.Length && !arguments[index].StartsWith("--", StringComparison.Ordinal))
		{
			moreFiles.Add(arguments[index]);
			index++;
		}

		PrintArguments? parsed = new PrintArguments { PrinterId = arguments[0], FilePath = arguments[1], MoreFilePaths = moreFiles };

		while (parsed is not null && index < arguments.Length)
		{
			(PrintArguments? next, int nextIndex, string? optionError) = PrintArguments.ApplyOption(parsed, arguments, index);

			parsed = next;
			index = nextIndex;
			error = optionError;
		}

		return parsed is null ? null : PrintArguments.ApplyReleasePin(parsed, out error);
	}

	/// <summary>
	/// Applies a PIN from <c>LATIPRIMERE_RELEASE_PIN</c>, when it is set.
	/// </summary>
	/// <param name="parsed">The arguments parsed.</param>
	/// <param name="error">Why the PIN can't be used, or <see langword="null"/>.</param>
	/// <returns>The arguments with the PIN, or <see langword="null"/> if it can't be used.</returns>
	private static PrintArguments? ApplyReleasePin(PrintArguments parsed, out string? error)
	{
		error = null;
		string? pin = Environment.GetEnvironmentVariable(PrintArguments.ReleasePinVariable);

		if (string.IsNullOrEmpty(pin))
		{
			return parsed;
		}

		try
		{
			return parsed with { Options = parsed.Options with { ReleasePin = pin } };
		}
		catch (ArgumentException)
		{
			// Says which variable, never what it holds
			error = PrintArguments.Format(CliMessages.InvalidReleasePin, PrintArguments.ReleasePinVariable);

			return null;
		}
	}

	/// <summary>
	/// Applies the option at the given position.
	/// </summary>
	/// <param name="parsed">The arguments parsed so far.</param>
	/// <param name="arguments">All arguments.</param>
	/// <param name="index">The position of the option.</param>
	/// <returns>The updated arguments (or <see langword="null"/> on error), the next position, and any error.</returns>
	private static (PrintArguments? Parsed, int NextIndex, string? Error) ApplyOption(PrintArguments parsed, string[] arguments, int index)
	{
		string option = arguments[index];
		string? value = index + 1 < arguments.Length ? arguments[index + 1] : null;

		return option switch
		{
			PrintArguments.RawOption       => (parsed with { IsRaw = true }, index + 1, null),
			PrintArguments.CancelOption    => (parsed with { CancelAfterSubmit = true }, index + 1, null),
			PrintArguments.StatsOption     => (parsed with { ShowStatistics = true }, index + 1, null),
			PrintArguments.HoldOption      => (parsed with { Options = parsed.Options with { Hold = true } }, index + 1, null),
			PrintArguments.PriorityOption  => PrintArguments.ApplyPriority(parsed, value, index),
			PrintArguments.LandscapeOption =>
			(
				parsed with { Options = parsed.Options with { Orientation = PageOrientation.Landscape } },
				index + 1,
				null
			),
			PrintArguments.CopiesOption    => PrintArguments.ApplyCopies(parsed, value, index),
			PrintArguments.DuplexOption    => PrintArguments.ApplyDuplex(parsed, value, index),
			PrintArguments.OutputOption    => PrintArguments.ApplyOutput(parsed, value, index),
			PrintArguments.ColorOption     => PrintArguments.ApplyColor(parsed, value, index),
			PrintArguments.OrientationOption => PrintArguments.ApplyOrientation(parsed, value, index),
			PrintArguments.VendorOption    => PrintArguments.ApplyVendorOption(parsed, value, index),
			PrintArguments.TicketOption    => PrintArguments.ApplyTicket(parsed, value, index),
			PrintArguments.PagesOption     => PrintArguments.ApplyPages(parsed, value, index),
			PrintArguments.QualityOption   => PrintArguments.ApplyQuality(parsed, value, index),
			PrintArguments.ResolutionOption => PrintArguments.ApplyResolution(parsed, value, index),
			PrintArguments.PagesPerSheetOption => PrintArguments.ApplyPagesPerSheet(parsed, value, index),
			PrintArguments.BookletOption   => (parsed with { Options = parsed.Options with { Booklet = true } }, index + 1, null),
			PrintArguments.AccountOption or PrintArguments.AccountingUserOption => PrintArguments.ApplyAccounting(parsed, option, value, index),
			PrintArguments.BannerPagesOption => PrintArguments.ApplyBannerPages(parsed, value, index),
			PrintArguments.OptimizeForOption => PrintArguments.ApplyOptimizeFor(parsed, value, index),
			PrintArguments.DarknessOption  => PrintArguments.ApplyDarkness(parsed, value, index),
			PrintArguments.PrintSpeedOption => PrintArguments.ApplyPrintSpeed(parsed, value, index),
			PrintArguments.MediaTrackingOption => PrintArguments.ApplyMediaTracking(parsed, value, index),
			PrintArguments.PaperOption when !string.IsNullOrWhiteSpace(value) => (parsed with { PaperName = value }, index + 2, null),
			PrintArguments.TrayOption when !string.IsNullOrWhiteSpace(value)  => (parsed with { TrayId = value }, index + 2, null),
			PrintArguments.PaperOption or PrintArguments.TrayOption =>
			(
				null,
				index,
				PrintArguments.Format(CliMessages.InvalidOptionValue, value, option)
			),
			_ => (null, index, PrintArguments.Format(CliMessages.UnknownOption, option)),
		};
	}

	/// <summary>
	/// Applies the <c>--output</c> option.
	/// </summary>
	/// <param name="parsed">The arguments parsed so far.</param>
	/// <param name="value">The output file path.</param>
	/// <param name="index">The position of the option.</param>
	/// <returns>The updated arguments (or <see langword="null"/> on error), the next position, and any error.</returns>
	private static (PrintArguments? Parsed, int NextIndex, string? Error) ApplyOutput(PrintArguments parsed, string? value, int index)
	{
		if (string.IsNullOrWhiteSpace(value))
		{
			return (null, index, PrintArguments.Format(CliMessages.InvalidOptionValue, value, PrintArguments.OutputOption));
		}

		return (parsed with { Options = parsed.Options with { OutputFile = value } }, index + 2, null);
	}

	/// <summary>
	/// Applies the <c>--copies</c> option.
	/// </summary>
	/// <param name="parsed">The arguments parsed so far.</param>
	/// <param name="value">The option value.</param>
	/// <param name="index">The position of the option.</param>
	/// <returns>The updated arguments (or <see langword="null"/> on error), the next position, and any error.</returns>
	private static (PrintArguments? Parsed, int NextIndex, string? Error) ApplyCopies(PrintArguments parsed, string? value, int index)
	{
		bool isValid = int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out int copies)
					      && copies >= PrintOptions.MinimumCopies;

		if (!isValid)
		{
			return (null, index, PrintArguments.Format(CliMessages.InvalidOptionValue, value, PrintArguments.CopiesOption));
		}

		return (parsed with { Options = parsed.Options with { Copies = copies } }, index + 2, null);
	}

	/// <summary>
	/// Applies the <c>--priority</c> option.
	/// </summary>
	/// <param name="parsed">The arguments parsed so far.</param>
	/// <param name="value">The option value, from 1 to 100.</param>
	/// <param name="index">The position of the option.</param>
	/// <returns>The updated arguments (or <see langword="null"/> on error), the next position, and any error.</returns>
	private static (PrintArguments? Parsed, int NextIndex, string? Error) ApplyPriority(PrintArguments parsed, string? value, int index)
	{
		bool isValid = int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out int priority)
					   && priority >= PrintOptions.MinimumPriority
					   && priority <= PrintOptions.MaximumPriority;

		if (!isValid)
		{
			return (null, index, PrintArguments.Format(CliMessages.InvalidOptionValue, value, PrintArguments.PriorityOption));
		}

		return (parsed with { Options = parsed.Options with { Priority = priority } }, index + 2, null);
	}

	/// <summary>
	/// Applies the <c>--resolution</c> option.
	/// </summary>
	/// <param name="parsed">The arguments parsed so far.</param>
	/// <param name="value">The resolution: dots per inch, as 600, or across and down, as 600x1200.</param>
	/// <param name="index">The position of the option.</param>
	/// <returns>The updated arguments (or <see langword="null"/> on error), the next position, and any error.</returns>
	private static (PrintArguments? Parsed, int NextIndex, string? Error) ApplyResolution(PrintArguments parsed, string? value, int index)
	{
		string[] parts = (value ?? string.Empty).Split('x', 'X');

		int[] dots = parts.Length is 1 or 2
			? parts.Select(part => int.TryParse(part, NumberStyles.None, CultureInfo.InvariantCulture, out int dpi) && dpi >= 1 ? dpi : 0).ToArray()
			: [];

		if (dots.Length == 0 || dots.Contains(0))
		{
			return (null, index, PrintArguments.Format(CliMessages.InvalidOptionValue, value, PrintArguments.ResolutionOption));
		}

		PrintResolution resolution = new PrintResolution(dots[0], dots[^1]);

		return (parsed with { Options = parsed.Options with { Resolution = resolution } }, index + 2, null);
	}

	/// <summary>
	/// Applies the <c>--pages-per-sheet</c> option.
	/// </summary>
	/// <param name="parsed">The arguments parsed so far.</param>
	/// <param name="value">The pages on each sheet, from 1 to 100.</param>
	/// <param name="index">The position of the option.</param>
	/// <returns>The updated arguments (or <see langword="null"/> on error), the next position, and any error.</returns>
	private static (PrintArguments? Parsed, int NextIndex, string? Error) ApplyPagesPerSheet(PrintArguments parsed, string? value, int index)
	{
		bool isValid = int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out int pagesPerSheet)
					   && pagesPerSheet >= 1
					   && pagesPerSheet <= PrintOptions.MaximumPagesPerSheet;

		if (!isValid)
		{
			return (null, index, PrintArguments.Format(CliMessages.InvalidOptionValue, value, PrintArguments.PagesPerSheetOption));
		}

		return (parsed with { Options = parsed.Options with { PagesPerSheet = pagesPerSheet } }, index + 2, null);
	}

	/// <summary>
	/// Applies the <c>--account</c> or <c>--accounting-user</c> option.
	/// </summary>
	/// <param name="parsed">The arguments so far.</param>
	/// <param name="option">Which option.</param>
	/// <param name="value">The account or person.</param>
	/// <param name="index">The option's index.</param>
	/// <returns>The arguments, the next index, or why the value can't be used.</returns>
	private static (PrintArguments? Parsed, int NextIndex, string? Error) ApplyAccounting(PrintArguments parsed, string option, string? value, int index)
	{
		try
		{
			PrintOptions options = option == PrintArguments.AccountOption
				? parsed.Options with { AccountId = value }
				: parsed.Options with { AccountingUserId = value };

			return value is null
				? (null, index, PrintArguments.Format(CliMessages.InvalidOptionValue, value, option))
				: (parsed with { Options = options }, index + 2, null);
		}
		catch (ArgumentException)
		{
			// Empty, or longer than IPP allows
			return (null, index, PrintArguments.Format(CliMessages.InvalidOptionValue, value, option));
		}
	}

	/// <summary>
	/// Applies the <c>--banner-pages</c> option.
	/// </summary>
	/// <param name="parsed">The arguments so far.</param>
	/// <param name="value">none, start, end or both.</param>
	/// <param name="index">The option's index.</param>
	/// <returns>The arguments, the next index, or why the value can't be used.</returns>
	private static (PrintArguments? Parsed, int NextIndex, string? Error) ApplyBannerPages(PrintArguments parsed, string? value, int index)
	{
		BannerPages? banner = value switch
		{
			"none"  => BannerPages.None,
			"start" => BannerPages.Start,
			"end"   => BannerPages.End,
			"both"  => BannerPages.Both,
			_       => null,
		};

		return banner is null
			? (null, index, PrintArguments.Format(CliMessages.InvalidOptionValue, value, PrintArguments.BannerPagesOption))
			: (parsed with { Options = parsed.Options with { BannerPages = banner.Value } }, index + 2, null);
	}

	/// <summary>
	/// Applies the <c>--optimize-for</c> option.
	/// </summary>
	/// <param name="parsed">The arguments so far.</param>
	/// <param name="value">auto, text, graphics, text-and-graphics or photo.</param>
	/// <param name="index">The option's index.</param>
	/// <returns>The arguments, the next index, or why the value can't be used.</returns>
	private static (PrintArguments? Parsed, int NextIndex, string? Error) ApplyOptimizeFor(PrintArguments parsed, string? value, int index)
	{
		ContentOptimization? optimization = value switch
		{
			"auto"              => ContentOptimization.Auto,
			"text"              => ContentOptimization.Text,
			"graphics"          => ContentOptimization.Graphics,
			"text-and-graphics" => ContentOptimization.TextAndGraphics,
			"photo"             => ContentOptimization.Photo,
			_                   => null,
		};

		return optimization is null
			? (null, index, PrintArguments.Format(CliMessages.InvalidOptionValue, value, PrintArguments.OptimizeForOption))
			: (parsed with { Options = parsed.Options with { OptimizeFor = optimization.Value } }, index + 2, null);
	}

	/// <summary>
	/// Applies the <c>--darkness</c> option.
	/// </summary>
	/// <param name="parsed">The arguments so far.</param>
	/// <param name="value">-100 to 100.</param>
	/// <param name="index">The option's index.</param>
	/// <returns>The arguments, the next index, or why the value can't be used.</returns>
	private static (PrintArguments? Parsed, int NextIndex, string? Error) ApplyDarkness(PrintArguments parsed, string? value, int index)
	{
		bool isValid = int.TryParse(value, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out int darkness)
					   && darkness >= PrintOptions.MinimumDarkness
					   && darkness <= PrintOptions.MaximumDarkness;

		return isValid
			? (parsed with { Options = parsed.Options with { Darkness = darkness } }, index + 2, null)
			: (null, index, PrintArguments.Format(CliMessages.InvalidOptionValue, value, PrintArguments.DarknessOption));
	}

	/// <summary>
	/// Applies the <c>--print-speed</c> option.
	/// </summary>
	/// <param name="parsed">The arguments so far.</param>
	/// <param name="value">Millimetres per second, with a point for decimals.</param>
	/// <param name="index">The option's index.</param>
	/// <returns>The arguments, the next index, or why the value can't be used.</returns>
	private static (PrintArguments? Parsed, int NextIndex, string? Error) ApplyPrintSpeed(PrintArguments parsed, string? value, int index)
	{
		bool isValid = double.TryParse(value, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out double speed)
					   && speed >= PrintOptions.MinimumPrintSpeed
					   && speed <= PrintOptions.MaximumPrintSpeed;

		return isValid
			? (parsed with { Options = parsed.Options with { PrintSpeed = speed } }, index + 2, null)
			: (null, index, PrintArguments.Format(CliMessages.InvalidOptionValue, value, PrintArguments.PrintSpeedOption));
	}

	/// <summary>
	/// Applies the <c>--media-tracking</c> option.
	/// </summary>
	/// <param name="parsed">The arguments so far.</param>
	/// <param name="value">continuous, gap, mark or web.</param>
	/// <param name="index">The option's index.</param>
	/// <returns>The arguments, the next index, or why the value can't be used.</returns>
	private static (PrintArguments? Parsed, int NextIndex, string? Error) ApplyMediaTracking(PrintArguments parsed, string? value, int index)
	{
		MediaTracking? tracking = value switch
		{
			"continuous" => MediaTracking.Continuous,
			"gap"        => MediaTracking.Gap,
			"mark"       => MediaTracking.Mark,
			"web"        => MediaTracking.Web,
			_            => null,
		};

		return tracking is null
			? (null, index, PrintArguments.Format(CliMessages.InvalidOptionValue, value, PrintArguments.MediaTrackingOption))
			: (parsed with { Options = parsed.Options with { MediaTracking = tracking.Value } }, index + 2, null);
	}

	/// <summary>
	/// Applies the <c>--duplex</c> option.
	/// </summary>
	/// <param name="parsed">The arguments parsed so far.</param>
	/// <param name="value">The option value: one, long or short.</param>
	/// <param name="index">The position of the option.</param>
	/// <returns>The updated arguments (or <see langword="null"/> on error), the next position, and any error.</returns>
	private static (PrintArguments? Parsed, int NextIndex, string? Error) ApplyDuplex(PrintArguments parsed, string? value, int index)
	{
		DuplexMode? duplex = value switch
		{
			"one"   => DuplexMode.OneSided,
			"long"  => DuplexMode.LongEdge,
			"short" => DuplexMode.ShortEdge,
			_       => null,
		};

		if (duplex is null)
		{
			return (null, index, PrintArguments.Format(CliMessages.InvalidOptionValue, value, PrintArguments.DuplexOption));
		}

		return (parsed with { Options = parsed.Options with { Duplex = duplex.Value } }, index + 2, null);
	}

	/// <summary>
	/// Applies the <c>--color</c> option.
	/// </summary>
	/// <param name="parsed">The arguments parsed so far.</param>
	/// <param name="value">The option value: color, mono, auto or bw (black and white only).</param>
	/// <param name="index">The position of the option.</param>
	/// <returns>The updated arguments (or <see langword="null"/> on error), the next position, and any error.</returns>
	private static (PrintArguments? Parsed, int NextIndex, string? Error) ApplyColor(PrintArguments parsed, string? value, int index)
	{
		ColorMode? colorMode = value switch
		{
			"color" => ColorMode.Color,
			"mono"  => ColorMode.Monochrome,
			"auto"  => ColorMode.Auto,
			"bw"    => ColorMode.BiLevel,
			_       => null,
		};

		if (colorMode is null)
		{
			return (null, index, PrintArguments.Format(CliMessages.InvalidOptionValue, value, PrintArguments.ColorOption));
		}

		return (parsed with { Options = parsed.Options with { ColorMode = colorMode.Value } }, index + 2, null);
	}

	/// <summary>
	/// Applies the <c>--orientation</c> option.
	/// </summary>
	/// <param name="parsed">The arguments parsed so far.</param>
	/// <param name="value">The option value: portrait, landscape, reverse-landscape or reverse-portrait.</param>
	/// <param name="index">The position of the option.</param>
	/// <returns>The updated arguments (or <see langword="null"/> on error), the next position, and any error.</returns>
	private static (PrintArguments? Parsed, int NextIndex, string? Error) ApplyOrientation(PrintArguments parsed, string? value, int index)
	{
		PageOrientation? orientation = value switch
		{
			"portrait"          => PageOrientation.Portrait,
			"landscape"         => PageOrientation.Landscape,
			"reverse-landscape" => PageOrientation.ReverseLandscape,
			"reverse-portrait"  => PageOrientation.ReversePortrait,
			_                   => null,
		};

		if (orientation is null)
		{
			return (null, index, PrintArguments.Format(CliMessages.InvalidOptionValue, value, PrintArguments.OrientationOption));
		}

		return (parsed with { Options = parsed.Options with { Orientation = orientation.Value } }, index + 2, null);
	}

	/// <summary>
	/// Applies the <c>--pages</c> option: ranges such as <c>1-3,5</c>, counted from 1, in order and without
	/// overlapping.
	/// </summary>
	/// <param name="parsed">The arguments parsed so far.</param>
	/// <param name="value">The option value.</param>
	/// <param name="index">The position of the option.</param>
	/// <returns>The updated arguments (or <see langword="null"/> on error), the next position, and any error.</returns>
	private static (PrintArguments? Parsed, int NextIndex, string? Error) ApplyPages(PrintArguments parsed, string? value, int index)
	{
		List<PageRange> ranges = new List<PageRange>();

		foreach (string part in (value ?? string.Empty).Split(','))
		{
			string[] bounds = part.Split('-');

			if (bounds.Length is not (1 or 2)
				|| !int.TryParse(bounds[0], NumberStyles.None, CultureInfo.InvariantCulture, out int first)
				|| !int.TryParse(bounds[^1], NumberStyles.None, CultureInfo.InvariantCulture, out int last)
				|| first < 1
				|| last < first)
			{
				return (null, index, PrintArguments.Format(CliMessages.InvalidOptionValue, value, PrintArguments.PagesOption));
			}

			ranges.Add(new PageRange(first, last));
		}

		try
		{
			return (parsed with { Options = parsed.Options with { PageRanges = ranges } }, index + 2, null);
		}
		catch (ArgumentException)
		{
			// Ranges out of order or overlapping
			return (null, index, PrintArguments.Format(CliMessages.InvalidOptionValue, value, PrintArguments.PagesOption));
		}
	}

	/// <summary>
	/// Applies the <c>--quality</c> option.
	/// </summary>
	/// <param name="parsed">The arguments parsed so far.</param>
	/// <param name="value">The option value: draft, normal or high.</param>
	/// <param name="index">The position of the option.</param>
	/// <returns>The updated arguments (or <see langword="null"/> on error), the next position, and any error.</returns>
	private static (PrintArguments? Parsed, int NextIndex, string? Error) ApplyQuality(PrintArguments parsed, string? value, int index)
	{
		PrintQuality? quality = value switch
		{
			"draft"  => PrintQuality.Draft,
			"normal" => PrintQuality.Normal,
			"high"   => PrintQuality.High,
			_        => null,
		};

		if (quality is null)
		{
			return (null, index, PrintArguments.Format(CliMessages.InvalidOptionValue, value, PrintArguments.QualityOption));
		}

		return (parsed with { Options = parsed.Options with { Quality = quality.Value } }, index + 2, null);
	}

	/// <summary>
	/// Applies an <c>--option KEY=VALUE</c> option, adding to any given before.
	/// </summary>
	/// <param name="parsed">The arguments parsed so far.</param>
	/// <param name="value">The option value, such as <c>ipp:number-up=2</c>.</param>
	/// <param name="index">The position of the option.</param>
	/// <returns>The updated arguments (or <see langword="null"/> on error), the next position, and any error.</returns>
	private static (PrintArguments? Parsed, int NextIndex, string? Error) ApplyVendorOption(PrintArguments parsed, string? value, int index)
	{
		int separator = value?.IndexOf('=', StringComparison.Ordinal) ?? -1;

		if (value is null || separator <= 0)
		{
			return (null, index, PrintArguments.Format(CliMessages.InvalidOptionValue, value, PrintArguments.VendorOption));
		}

		Dictionary<string, string> vendorOptions = new Dictionary<string, string>(parsed.Options.VendorOptions, StringComparer.Ordinal)
		{
			[value[..separator]] = value[(separator + 1)..]
		};

		try
		{
			return (parsed with { Options = parsed.Options with { VendorOptions = vendorOptions } }, index + 2, null);
		}
		catch (ArgumentException exception)
		{
			// The key has no ipp:, cups: or windows: prefix
			return (null, index, exception.Message);
		}
	}

	/// <summary>
	/// Applies a <c>--ticket FILE</c> option: the file's text becomes the vendor option <c>windows:print-ticket</c>.
	/// </summary>
	/// <param name="parsed">The arguments parsed so far.</param>
	/// <param name="value">The file's path.</param>
	/// <param name="index">The position of the option.</param>
	/// <returns>The updated arguments (or <see langword="null"/> on error), the next position, and any error.</returns>
	private static (PrintArguments? Parsed, int NextIndex, string? Error) ApplyTicket(PrintArguments parsed, string? value, int index)
	{
		if (string.IsNullOrWhiteSpace(value) || !File.Exists(value))
		{
			return (null, index, PrintArguments.Format(CliMessages.InvalidOptionValue, value, PrintArguments.TicketOption));
		}

		Dictionary<string, string> vendorOptions = new Dictionary<string, string>(parsed.Options.VendorOptions, StringComparer.Ordinal)
		{
			[PrintArguments.PrintTicketKey] = File.ReadAllText(value)
		};

		return (parsed with { Options = parsed.Options with { VendorOptions = vendorOptions } }, index + 2, null);
	}

	/// <summary>
	/// Formats a message with the current culture.
	/// </summary>
	/// <param name="format">The composite format string.</param>
	/// <param name="arguments">The values to insert.</param>
	/// <returns>The formatted message.</returns>
	private static string Format(string format, params object?[] arguments)
	{
		return string.Format(CultureInfo.CurrentCulture, format, arguments);
	}
}
