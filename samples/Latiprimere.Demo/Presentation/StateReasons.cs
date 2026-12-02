using Latiprimere.Demo.Resources;

namespace Latiprimere.Demo.Presentation;

/// <summary>
/// Reads a printer's state reasons: how serious each is, and what the common ones mean, as the guide "Print options
/// and jobs" lists them, with a few more that CUPS and the Windows spooler give.
/// </summary>
internal static class StateReasons
{
	private const string ErrorSuffix = "-error";     // Stops printing
	private const string WarningSuffix = "-warning"; // Needs attention soon
	private const string ReportSuffix = "-report";   // For information

	/// <summary>
	/// Describes one reason.
	/// </summary>
	/// <param name="keyword">The IPP keyword, as <see cref="PrinterStatus.StateReasons"/> gives it.</param>
	/// <returns>Its severity and meaning.</returns>
	public static StateReason Describe(string keyword)
	{
		ArgumentNullException.ThrowIfNull(keyword);

		// The severity is the keyword's suffix; what's left says what happened
		(ReasonSeverity severity, string name) = keyword switch
		{
			_ when keyword.EndsWith(StateReasons.ErrorSuffix, StringComparison.Ordinal)
				=> (ReasonSeverity.Error, keyword[..^StateReasons.ErrorSuffix.Length]),
			_ when keyword.EndsWith(StateReasons.WarningSuffix, StringComparison.Ordinal)
				=> (ReasonSeverity.Warning, keyword[..^StateReasons.WarningSuffix.Length]),
			_ when keyword.EndsWith(StateReasons.ReportSuffix, StringComparison.Ordinal)
				=> (ReasonSeverity.Report, keyword[..^StateReasons.ReportSuffix.Length]),
			_ => (ReasonSeverity.Information, keyword),
		};

		return new StateReason(keyword, severity, StateReasons.Meaning(name) ?? keyword);
	}

	/// <summary>
	/// Gives what a reason means, without its suffix.
	/// </summary>
	/// <param name="name">The keyword without its suffix.</param>
	/// <returns>The meaning, or null when the demo doesn't know the keyword.</returns>
	private static string? Meaning(string name)
	{
		return name switch
		{
			"media-empty" => DemoStrings.ReasonMediaEmpty,
			"media-needed" => DemoStrings.ReasonMediaNeeded,
			"media-low" => DemoStrings.ReasonMediaLow,
			"media-jam" => DemoStrings.ReasonMediaJam,
			"toner-low" => DemoStrings.ReasonTonerLow,
			"toner-empty" => DemoStrings.ReasonTonerEmpty,
			"marker-supply-low" => DemoStrings.ReasonMarkerSupplyLow,
			"marker-supply-empty" => DemoStrings.ReasonMarkerSupplyEmpty,
			"marker-waste-almost-full" => DemoStrings.ReasonMarkerWasteAlmostFull,
			"marker-waste-full" => DemoStrings.ReasonMarkerWasteFull,
			"door-open" => DemoStrings.ReasonDoorOpen,
			"cover-open" => DemoStrings.ReasonCoverOpen,
			"input-tray-missing" => DemoStrings.ReasonInputTrayMissing,
			"output-area-almost-full" => DemoStrings.ReasonOutputAreaAlmostFull,
			"output-area-full" => DemoStrings.ReasonOutputAreaFull,
			"offline" => DemoStrings.ReasonOffline,
			"paused" => DemoStrings.ReasonPaused,
			"moving-to-paused" => DemoStrings.ReasonMovingToPaused,
			"connecting-to-device" => DemoStrings.ReasonConnectingToDevice,
			"timed-out" => DemoStrings.ReasonTimedOut,
			"shutdown" => DemoStrings.ReasonShutdown,
			"interpreter-resource-unavailable" => DemoStrings.ReasonInterpreterResourceUnavailable,
			"other" => DemoStrings.ReasonOther,
			_ => null,
		};
	}
}
