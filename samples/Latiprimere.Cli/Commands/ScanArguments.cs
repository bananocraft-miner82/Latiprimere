using System.Globalization;
using Latiprimere.Cli.Resources;
using Latiprimere.Scanning;

namespace Latiprimere.Cli.Commands;

/// <summary>
/// The parsed arguments of the <c>scan</c> command.
/// </summary>
internal sealed record ScanArguments
{
	/// <summary>Option: the glass or the feeder.</summary>
	private const string SourceOption = "--source";

	/// <summary>Option: both sides of each sheet in the feeder.</summary>
	private const string TwoSidedOption = "--two-sided";

	/// <summary>Option: colour, grey, or black and white.</summary>
	private const string ColorOption = "--color";

	/// <summary>Option: dots per inch.</summary>
	private const string ResolutionOption = "--resolution";

	/// <summary>Option: the paper's size, by PWG name.</summary>
	private const string PaperOption = "--paper";

	/// <summary>Option: the PDF the scanner makes itself.</summary>
	private const string ScannerPdfOption = "--scanner-pdf";

	/// <summary>What a path ends with to be one PDF rather than a folder.</summary>
	private const string PdfExtension = ".pdf";

	/// <summary>Gets the ID of the scanner.</summary>
	public required string ScannerId { get; init; }

	/// <summary>Gets the PDF to write, or the folder to write each page to.</summary>
	public required string OutputPath { get; init; }

	/// <summary>Gets how to scan.</summary>
	public ScanOptions Options { get; init; } = ScanOptions.Default;

	/// <summary>Gets a value indicating whether everything goes in one PDF.</summary>
	public bool IsPdf
	{
		get
		{
			return this.OutputPath.EndsWith(ScanArguments.PdfExtension, StringComparison.OrdinalIgnoreCase);
		}
	}

	/// <summary>
	/// Parses the arguments that follow <c>scan</c>.
	/// </summary>
	/// <param name="arguments">The arguments.</param>
	/// <param name="error">Describes the problem when parsing fails.</param>
	/// <returns>The parsed arguments, or <see langword="null"/> if they are invalid.</returns>
	internal static ScanArguments? Parse(string[] arguments, out string? error)
	{
		error = null;

		if (arguments.Length < 2)
		{
			error = CliMessages.MissingScanArguments;

			return null;
		}

		ScanOptions? options = ScanOptions.Default;
		int index = 2;

		while (options is not null && index < arguments.Length)
		{
			string option = arguments[index++];

			if (option is ScanArguments.TwoSidedOption or ScanArguments.ScannerPdfOption)
			{
				options = option == ScanArguments.TwoSidedOption ? options with { Duplex = true } : options with { Format = ScanFormat.Pdf };
				continue;
			}

			string? value = index < arguments.Length ? arguments[index++] : null;
			options = ScanArguments.ApplyOption(options, option, value, out error);
		}

		return options is null ? null : new ScanArguments { ScannerId = arguments[0], OutputPath = arguments[1], Options = options };
	}

	/// <summary>
	/// Applies an option that has a value.
	/// </summary>
	/// <param name="options">The options so far.</param>
	/// <param name="option">The option.</param>
	/// <param name="value">Its value, or <see langword="null"/> if none follows it.</param>
	/// <param name="error">Describes the problem, or <see langword="null"/>.</param>
	/// <returns>The options with it, or <see langword="null"/> if it can't be used.</returns>
	private static ScanOptions? ApplyOption(ScanOptions options, string option, string? value, out string? error)
	{
		ScanOptions? applied = (option, value) switch
		{
			(ScanArguments.SourceOption, "glass")  => options with { Source = ScanSource.Flatbed },
			(ScanArguments.SourceOption, "feeder") => options with { Source = ScanSource.Feeder },
			(ScanArguments.ColorOption, "color")   => options with { ColorMode = ScanColorMode.Color },
			(ScanArguments.ColorOption, "gray")    => options with { ColorMode = ScanColorMode.Grayscale },
			(ScanArguments.ColorOption, "bw")      => options with { ColorMode = ScanColorMode.BlackAndWhite },
			(ScanArguments.ResolutionOption, not null) when int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out int resolution) && resolution > 0
												   => options with { Resolution = resolution },
			(ScanArguments.PaperOption, not null) when MediaSize.FromPwgName(value) is MediaSize size
												   => options with { MediaSize = size },
			_                                      => null
		};

		bool isKnown = option is ScanArguments.SourceOption or ScanArguments.ColorOption or ScanArguments.ResolutionOption or ScanArguments.PaperOption;

		error = applied is not null ? null
			: isKnown ? CliMessages.FormatScanOptionInvalid(option, value)
			: CliMessages.FormatUnknownOption(option);

		return applied;
	}
}
