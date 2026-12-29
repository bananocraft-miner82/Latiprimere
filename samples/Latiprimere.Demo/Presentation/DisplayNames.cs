using System.Globalization;
using Latiprimere.Demo.Resources;
using Latiprimere.Scanning;

namespace Latiprimere.Demo.Presentation;

/// <summary>
/// The words the demo shows for Latiprimere's values. A value it doesn't know, as the enums documented as able to
/// grow may gain, is shown as it is, never hidden.
/// </summary>
internal static class DisplayNames
{
	private const string MillimetreFormat = "0.#"; // Sizes to a tenth of a millimetre, without trailing zeros

	/// <summary>Names a printer's state.</summary>
	/// <param name="state">The state.</param>
	/// <returns>Its name.</returns>
	public static string For(PrinterState state)
	{
		return state switch
		{
			PrinterState.Idle => DemoStrings.StateIdle,
			PrinterState.Processing => DemoStrings.StateProcessing,
			PrinterState.Stopped => DemoStrings.StateStopped,
			PrinterState.Unknown => DemoStrings.StateUnknown,
			_ => state.ToString(),
		};
	}

	/// <summary>Names a scanner's state.</summary>
	/// <param name="state">The value.</param>
	/// <returns>Its name.</returns>
	public static string For(ScannerState state)
	{
		return state switch
		{
			ScannerState.Idle => DemoStrings.StateIdle,
			ScannerState.Processing => DemoStrings.ScanStateProcessing,
			ScannerState.Stopped => DemoStrings.StateStopped,
			ScannerState.Unknown => DemoStrings.StateUnknown,
			_ => state.ToString()
		};
	}

	/// <summary>Names a feeder's state.</summary>
	/// <param name="state">The value.</param>
	/// <returns>Its name.</returns>
	public static string For(ScanFeederState state)
	{
		return state switch
		{
			ScanFeederState.Empty => DemoStrings.ScanFeederEmpty,
			ScanFeederState.Loaded => DemoStrings.ScanFeederLoaded,
			ScanFeederState.Processing => DemoStrings.ScanStateProcessing,
			ScanFeederState.Jammed => DemoStrings.ScanFeederJammed,
			ScanFeederState.Unknown => DemoStrings.StateUnknown,
			_ => state.ToString()
		};
	}

	/// <summary>Names where a page is scanned from.</summary>
	/// <param name="source">The value.</param>
	/// <returns>Its name.</returns>
	public static string For(ScanSource source)
	{
		return source switch
		{
			ScanSource.Automatic => DemoStrings.ScanAutomatic,
			ScanSource.Flatbed => DemoStrings.ScanSourceGlass,
			ScanSource.Feeder => DemoStrings.ScanSourceFeeder,
			_ => source.ToString()
		};
	}

	/// <summary>Names the colours scanned.</summary>
	/// <param name="mode">The value.</param>
	/// <returns>Its name.</returns>
	public static string For(ScanColorMode mode)
	{
		return mode switch
		{
			ScanColorMode.Automatic => DemoStrings.ScanAutomatic,
			ScanColorMode.BlackAndWhite => DemoStrings.ScanBlackAndWhite,
			ScanColorMode.Grayscale => DemoStrings.ScanGrey,
			ScanColorMode.Color => DemoStrings.ColorModeColor,
			_ => mode.ToString()
		};
	}

	/// <summary>Names a colour mode.</summary>
	/// <param name="mode">The colour mode.</param>
	/// <returns>Its name.</returns>
	public static string For(ColorMode mode)
	{
		return mode switch
		{
			ColorMode.PrinterDefault => DemoStrings.PrinterDefault,
			ColorMode.Monochrome => DemoStrings.ColorModeMonochrome,
			ColorMode.Color => DemoStrings.ColorModeColor,
			ColorMode.Auto => DemoStrings.ColorModeAuto,
			ColorMode.BiLevel => DemoStrings.ColorModeBiLevel,
			_ => mode.ToString(),
		};
	}

