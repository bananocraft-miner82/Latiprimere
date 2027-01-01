using Latiprimere.Rendering;

namespace Latiprimere.Preview;

/// <summary>
/// Turns a sheet whose pages lie on their side, as two to a sheet do on portrait paper, so they can be read on a screen.
/// Paper is turned by hand, a file isn't.
/// </summary>
internal static class UprightSheet
{
	/// <summary>
	/// Turns a sheet so its pages are upright, if they are all turned the same way.
	/// </summary>
	/// <param name="sheet">The sheet, as it prints.</param>
	/// <returns>The sheet turned, or as it was.</returns>
	public static PdfSheet Turn(PdfSheet sheet)
	{
		ArgumentNullException.ThrowIfNull(sheet);

		RasterRotation[] turns = [.. sheet.Placements.Select(placement => placement.Rotation).Distinct()];

		if (turns.Length != 1 || turns[0] == RasterRotation.None)
		{
			return sheet;
		}

		PageSize size = sheet.Size;
		bool isQuarter = turns[0] != RasterRotation.Half;

		return new PdfSheet
		{
			Size = isQuarter ? new PageSize(size.HeightPoints, size.WidthPoints) : size,
			Placements = [.. sheet.Placements.Select(placement => UprightSheet.TurnBack(placement, size))]
		};
	}

	/// <summary>
	/// Works out where a page goes once its sheet is turned back by as much as the page is turned.
	/// </summary>
	/// <param name="placement">Where it was.</param>
	/// <param name="size">The sheet's size, before it is turned.</param>
	/// <returns>Where it goes, upright.</returns>
	private static PdfPlacement TurnBack(PdfPlacement placement, PageSize size)
	{
		double right = size.WidthPoints - placement.X - placement.Width;    // Between it and the sheet's right edge
		double below = size.HeightPoints - placement.Y - placement.Height;  // And its bottom edge

		return placement.Rotation switch
		{
			RasterRotation.Clockwise90        => new PdfPlacement(placement.PageIndex, placement.Y, right, placement.Height, placement.Width),
			RasterRotation.Counterclockwise90 => new PdfPlacement(placement.PageIndex, below, placement.X, placement.Height, placement.Width),
			_                                 => new PdfPlacement(placement.PageIndex, right, below, placement.Width, placement.Height)
		};
	}
}
