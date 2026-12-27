namespace Latiprimere;

/// <summary>
/// Lengths on paper, converted one way in every library, so a preview is laid out to the same numbers as the printout.
/// </summary>
/// <remarks>
/// Millimetres become points by dividing by 25.4 before multiplying by 72, as the raster encoder and the preview
/// always have: it gives inch-based paper, such as Letter's 612 by 792, exactly, where multiplying first doesn't.
/// </remarks>
internal static class Units
{
	/// <summary>
	/// The millimetres in an inch.
	/// </summary>
	internal const double MillimetresPerInch = 25.4;

	/// <summary>
	/// The centimetres in an inch, for resolutions given in dots per centimetre.
	/// </summary>
	internal const double CentimetresPerInch = 2.54;

	/// <summary>
	/// The points in an inch, PDF's unit and the preview's.
	/// </summary>
	internal const double PointsPerInch = 72;

	/// <summary>
	/// The hundredths of a millimetre in a millimetre, IPP's unit of paper size and print speed: a double, so a whole
	/// number of hundredths divided by it gives millimetres, not a whole number of them.
	/// </summary>
	internal const double HundredthsPerMillimetre = 100;

	/// <summary>
	/// The hundredths of a millimetre in an inch.
	/// </summary>
	internal const int HundredthsPerInch = 2540;

	/// <summary>
	/// Converts a length from millimetres to points.
	/// </summary>
	/// <param name="millimetres">The length.</param>
	/// <returns>The points.</returns>
	internal static double MillimetresToPoints(double millimetres)
	{
		return millimetres / Units.MillimetresPerInch * Units.PointsPerInch;
	}

	/// <summary>
	/// Converts a length from points to millimetres.
	/// </summary>
	/// <param name="points">The length.</param>
	/// <returns>The millimetres.</returns>
	internal static double PointsToMillimetres(double points)
	{
		return points / Units.PointsPerInch * Units.MillimetresPerInch;
	}

	/// <summary>
	/// Converts a length from millimetres to dots at a resolution.
	/// </summary>
	/// <param name="millimetres">The length.</param>
	/// <param name="dpi">The dots per inch.</param>
	/// <returns>The dots, unrounded.</returns>
	internal static double MillimetresToDots(double millimetres, double dpi)
	{
		return millimetres * dpi / Units.MillimetresPerInch;
	}

	/// <summary>
	/// Converts a length from points to dots at a resolution.
	/// </summary>
	/// <param name="points">The length.</param>
	/// <param name="dpi">The dots per inch.</param>
	/// <returns>The dots, unrounded.</returns>
	internal static double PointsToDots(double points, double dpi)
	{
		return points / Units.PointsPerInch * dpi;
	}

	/// <summary>
	/// Converts a length from dots at a resolution to points.
	/// </summary>
	/// <param name="dots">The length.</param>
	/// <param name="dpi">The dots per inch.</param>
	/// <returns>The points.</returns>
	internal static double DotsToPoints(double dots, double dpi)
	{
		return dots * Units.PointsPerInch / dpi;
	}

	/// <summary>
	/// Converts millimetres, or millimetres per second, to the whole hundredths IPP sends, rounded half away from zero.
	/// </summary>
	/// <param name="millimetres">The length or speed.</param>
	/// <returns>The hundredths, as a whole number not yet cast, so a caller that compares them can't overflow.</returns>
	internal static double ToHundredths(double millimetres)
	{
		return Math.Round(millimetres * Units.HundredthsPerMillimetre, MidpointRounding.AwayFromZero);
	}

	/// <summary>
	/// Converts IPP's hundredths of a millimetre to millimetres.
	/// </summary>
	/// <param name="hundredths">The hundredths.</param>
	/// <returns>The millimetres.</returns>
	internal static double HundredthsToMillimetres(double hundredths)
	{
		return hundredths / Units.HundredthsPerMillimetre;
	}
}
