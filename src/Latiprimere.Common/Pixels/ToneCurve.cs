namespace Latiprimere;

/// <summary>
/// What each shade becomes when a page is made brighter or given more contrast (ADR 0103).
/// </summary>
internal static class ToneCurve
{
	/// <summary>How many shades there are.</summary>
	private const int Shades = 256;

	/// <summary>The lightest shade.</summary>
	private const double Lightest = Shades - 1;

	/// <summary>
	/// Makes the curve.
	/// </summary>
	/// <param name="brightness">From -100 to 100, where 0 changes nothing. At either end, mid-grey becomes black or white.</param>
	/// <param name="contrast">From -100, where all is mid-grey, to 100, where all but mid-grey is black or white.</param>
	/// <returns>The new shade for each of the 256, or <see langword="null"/> if none changes.</returns>
	public static byte[]? Create(int brightness, int contrast)
	{
		if (brightness == 0 && contrast == 0)
		{
			return null;
		}

		// Shades further from the middle are moved more. Brightness comes first, so with much contrast it decides which
		// shades go black and which white
		double shift = brightness / (2.0 * PageAdjustments.MaxTone);
		double slope = Math.Tan(((double)contrast / PageAdjustments.MaxTone + 1) * Math.PI / 4);
		byte[] curve = new byte[ToneCurve.Shades];

		for (int shade = 0; shade < curve.Length; shade++)
		{
			double made = (((shade / ToneCurve.Lightest) - 0.5 + shift) * slope) + 0.5;
			curve[shade] = (byte)Math.Round(Math.Clamp(made, 0, 1) * ToneCurve.Lightest);
		}

		return curve;
	}
}
