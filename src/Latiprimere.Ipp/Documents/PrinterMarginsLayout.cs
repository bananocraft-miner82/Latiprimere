namespace Latiprimere.Ipp.Documents;

/// <summary>
/// The printer's margins as Latiprimere's own layouts keep them, in points, and whether a printer's margins can be
/// believed at all (ADR 0061).
/// </summary>
/// <remarks>
/// Margins are given for the paper in portrait, and which way a printer turns a landscape page onto it differs. So
/// each layout keeps the larger of each pair of opposite margins, on both sides, swapped for a landscape page:
/// content centred within them prints whichever way the page is turned.
/// </remarks>
internal static class PrinterMarginsLayout
{
	/// <summary>The most of a page's width or height a layout gives to one margin, so some of it is always left.</summary>
	internal const double MostOfPage = 0.45;

	private const double PointsPerMillimetre = 72 / 25.4;

	/// <summary>
	/// Checks that a printer's margins could be those of the paper: none is negative or not a number, and each pair
	/// of opposite margins leaves some of the paper between them.
	/// </summary>
	/// <param name="margins">The margins.</param>
	/// <param name="paper">The paper they are for.</param>
	/// <returns>Whether they leave room to print.</returns>
	internal static bool LeavesRoom(PageMargins margins, MediaSize paper)
	{
		ArgumentNullException.ThrowIfNull(margins);
		ArgumentNullException.ThrowIfNull(paper);

		double[] sides = [margins.TopMillimeters, margins.BottomMillimeters, margins.LeftMillimeters, margins.RightMillimeters];

		return sides.All(side => double.IsFinite(side) && side >= 0)
			&& margins.LeftMillimeters + margins.RightMillimeters < paper.WidthMillimeters
			&& margins.TopMillimeters + margins.BottomMillimeters < paper.HeightMillimeters;
	}

	/// <summary>
	/// Gives the margins to keep across and down a page, each at most <see cref="MostOfPage"/> of the page, however
	/// large the printer says they are.
	/// </summary>
	/// <param name="margins">The printer's margins for the paper, or <see langword="null"/> if not known.</param>
	/// <param name="landscape">Whether the page is landscape.</param>
	/// <param name="pageWidth">The page's width in points, as laid out.</param>
	/// <param name="pageHeight">Its height in points.</param>
	/// <returns>The margin on the left and right, and at the top and bottom, in points; zero when not
	/// known.</returns>
	internal static (double Across, double Down) ToPoints(PageMargins? margins, bool landscape, double pageWidth, double pageHeight)
	{
		if (margins is null)
		{
			return (0, 0);
		}

		double sides = Math.Max(margins.LeftMillimeters, margins.RightMillimeters) * PrinterMarginsLayout.PointsPerMillimetre;
		double ends = Math.Max(margins.TopMillimeters, margins.BottomMillimeters) * PrinterMarginsLayout.PointsPerMillimetre;
		(double across, double down) = landscape ? (ends, sides) : (sides, ends);

		return
		(
			PrinterMarginsLayout.Limit(across, pageWidth),
			PrinterMarginsLayout.Limit(down, pageHeight)
		);
	}

	/// <summary>
	/// Keeps one margin to a number between zero and <see cref="MostOfPage"/> of the page.
	/// </summary>
	/// <param name="margin">The margin, in points.</param>
	/// <param name="page">The page's length that way, in points.</param>
	/// <returns>The margin kept.</returns>
	private static double Limit(double margin, double page)
	{
		return double.IsFinite(margin) ? Math.Clamp(margin, 0, Math.Max(0, page) * PrinterMarginsLayout.MostOfPage) : 0;
	}
}
