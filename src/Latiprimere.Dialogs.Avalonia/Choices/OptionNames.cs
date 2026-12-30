using System.Globalization;
using Latiprimere.Dialogs.Avalonia.Resources;

namespace Latiprimere.Dialogs.Avalonia.Choices;

/// <summary>
/// The words the dialog shows for Latiprimere's settings and their values.
/// </summary>
internal static class OptionNames
{
	/// <summary>Up to two decimals, without trailing zeros.</summary>
	private const string DecimalFormat = "0.##";

	/// <summary>
	/// Names a setting.
	/// </summary>
	/// <param name="kind">The setting.</param>
	/// <returns>Its name; a setting added later is given as it is.</returns>
	public static string GetTitle(PrintOptionKinds kind)
	{
		return kind switch
		{
			PrintOptionKinds.Copies => DialogStrings.OptionCopies,
			PrintOptionKinds.Collate => DialogStrings.OptionCollate,
			PrintOptionKinds.PageRanges => DialogStrings.OptionPages,
			PrintOptionKinds.MediaSize => DialogStrings.OptionPaper,
			PrintOptionKinds.Orientation => DialogStrings.OptionOrientation,
			PrintOptionKinds.ColorMode => DialogStrings.OptionColor,
			PrintOptionKinds.Duplex => DialogStrings.OptionSides,
			PrintOptionKinds.InputTray => DialogStrings.OptionTray,
			PrintOptionKinds.MediaType => DialogStrings.OptionPaperType,
			PrintOptionKinds.Quality => DialogStrings.OptionQuality,
			PrintOptionKinds.Resolution => DialogStrings.OptionResolution,
			PrintOptionKinds.PagesPerSheet => DialogStrings.OptionPagesPerSheet,
			PrintOptionKinds.Booklet => DialogStrings.OptionBooklet,
			PrintOptionKinds.Borderless => DialogStrings.OptionBorderless,
			PrintOptionKinds.Scaling => DialogStrings.OptionScaling,
			PrintOptionKinds.Finishings => DialogStrings.OptionFinishings,
			PrintOptionKinds.OutputBin => DialogStrings.OptionOutputBin,
			PrintOptionKinds.ReleasePin => DialogStrings.OptionReleasePin,
			PrintOptionKinds.AccountId => DialogStrings.OptionAccountId,
			PrintOptionKinds.AccountingUserId => DialogStrings.OptionAccountingUserId,
			PrintOptionKinds.BannerPages => DialogStrings.OptionBannerPages,
			PrintOptionKinds.OptimizeFor => DialogStrings.OptionOptimizeFor,
			PrintOptionKinds.Hold => DialogStrings.OptionHold,
			PrintOptionKinds.Priority => DialogStrings.OptionPriority,
			PrintOptionKinds.Darkness => DialogStrings.OptionDarkness,
			PrintOptionKinds.PrintSpeed => DialogStrings.OptionPrintSpeed,
			PrintOptionKinds.MediaTracking => DialogStrings.OptionMediaTracking,
			PrintOptionKinds.VendorOptions => DialogStrings.OptionVendorOptions,
			PrintOptionKinds.OutputFile => DialogStrings.OptionOutputFile,
			_ => kind.ToString()
		};
	}

	/// <summary>
	/// Names several settings, as a list.
	/// </summary>
	/// <param name="kinds">The settings.</param>
	/// <returns>Their names, separated by commas.</returns>
	public static string GetTitles(PrintOptionKinds kinds)
	{
		return string.Join(", ", Enum.GetValues<PrintOptionKinds>()
			.Where(kind => kind != PrintOptionKinds.None && kinds.HasFlag(kind))
			.Select(OptionNames.GetTitle));
	}

	/// <summary>
	/// Names the printer's default, saying what it is where that is known.
	/// </summary>
	/// <param name="name">What it is, or <see langword="null"/> if the printer doesn't say.</param>
	/// <returns>The words, such as "Printer's default (A4)".</returns>
	public static string NamePrinterDefault(string? name)
	{
		return string.IsNullOrEmpty(name) ? DialogStrings.PrinterDefault : DialogStrings.FormatPrinterDefaultNamed(name);
	}

