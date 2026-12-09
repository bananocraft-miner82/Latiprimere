namespace Latiprimere.Demo.Presentation;

/// <summary>
/// Turns what a number box holds into the whole number it shows.
/// </summary>
internal static class WholeNumbers
{
	/// <summary>
	/// Rounds a number box's value as its <c>FormatString="0"</c> shows it, halves away from zero, so a typed 50.7
	/// is sent as the 51 on screen rather than cut to 50.
	/// </summary>
	/// <param name="value">The box's value.</param>
	/// <returns>The whole number shown.</returns>
	public static int ToWhole(decimal value)
	{
		return (int)Math.Round(value, MidpointRounding.AwayFromZero);
	}
}
