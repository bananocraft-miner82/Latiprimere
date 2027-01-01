using Latiprimere.Rendering;

namespace Latiprimere.Ipp.Raster;

/// <summary>
/// Lays a PDF's pages out on the job's paper, turned and shrunk to fit as a raster job's are, and keeps them as a PDF:
/// for a print system that turns pages but doesn't shrink them, as macOS's CUPS doesn't (ADR 0067).
/// </summary>
internal static class TurnedSheets
{
	private const int UnitsPerPoint = 100; // How finely pages are placed

	/// <summary>
	/// Makes a PDF with a sheet of paper for each page, the page turned on it.
	/// </summary>
	/// <param name="rasterizer">Reads the pages' sizes.</param>
	/// <param name="composer">Places the pages.</param>
	/// <param name="pdf">The document, read from its start.</param>
	/// <param name="paper">The paper, as it is fed.</param>
	/// <param name="orientation">How the pages are turned.</param>
	/// <param name="cancellationToken">Cancels it.</param>
	/// <returns>The new PDF, from its start, which the caller disposes; or <see langword="null"/> when the document has
	/// no pages.</returns>
	/// <exception cref="PrintException">The document can't be read, or a new one can't be made of it, as when it is
	/// protected.</exception>
	/// <exception cref="OperationCanceledException">The token was cancelled.</exception>
	internal static MemoryStream? Make
	(
		IPdfRasterizer    rasterizer,
		IPdfComposer      composer,
		MemoryStream      pdf,
		MediaSize         paper,
		PageOrientation   orientation,
		CancellationToken cancellationToken
	)
	{
		PageSize size = new PageSize(Units.MillimetresToPoints(paper.WidthMillimeters), Units.MillimetresToPoints(paper.HeightMillimeters));
		PdfSheet[] sheets;

		// Read twice, for the pages' sizes and then for the pages
		pdf.Position = 0;

		using (IRasterDocument document = rasterizer.Open(pdf))
		{
			sheets = [.. Enumerable.Range(0, document.PageCount).Select(page => TurnedSheets.Place(page, document.GetPageSize(page), size, orientation))];
		}

		if (sheets.Length == 0)
		{
			return null;
		}

		cancellationToken.ThrowIfCancellationRequested();
		pdf.Position = 0;
		MemoryStream made = new MemoryStream();

		try
		{
			composer.Compose(PrintContent.FromPdf(pdf), sheets, made, cancellationToken: cancellationToken);
			made.Position = 0;

			return made;
		}
		catch
		{
			made.Dispose();

			throw;
		}
	}

	/// <summary>
	/// Places a page on its sheet.
	/// </summary>
	/// <param name="pageIndex">The page, from 0.</param>
	/// <param name="page">Its size.</param>
	/// <param name="paper">The paper's size, as it is fed.</param>
	/// <param name="orientation">How the page is turned.</param>
	/// <returns>The sheet.</returns>
	private static PdfSheet Place(int pageIndex, PageSize page, PageSize paper, PageOrientation orientation)
	{
		(RasterRotation rotation, int x, int y, int width, int height) = PagePlacement.Place
		(
			page,
			orientation,
			(int)Math.Round(paper.WidthPoints * TurnedSheets.UnitsPerPoint),
			(int)Math.Round(paper.HeightPoints * TurnedSheets.UnitsPerPoint),
			Units.PointsPerInch * TurnedSheets.UnitsPerPoint
		);

		return new PdfSheet
		{
			Size = paper,
			Placements =
			[
				new PdfPlacement
				(
					pageIndex,
					(double)x / TurnedSheets.UnitsPerPoint,
					(double)y / TurnedSheets.UnitsPerPoint,
					(double)width / TurnedSheets.UnitsPerPoint,
					(double)height / TurnedSheets.UnitsPerPoint,
					rotation
				)
			]
		};
	}
}
