using Latiprimere.Rendering;

namespace Latiprimere.Ipp.Raster;

/// <summary>
/// Places several pages on each sheet (ADR 0083): the grid of columns and rows, the pages upright or turned a quarter,
/// that gives them the most room. Raster jobs, the Windows spooler and the preview use it, so they can't differ.
/// </summary>
/// <remarks>
/// <para>
/// <b>The grid</b> is chosen once for a job, from its first page: every grid of columns and rows with room for the
/// pages and no empty row, with the pages upright on the sheet or turned a quarter, top to the left, is tried. The one
/// giving the largest pages wins, then the one with fewest empty cells, then the upright one. Two pages on a portrait
/// sheet are turned and side by side as the sheet is read; four are two rows of two, upright.
/// </para>
/// <para>
/// <b>Order</b> is left to right, then top to bottom, as the sheet is read: with the pages turned, the sheet is read
/// turned a quarter clockwise, so the first page is at the bottom of the sheet.
/// </para>
/// <para>
/// <b>Each page</b> is fitted in its cell as a page is on paper: shrunk if it is larger, never enlarged, and centred.
/// </para>
/// </remarks>
internal sealed class SheetLayout
{
	/// <summary>
	/// Initialises a new instance of the <see cref="SheetLayout"/> class.
	/// </summary>
	/// <param name="sheet">The sheet's size, as the pages are placed on it.</param>
	/// <param name="pagesPerSheet">The pages on each sheet.</param>
	/// <param name="columns">The columns, as the sheet is read.</param>
	/// <param name="rows">The rows, as the sheet is read.</param>
	/// <param name="isTurned">Whether the pages are turned a quarter on the sheet, top to the left.</param>
	private SheetLayout(PageSize sheet, int pagesPerSheet, int columns, int rows, bool isTurned)
	{
		this.Sheet = sheet;
		this.PagesPerSheet = pagesPerSheet;
		this.Columns = columns;
		this.Rows = rows;
		this.IsTurned = isTurned;
	}

	/// <summary>Gets the sheet's size, as the pages are placed on it.</summary>
	internal PageSize Sheet { get; }

	/// <summary>Gets the pages on each sheet.</summary>
	internal int PagesPerSheet { get; }

	/// <summary>Gets the columns, as the sheet is read.</summary>
	internal int Columns { get; }

	/// <summary>Gets the rows, as the sheet is read.</summary>
	internal int Rows { get; }

	/// <summary>Gets a value indicating whether the pages are turned a quarter on the sheet, top to the left.</summary>
	internal bool IsTurned { get; }

	/// <summary>
	/// Gets the sheet's size for a job: the paper's, turned when the job's orientation asks for the other shape, so a
	/// landscape job's sheet is landscape, as a single page's would be.
	/// </summary>
	/// <param name="paper">The paper's size, as it is fed.</param>
	/// <param name="orientation">The job's orientation.</param>
	/// <returns>The sheet's size.</returns>
	internal static PageSize GetSheetSize(PageSize paper, PageOrientation orientation)
	{
		bool wantsLandscape = orientation switch
		{
			PageOrientation.Landscape or PageOrientation.ReverseLandscape => true,
			PageOrientation.Portrait or PageOrientation.ReversePortrait => false,
			_ => paper.IsLandscape,
		};

		return wantsLandscape == paper.IsLandscape ? paper : new PageSize(paper.HeightPoints, paper.WidthPoints);
	}

	/// <summary>
	/// Lays out a booklet's side: two pages side by side, on the sheet read in landscape, turned a quarter where the
	/// paper is portrait (ADR 0084).
	/// </summary>
	/// <param name="sheet">The paper, as it is fed.</param>
	/// <returns>The layout.</returns>
	internal static SheetLayout ForBooklet(PageSize sheet)
	{
		return new SheetLayout(sheet, pagesPerSheet: 2, columns: 2, rows: 1, isTurned: !sheet.IsLandscape);
	}

