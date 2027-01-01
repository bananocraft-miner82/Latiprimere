using System.Runtime.InteropServices;

namespace Latiprimere.Rendering.Pdfium.Interop;

/// <summary>
/// FS_MATRIX: where a point of a page goes, x' = Ax + Cy + E and y' = Bx + Dy + F, both from the bottom left.
/// </summary>
/// <param name="A">How much of x goes across.</param>
/// <param name="B">How much of x goes up.</param>
/// <param name="C">How much of y goes across.</param>
/// <param name="D">How much of y goes up.</param>
/// <param name="E">How far everything moves across.</param>
/// <param name="F">How far everything moves up.</param>
[StructLayout(LayoutKind.Sequential)]
internal readonly record struct PdfiumMatrix(float A, float B, float C, float D, float E, float F)
{
	/// <summary>
	/// Makes the matrix that puts a page where a placement says.
	/// </summary>
	/// <param name="page">The page's size.</param>
	/// <param name="placement">Where it goes, from the sheet's top left.</param>
	/// <param name="sheetHeight">The sheet's height, as PDF measures from the bottom.</param>
	/// <returns>The matrix.</returns>
	internal static PdfiumMatrix Create(PageSize page, PdfPlacement placement, double sheetHeight)
	{
		double left = placement.X;
		double bottom = sheetHeight - placement.Y - placement.Height;
		double right = left + placement.Width;
		double top = bottom + placement.Height;

		// Turned a quarter, the page's width runs up or down the sheet
		return placement.Rotation switch
		{
			RasterRotation.Clockwise90        => PdfiumMatrix.Create(0, -placement.Height / page.WidthPoints, placement.Width / page.HeightPoints, 0, left, top),
			RasterRotation.Half               => PdfiumMatrix.Create(-placement.Width / page.WidthPoints, 0, 0, -placement.Height / page.HeightPoints, right, top),
			RasterRotation.Counterclockwise90 => PdfiumMatrix.Create(0, placement.Height / page.WidthPoints, -placement.Width / page.HeightPoints, 0, right, bottom),
			_                                 => PdfiumMatrix.Create(placement.Width / page.WidthPoints, 0, 0, placement.Height / page.HeightPoints, left, bottom)
		};
	}

	/// <summary>
	/// Makes a matrix of numbers as precise as PDFium keeps them.
	/// </summary>
	/// <param name="a">How much of x goes across.</param>
	/// <param name="b">How much of x goes up.</param>
	/// <param name="c">How much of y goes across.</param>
	/// <param name="d">How much of y goes up.</param>
	/// <param name="e">How far everything moves across.</param>
	/// <param name="f">How far everything moves up.</param>
	/// <returns>The matrix.</returns>
	private static PdfiumMatrix Create(double a, double b, double c, double d, double e, double f)
	{
		return new PdfiumMatrix((float)a, (float)b, (float)c, (float)d, (float)e, (float)f);
	}
}
