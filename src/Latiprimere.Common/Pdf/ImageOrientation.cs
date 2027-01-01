namespace Latiprimere;

/// <summary>
/// An image's EXIF orientation, turned into where its samples are drawn, shared with <c>Latiprimere.Documents</c>
/// (ADR 0047, ADR 0078 D7).
/// </summary>
internal static class ImageOrientation
{
	/// <summary>
	/// Says whether an image is stored on its side, so that its width is its height as shown.
	/// </summary>
	/// <param name="orientation">The orientation, as EXIF numbers it.</param>
	/// <returns>Whether it is.</returns>
	internal static bool IsSideways(int orientation)
	{
		return orientation is >= 5 and <= 8;
	}

	/// <summary>
	/// Gives how the stored image is turned or mirrored around its middle to show it, in pixels, which go down.
	/// </summary>
	/// <param name="orientation">The orientation, 1 to 8; any other value is taken as 1.</param>
	/// <returns>Where one step along a stored row goes, across and down, and then one step down a stored column.</returns>
	internal static (int RowX, int RowY, int ColumnX, int ColumnY) Turn(int orientation)
	{
		return orientation switch
		{
			2 => (-1, 0, 0, 1),
			3 => (-1, 0, 0, -1),
			4 => (1, 0, 0, -1),
			5 => (0, 1, 1, 0),
			6 => (0, 1, -1, 0),
			7 => (0, -1, -1, 0),
			8 => (0, -1, 1, 0),
			_ => (1, 0, 0, 1)
		};
	}

	/// <summary>
	/// Builds the matrix that draws the stored image into a rectangle as it is shown. EXIF's orientation says where
	/// the stored first row and first column go (EXIF 2.32, 4.6.5): 2 mirrors it, 3 turns it half round, 4 flips it,
	/// 5 mirrors it across its diagonal, 6 turns it a quarter clockwise, 7 across its other diagonal, and 8 a quarter
	/// anticlockwise.
	/// </summary>
	/// <param name="orientation">The orientation, 1 to 8; any other value is taken as 1.</param>
	/// <param name="x">The rectangle's left, in points.</param>
	/// <param name="y">Its bottom.</param>
	/// <param name="width">Its width, as shown.</param>
	/// <param name="height">Its height, as shown.</param>
	/// <returns>The matrix, mapping the unit square, its top edge the stored first row, to the rectangle.</returns>
	internal static PdfMatrix Matrix(int orientation, double x, double y, double width, double height)
	{
		// In the unit square u runs along the stored rows and v up from the stored last row to the first
		return orientation switch
		{
			2 => new PdfMatrix(-width, 0, 0, height, x + width, y),
			3 => new PdfMatrix(-width, 0, 0, -height, x + width, y + height),
			4 => new PdfMatrix(width, 0, 0, -height, x, y + height),
			5 => new PdfMatrix(0, -height, -width, 0, x + width, y + height),
			6 => new PdfMatrix(0, -height, width, 0, x, y + height),
			7 => new PdfMatrix(0, height, width, 0, x, y),
			8 => new PdfMatrix(0, height, -width, 0, x + width, y),
			_ => new PdfMatrix(width, 0, 0, height, x, y)
		};
	}
}
