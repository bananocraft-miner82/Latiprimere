namespace Latiprimere;

/// <summary>
/// The print speeds a printer takes, in millimetres per second, for <see cref="PrintOptions.PrintSpeed"/>. A printer
/// with one speed lists a range from it to itself.
/// </summary>
public sealed record PrintSpeedRange
{
	/// <summary>Gets the slowest speed, in millimetres per second.</summary>
	public required double MinMillimetersPerSecond { get; init; }

	/// <summary>Gets the fastest speed, in millimetres per second.</summary>
	public required double MaxMillimetersPerSecond { get; init; }

	/// <summary>
	/// Checks whether a speed is inside the range, as it is sent: rounded to the nearest hundredth of a millimetre per
	/// second, halves away from zero, as IPP's <c>print-speed</c> carries it.
	/// </summary>
	/// <param name="millimetersPerSecond">The speed.</param>
	/// <returns><see langword="true"/> if the printer takes it, as a job setting
	/// <see cref="PrintOptions.PrintSpeed"/> to it is checked; <see langword="false"/> for NaN.</returns>
	public bool Contains(double millimetersPerSecond)
	{
		double sent = PrintSpeedRange.ToHundredths(millimetersPerSecond);

		return sent >= PrintSpeedRange.ToHundredths(this.MinMillimetersPerSecond)
			   && sent <= PrintSpeedRange.ToHundredths(this.MaxMillimetersPerSecond);
	}

	/// <summary>
	/// Rounds a speed to the hundredths of a millimetre per second it is sent as.
	/// </summary>
	/// <param name="millimetersPerSecond">The speed.</param>
	/// <returns>The hundredths.</returns>
	private static double ToHundredths(double millimetersPerSecond)
	{
		return Math.Round(millimetersPerSecond * 100, MidpointRounding.AwayFromZero);
	}
}