	/// <summary>
	/// Chooses the grid for a job.
	/// </summary>
	/// <param name="sheet">The sheet's size.</param>
	/// <param name="page">The job's first page's size, which the grid is chosen for.</param>
	/// <param name="pagesPerSheet">The pages on each sheet, at least 1.</param>
	/// <returns>The layout.</returns>
	internal static SheetLayout Choose(PageSize sheet, PageSize page, int pagesPerSheet)
	{
		ArgumentOutOfRangeException.ThrowIfLessThan(pagesPerSheet, 1);

		SheetLayout? best = null;
		double bestScale = -1;
		int bestEmpty = int.MaxValue;

		// Upright first, so a tie keeps the pages upright
		foreach (bool isTurned in (ReadOnlySpan<bool>)[false, true])
		{
			(double frameWidth, double frameHeight) = isTurned
				? (sheet.HeightPoints, sheet.WidthPoints)
				: (sheet.WidthPoints, sheet.HeightPoints);

			for (int columns = 1; columns <= pagesPerSheet; columns++)
			{
				// As few rows as hold the pages, so none is empty
				int rows = (pagesPerSheet + columns - 1) / columns;

				if ((columns - 1) * rows >= pagesPerSheet)
				{
					// An empty column: fewer columns hold the same rows
					continue;
				}

				double scale = SheetLayout.FitScale(page, frameWidth / columns, frameHeight / rows);
				int empty = (columns * rows) - pagesPerSheet;
				bool isBetter = scale > bestScale + 1e-9 || (Math.Abs(scale - bestScale) <= 1e-9 && empty < bestEmpty);

				if (isBetter)
				{
					best = new SheetLayout(sheet, pagesPerSheet, columns, rows, isTurned);
					bestScale = scale;
					bestEmpty = empty;
				}
			}
		}

		return best!;
	}

	/// <summary>
	/// Works out where a page sits on the sheet, in points from the sheet's top left, as the sheet is placed.
	/// </summary>
	/// <param name="slot">The page's place on its sheet, from 0, in reading order.</param>
	/// <param name="page">The page's size.</param>
	/// <returns>The page's rectangle, the size of the page once turned, and how far it is turned.</returns>
	internal (double X, double Y, double Width, double Height, RasterRotation Rotation) Place(int slot, PageSize page)
	{
		ArgumentOutOfRangeException.ThrowIfNegative(slot);
		ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(slot, this.PagesPerSheet);

		// The cell as the sheet is read
		(double frameWidth, double frameHeight) = this.IsTurned
			? (this.Sheet.HeightPoints, this.Sheet.WidthPoints)
			: (this.Sheet.WidthPoints, this.Sheet.HeightPoints);

		double cellWidth = frameWidth / this.Columns;
		double cellHeight = frameHeight / this.Rows;
		double scale = SheetLayout.FitScale(page, cellWidth, cellHeight);
		double width = page.WidthPoints * scale;
		double height = page.HeightPoints * scale;
		double x = ((slot % this.Columns) * cellWidth) + ((cellWidth - width) / 2);
		double y = ((slot / this.Columns) * cellHeight) + ((cellHeight - height) / 2);

		if (!this.IsTurned)
		{
			return (x, y, width, height, RasterRotation.None);
		}

		// Read turned a quarter clockwise: back on the sheet, the reader's left is the sheet's bottom
		return (y, this.Sheet.HeightPoints - x - width, height, width, RasterRotation.Counterclockwise90);
	}

	/// <summary>
	/// Works out how much a page is scaled to fit a cell: shrunk if larger, never enlarged.
	/// </summary>
	/// <param name="page">The page's size.</param>
	/// <param name="cellWidth">The cell's width, in points.</param>
	/// <param name="cellHeight">The cell's height, in points.</param>
	/// <returns>The scale, at most 1.</returns>
	private static double FitScale(PageSize page, double cellWidth, double cellHeight)
	{
		return Math.Min(1.0, Math.Min(cellWidth / page.WidthPoints, cellHeight / page.HeightPoints));
	}
}
