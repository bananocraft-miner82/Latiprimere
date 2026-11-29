namespace Latiprimere.Ipp.Documents;

/// <summary>
/// The printer's margins as Latiprimere's own layouts keep them, in points (ADR 0061).
/// </summary>
/// <remarks>
/// Margins are given for the paper in portrait, and which way a printer turns a landscape page onto it differs. So
/// each layout keeps the larger of each pair of opposite margins, on both sides, swapped for a landscape page:
/// content centred within them prints whichever way the page is turned.
/// </remarks>
internal static class PrinterMarginsLayout
{
	private const double PointsPerMillimetre = 72 / 25.4;

	/// <summary>
	/// Gives the margins to keep across and down a page.
	/// </summary>
	/// <param name="margins">The printer's margins for the paper, or <see langword="null"/> if not known.</param>
	/// <param name="landscape">Whether the page is landscape.</param>
	/// <returns>The margin on the left and right, and at the top and bottom, in points; zero when not
	/// known.</returns>
	internal static (double Across, double Down) ToPoints(PageMargins? margins, bool landscape)
	{
		if (margins is null)
		{
			return (0, 0);
		}

		double sides = Math.Max(margins.LeftMillimeters, margins.RightMillimeters) * PrinterMarginsLayout.PointsPerMillimetre;
		double ends = Math.Max(margins.TopMillimeters, margins.BottomMillimeters) * PrinterMarginsLayout.PointsPerMillimetre;

		return landscape ? (ends, sides) : (sides, ends);
	}
}