	/// <summary>Names a duplex mode.</summary>
	/// <param name="mode">The duplex mode.</param>
	/// <returns>Its name.</returns>
	public static string For(DuplexMode mode)
	{
		return mode switch
		{
			DuplexMode.PrinterDefault => DemoStrings.PrinterDefault,
			DuplexMode.OneSided => DemoStrings.DuplexOneSided,
			DuplexMode.LongEdge => DemoStrings.DuplexLongEdge,
			DuplexMode.ShortEdge => DemoStrings.DuplexShortEdge,
			_ => mode.ToString(),
		};
	}

	/// <summary>Names an orientation.</summary>
	/// <param name="orientation">The orientation.</param>
	/// <returns>Its name.</returns>
	public static string For(PageOrientation orientation)
	{
		return orientation switch
		{
			PageOrientation.PrinterDefault => DemoStrings.PrinterDefault,
			PageOrientation.Portrait => DemoStrings.OrientationPortrait,
			PageOrientation.Landscape => DemoStrings.OrientationLandscape,
			PageOrientation.ReverseLandscape => DemoStrings.OrientationReverseLandscape,
			PageOrientation.ReversePortrait => DemoStrings.OrientationReversePortrait,
			_ => orientation.ToString(),
		};
	}

	/// <summary>Names a print quality.</summary>
	/// <param name="quality">The quality.</param>
	/// <returns>Its name.</returns>
	public static string For(PrintQuality quality)
	{
		return quality switch
		{
			PrintQuality.PrinterDefault => DemoStrings.PrinterDefault,
			PrintQuality.Draft => DemoStrings.QualityDraft,
			PrintQuality.Normal => DemoStrings.QualityNormal,
			PrintQuality.High => DemoStrings.QualityHigh,
			_ => quality.ToString(),
		};
	}

	/// <summary>Names a document format.</summary>
	/// <param name="format">The format.</param>
	/// <returns>Its name.</returns>
	public static string For(DocumentFormat format)
	{
		return format switch
		{
			DocumentFormat.Pdf => DemoStrings.DocumentPdf,
			DocumentFormat.Raw => DemoStrings.DocumentRaw,
			DocumentFormat.Jpeg => DemoStrings.DocumentJpeg,
			DocumentFormat.Png => DemoStrings.DocumentPng,
			DocumentFormat.Text => DemoStrings.DocumentText,
			_ => format.ToString(),
		};
	}

	/// <summary>Names a finishing.</summary>
	/// <param name="finishing">The finishing.</param>
	/// <returns>Its name.</returns>
	public static string For(Finishing finishing)
	{
		return finishing switch
		{
			Finishing.Staple => DemoStrings.FinishingStaple,
			Finishing.StapleTopLeft => DemoStrings.FinishingStapleTopLeft,
			Finishing.StapleBottomLeft => DemoStrings.FinishingStapleBottomLeft,
			Finishing.StapleTopRight => DemoStrings.FinishingStapleTopRight,
			Finishing.StapleBottomRight => DemoStrings.FinishingStapleBottomRight,
			Finishing.StapleDualLeft => DemoStrings.FinishingStapleDualLeft,
			Finishing.StapleDualTop => DemoStrings.FinishingStapleDualTop,
			Finishing.Punch => DemoStrings.FinishingPunch,
			Finishing.PunchDualLeft => DemoStrings.FinishingPunchDualLeft,
			Finishing.PunchDualTop => DemoStrings.FinishingPunchDualTop,
			Finishing.Fold => DemoStrings.FinishingFold,
			_ => finishing.ToString(),
		};
	}