	/// <summary>
	/// Names a way to collate copies.
	/// </summary>
	/// <param name="isCollated">Whether each copy is printed whole before the next.</param>
	/// <returns>Its name.</returns>
	public static string GetCollateName(bool isCollated)
	{
		return isCollated ? DialogStrings.CollateOn : DialogStrings.CollateOff;
	}

	/// <summary>
	/// Says what whole numbers a setting takes.
	/// </summary>
	/// <param name="title">The setting's name.</param>
	/// <param name="min">The smallest, or <see langword="null"/> if there is no limit.</param>
	/// <param name="max">The largest, or <see langword="null"/> if there is no limit.</param>
	/// <returns>The words.</returns>
	public static string DescribeLimits(string title, long? min, long? max)
	{
		return (min, max) switch
		{
			(long smallest, long largest) => DialogStrings.FormatProblemWholeNumber(title, smallest, largest),
			(long smallest, null) => DialogStrings.FormatProblemWholeNumberMin(title, smallest),
			(null, long largest) => DialogStrings.FormatProblemWholeNumberMax(title, largest),
			_ => DialogStrings.FormatProblemWholeNumberAny(title)
		};
	}

	/// <summary>
	/// Names an orientation.
	/// </summary>
	/// <param name="orientation">The value.</param>
	/// <returns>Its name; a value added later is given as it is.</returns>
	public static string GetName(PageOrientation orientation)
	{
		return orientation switch
		{
			PageOrientation.Portrait => DialogStrings.OrientationPortrait,
			PageOrientation.Landscape => DialogStrings.OrientationLandscape,
			PageOrientation.ReverseLandscape => DialogStrings.OrientationReverseLandscape,
			PageOrientation.ReversePortrait => DialogStrings.OrientationReversePortrait,
			_ => orientation.ToString()
		};
	}

	/// <summary>
	/// Names a colour mode.
	/// </summary>
	/// <param name="mode">The value.</param>
	/// <returns>Its name; a value added later is given as it is.</returns>
	public static string GetName(ColorMode mode)
	{
		return mode switch
		{
			ColorMode.Color => DialogStrings.ColorColor,
			ColorMode.Monochrome => DialogStrings.ColorMonochrome,
			ColorMode.Auto => DialogStrings.ColorAuto,
			ColorMode.BiLevel => DialogStrings.ColorBiLevel,
			_ => mode.ToString()
		};
	}

	/// <summary>
	/// Names a one- or two-sided mode.
	/// </summary>
	/// <param name="mode">The value.</param>
	/// <returns>Its name; a value added later is given as it is.</returns>
	public static string GetName(DuplexMode mode)
	{
		return mode switch
		{
			DuplexMode.OneSided => DialogStrings.SidesOne,
			DuplexMode.LongEdge => DialogStrings.SidesLongEdge,
			DuplexMode.ShortEdge => DialogStrings.SidesShortEdge,
			_ => mode.ToString()
		};
	}

	/// <summary>
	/// Names a print quality.
	/// </summary>
	/// <param name="quality">The value.</param>
	/// <returns>Its name; a value added later is given as it is.</returns>
	public static string GetName(PrintQuality quality)
	{
		return quality switch
		{
			PrintQuality.Draft => DialogStrings.QualityDraft,
			PrintQuality.Normal => DialogStrings.QualityNormal,
			PrintQuality.High => DialogStrings.QualityHigh,
			_ => quality.ToString()
		};
	}

	/// <summary>
	/// Names how an image is sized on the paper.
	/// </summary>
	/// <param name="scaling">The value.</param>
	/// <returns>Its name; a value added later is given as it is.</returns>
	public static string GetName(ScalingMode scaling)
	{
		return scaling switch
		{
			ScalingMode.Fit => DialogStrings.ScalingFit,
			ScalingMode.Fill => DialogStrings.ScalingFill,
			ScalingMode.None => DialogStrings.ScalingNone,
			_ => scaling.ToString()
		};
	}

