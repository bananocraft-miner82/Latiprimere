using System.Collections;
using System.Globalization;
using Latiprimere.Demo.Resources;

namespace Latiprimere.Demo.Diagnostics;

/// <summary>
/// How the Diagnostics page writes times, durations and the values telemetry carries.
/// </summary>
internal static class DiagnosticsText
{
	/// <summary>
	/// Writes a time of day to the millisecond, in local time.
	/// </summary>
	/// <param name="time">The time.</param>
	/// <returns>The text, such as <c>18:42:07.315</c>.</returns>
	public static string FormatTime(DateTimeOffset time)
	{
		return time.ToLocalTime().ToString("HH:mm:ss.fff", CultureInfo.CurrentCulture);
	}

	/// <summary>
	/// Writes a duration in milliseconds, or seconds when it is long.
	/// </summary>
	/// <param name="duration">The duration.</param>
	/// <returns>The text, such as <c>42 ms</c> or <c>1.25 s</c>.</returns>
	public static string FormatDuration(TimeSpan duration)
	{
		return duration.TotalSeconds >= 1
			? DemoStrings.FormatDiagnosticsSeconds(duration.TotalSeconds.ToString("0.##", CultureInfo.CurrentCulture))
			: DemoStrings.FormatDiagnosticsMilliseconds(duration.TotalMilliseconds.ToString("0.#", CultureInfo.CurrentCulture));
	}

	/// <summary>
	/// Writes a number a metric gave, with no more decimals than it needs.
	/// </summary>
	/// <param name="value">The number.</param>
	/// <returns>The text.</returns>
	public static string FormatNumber(double value)
	{
		return value.ToString("0.###", CultureInfo.CurrentCulture);
	}

	/// <summary>
	/// Writes a value a span, an event, a measurement or a health check carried: text as it is, numbers and
	/// yes-or-no in the invariant culture, as telemetry has them, a supply as its name, kind and level, and a list as
	/// its items.
	/// </summary>
	/// <param name="value">The value, or null.</param>
	/// <returns>The text.</returns>
	public static string FormatValue(object? value)
	{
		return value switch
		{
			null => string.Empty,
			string text => text,
			bool flag => flag ? "true" : "false",
			PrinterSupply supply => DiagnosticsText.FormatSupply(supply),
			IFormattable formattable => formattable.ToString(null, CultureInfo.InvariantCulture),
			IEnumerable items => string.Join("; ", items.Cast<object?>().Select(DiagnosticsText.FormatValue)),
			_ => value.ToString() ?? string.Empty,
		};
	}

	/// <summary>
	/// Writes a supply, as a health check's data carries it.
	/// </summary>
	/// <param name="supply">The supply.</param>
	/// <returns>The text, such as <c>Black ink (ink): 40%</c>.</returns>
	private static string FormatSupply(PrinterSupply supply)
	{
		return supply.Level is int level
			? DemoStrings.FormatDiagnosticsSupply(supply.Name, supply.Type, level)
			: DemoStrings.FormatDiagnosticsSupplyUnknown(supply.Name, supply.Type);
	}
}