	/// <summary>Names how an image is sized on the paper.</summary>
	/// <param name="scaling">The scaling.</param>
	/// <returns>Its name.</returns>
	public static string For(ScalingMode scaling)
	{
		return scaling switch
		{
			ScalingMode.PrinterDefault => DemoStrings.PrinterDefault,
			ScalingMode.Fit => DemoStrings.ScalingFit,
			ScalingMode.Fill => DemoStrings.ScalingFill,
			ScalingMode.None => DemoStrings.ScalingNone,
			_ => scaling.ToString(),
		};
	}

	/// <summary>Names a choice of banner pages.</summary>
	/// <param name="banner">The banner pages.</param>
	/// <returns>Its name.</returns>
	public static string For(BannerPages banner)
	{
		return banner switch
		{
			BannerPages.PrinterDefault => DemoStrings.PrinterDefault,
			BannerPages.None => DemoStrings.BannerNone,
			BannerPages.Start => DemoStrings.BannerStart,
			BannerPages.End => DemoStrings.BannerEnd,
			BannerPages.Both => DemoStrings.BannerBoth,
			_ => banner.ToString(),
		};
	}

	/// <summary>Names what a job's pages hold.</summary>
	/// <param name="optimization">The content.</param>
	/// <returns>Its name.</returns>
	public static string For(ContentOptimization optimization)
	{
		return optimization switch
		{
			ContentOptimization.PrinterDefault => DemoStrings.PrinterDefault,
			ContentOptimization.Auto => DemoStrings.OptimizeAuto,
			ContentOptimization.Text => DemoStrings.OptimizeText,
			ContentOptimization.Graphics => DemoStrings.OptimizeGraphics,
			ContentOptimization.TextAndGraphics => DemoStrings.OptimizeTextAndGraphics,
			ContentOptimization.Photo => DemoStrings.OptimizePhoto,
			_ => optimization.ToString(),
		};
	}

	/// <summary>Names how a label printer finds each label.</summary>
	/// <param name="tracking">The tracking.</param>
	/// <returns>Its name.</returns>
	public static string For(MediaTracking tracking)
	{
		return tracking switch
		{
			MediaTracking.PrinterDefault => DemoStrings.PrinterDefault,
			MediaTracking.Continuous => DemoStrings.TrackingContinuous,
			MediaTracking.Gap => DemoStrings.TrackingGap,
			MediaTracking.Mark => DemoStrings.TrackingMark,
			MediaTracking.Web => DemoStrings.TrackingWeb,
			_ => tracking.ToString(),
		};
	}

	/// <summary>Names a range of print speeds, or one speed.</summary>
	/// <param name="range">The range.</param>
	/// <returns>Its name, in millimetres per second.</returns>
	public static string For(PrintSpeedRange range)
	{
		ArgumentNullException.ThrowIfNull(range);

		string slowest = range.MinMillimetersPerSecond.ToString("0.##", CultureInfo.CurrentCulture);
		string fastest = range.MaxMillimetersPerSecond.ToString("0.##", CultureInfo.CurrentCulture);

		return slowest == fastest ? DemoStrings.FormatPrintSpeed(slowest) : DemoStrings.FormatPrintSpeedRange(slowest, fastest);
	}

	/// <summary>Names how a job stands: its state, or that it ended without anyone knowing how.</summary>
	/// <param name="status">The job's status.</param>
	/// <returns>The name.</returns>
	public static string For(PrintJobStatus status)
	{
		ArgumentNullException.ThrowIfNull(status);

		return status.IsEndUnknown ? DemoStrings.JobStateEndUnknown : DisplayNames.For(status.State);
	}

	/// <summary>Names a job's state.</summary>
	/// <param name="state">The state.</param>
	/// <returns>Its name.</returns>
	public static string For(PrintJobState state)
	{
		return state switch
		{
			PrintJobState.Pending => DemoStrings.JobStatePending,
			PrintJobState.Held => DemoStrings.JobStateHeld,
			PrintJobState.Processing => DemoStrings.JobStateProcessing,
			PrintJobState.Stopped => DemoStrings.JobStateStopped,
			PrintJobState.Canceled => DemoStrings.JobStateCanceled,
			PrintJobState.Aborted => DemoStrings.JobStateAborted,
			PrintJobState.Completed => DemoStrings.JobStateCompleted,
			PrintJobState.Unknown => DemoStrings.StateUnknown,
			_ => state.ToString(),
		};
	}