	/// <summary>
	/// Names a finishing.
	/// </summary>
	/// <param name="finishing">The value.</param>
	/// <returns>Its name; a value added later is given as it is.</returns>
	public static string GetName(Finishing finishing)
	{
		return finishing switch
		{
			Finishing.Staple => DialogStrings.FinishingStaple,
			Finishing.StapleTopLeft => DialogStrings.FinishingStapleTopLeft,
			Finishing.StapleBottomLeft => DialogStrings.FinishingStapleBottomLeft,
			Finishing.StapleTopRight => DialogStrings.FinishingStapleTopRight,
			Finishing.StapleBottomRight => DialogStrings.FinishingStapleBottomRight,
			Finishing.StapleDualLeft => DialogStrings.FinishingStapleDualLeft,
			Finishing.StapleDualTop => DialogStrings.FinishingStapleDualTop,
			Finishing.Punch => DialogStrings.FinishingPunch,
			Finishing.PunchDualLeft => DialogStrings.FinishingPunchDualLeft,
			Finishing.PunchDualTop => DialogStrings.FinishingPunchDualTop,
			Finishing.Fold => DialogStrings.FinishingFold,
			_ => finishing.ToString()
		};
	}

	/// <summary>
	/// Names a choice of banner pages.
	/// </summary>
	/// <param name="banners">The value.</param>
	/// <returns>Its name; a value added later is given as it is.</returns>
	public static string GetName(BannerPages banners)
	{
		return banners switch
		{
			BannerPages.None => DialogStrings.BannerNone,
			BannerPages.Start => DialogStrings.BannerStart,
			BannerPages.End => DialogStrings.BannerEnd,
			BannerPages.Both => DialogStrings.BannerBoth,
			_ => banners.ToString()
		};
	}

	/// <summary>
	/// Names what the pages hold.
	/// </summary>
	/// <param name="content">The value.</param>
	/// <returns>Its name; a value added later is given as it is.</returns>
	public static string GetName(ContentOptimization content)
	{
		return content switch
		{
			ContentOptimization.Auto => DialogStrings.OptimizeAuto,
			ContentOptimization.Text => DialogStrings.OptimizeText,
			ContentOptimization.Graphics => DialogStrings.OptimizeGraphics,
			ContentOptimization.TextAndGraphics => DialogStrings.OptimizeTextAndGraphics,
			ContentOptimization.Photo => DialogStrings.OptimizePhoto,
			_ => content.ToString()
		};
	}

	/// <summary>
	/// Names how a label printer finds each label.
	/// </summary>
	/// <param name="tracking">The value.</param>
	/// <returns>Its name; a value added later is given as it is.</returns>
	public static string GetName(MediaTracking tracking)
	{
		return tracking switch
		{
			MediaTracking.Continuous => DialogStrings.TrackingContinuous,
			MediaTracking.Gap => DialogStrings.TrackingGap,
			MediaTracking.Mark => DialogStrings.TrackingMark,
			MediaTracking.Web => DialogStrings.TrackingWeb,
			_ => tracking.ToString()
		};
	}

	/// <summary>
	/// Names a resolution.
	/// </summary>
	/// <param name="resolution">The value.</param>
	/// <returns>Its name, in dots per inch.</returns>
	public static string GetName(PrintResolution resolution)
	{
		return DialogStrings.FormatResolutionDpi(resolution);
	}

	/// <summary>
	/// Names a range of speeds, or one speed.
	/// </summary>
	/// <param name="range">The range.</param>
	/// <returns>Its name, in millimetres per second.</returns>
	public static string GetName(PrintSpeedRange range)
	{
		ArgumentNullException.ThrowIfNull(range);

		string slowest = range.MinMillimetersPerSecond.ToString(OptionNames.DecimalFormat, CultureInfo.CurrentCulture);
		string fastest = range.MaxMillimetersPerSecond.ToString(OptionNames.DecimalFormat, CultureInfo.CurrentCulture);

		return slowest == fastest ? DialogStrings.FormatSpeedOne(slowest) : DialogStrings.FormatSpeedRange(slowest, fastest);
	}
}