	/// <summary>Names a way a printer can identify itself.</summary>
	/// <param name="action">The action.</param>
	/// <returns>Its name.</returns>
	public static string For(IdentifyAction action)
	{
		return action switch
		{
			IdentifyAction.Display => DemoStrings.IdentifyDisplay,
			IdentifyAction.Flash => DemoStrings.IdentifyFlash,
			IdentifyAction.Sound => DemoStrings.IdentifySound,
			IdentifyAction.Speak => DemoStrings.IdentifySpeak,
			_ => action.ToString(),
		};
	}

	/// <summary>Names a kind of vendor option.</summary>
	/// <param name="kind">The kind.</param>
	/// <returns>Its name.</returns>
	public static string For(VendorOptionKind kind)
	{
		return kind switch
		{
			VendorOptionKind.Choice => DemoStrings.VendorKindChoice,
			VendorOptionKind.Number => DemoStrings.VendorKindNumber,
			VendorOptionKind.Text => DemoStrings.VendorKindText,
			_ => kind.ToString(),
		};
	}

	/// <summary>Names one print option, as <see cref="IPrinter.AppliedOptions"/> lists them.</summary>
	/// <param name="option">One flag.</param>
	/// <returns>The name of the <see cref="PrintOptions"/> property it stands for.</returns>
	public static string For(PrintOptionKinds option)
	{
		// The property names themselves, as the demo shows the API
		return option.ToString();
	}

	/// <summary>Says yes, no, or that the printer doesn't say.</summary>
	/// <param name="value">The value, or null when it isn't reported.</param>
	/// <returns>The words.</returns>
	public static string ForYesNo(bool? value)
	{
		return value switch
		{
			true => DemoStrings.Yes,
			false => DemoStrings.No,
			null => DemoStrings.NotReported,
		};
	}

	/// <summary>Gives a text, or says the printer doesn't report it.</summary>
	/// <param name="value">The text, or null or blank when it isn't reported.</param>
	/// <returns>The words.</returns>
	public static string OrNotReported(string? value)
	{
		return string.IsNullOrWhiteSpace(value) ? DemoStrings.NotReported : value;
	}

	/// <summary>Gives a length in millimetres, to a tenth.</summary>
	/// <param name="millimetres">The length.</param>
	/// <returns>The number, without its unit.</returns>
	public static string Millimetres(double millimetres)
	{
		return millimetres.ToString(DisplayNames.MillimetreFormat, CultureInfo.CurrentCulture);
	}

	/// <summary>Gives a size as width by height in millimetres.</summary>
	/// <param name="widthMillimetres">The width.</param>
	/// <param name="heightMillimetres">The height.</param>
	/// <returns>The words.</returns>
	public static string Size(double widthMillimetres, double heightMillimetres)
	{
		return DemoStrings.FormatSizeMillimetres(
			DisplayNames.Millimetres(widthMillimetres),
			DisplayNames.Millimetres(heightMillimetres));
	}

	/// <summary>Gives a paper size's margins, top, right, bottom and left.</summary>
	/// <param name="margins">The margins.</param>
	/// <returns>The words.</returns>
	public static string Margins(PageMargins margins)
	{
		ArgumentNullException.ThrowIfNull(margins);

		return DemoStrings.FormatMarginsMillimetres(
			DisplayNames.Millimetres(margins.TopMillimeters),
			DisplayNames.Millimetres(margins.RightMillimeters),
			DisplayNames.Millimetres(margins.BottomMillimeters),
			DisplayNames.Millimetres(margins.LeftMillimeters));
	}
}
