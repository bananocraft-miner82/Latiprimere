namespace Latiprimere.Documents.Barcodes;

/// <summary>
/// A barcode as modules: a linear symbol's one row of bars and spaces, or a two-dimensional symbol's rows, with the
/// quiet zone its symbology needs around it (ADR 0078, D8). Drawn as filled rectangles in whole multiples of the
/// module width, so it scans from any printer; stage 3 can draw the same modules as raster.
/// </summary>
/// <param name="Columns">The modules across, without the quiet zone.</param>
/// <param name="Rows">The rows of modules; 1 for a linear symbol.</param>
/// <param name="Modules">Each module, row by row, <see langword="true"/> for a dark one.</param>
/// <param name="RowHeight">Each row's height in module widths: 1 for a matrix, 3 for PDF417, and unused for a linear
/// symbol, whose bars are as tall as asked.</param>
/// <param name="QuietZone">The light modules each side needs, left, top, right and bottom.</param>
/// <param name="Text">The human-readable line under a linear symbol, or <see langword="null"/> for none.</param>
internal sealed record BarcodeSymbol(int Columns, int Rows, bool[] Modules, int RowHeight, (int Left, int Top, int Right, int Bottom) QuietZone, string? Text)
{
	/// <summary>
	/// Gets a value indicating whether the symbol is linear, one row of bars.
	/// </summary>
	public bool IsLinear
	{
		get
		{
			return this.RowHeight == 0;
		}
	}

	/// <summary>
	/// Gets whether a module is dark.
	/// </summary>
	/// <param name="row">Its row.</param>
	/// <param name="column">Its column.</param>
	/// <returns><see langword="true"/> for a dark module.</returns>
	public bool IsDark(int row, int column)
	{
		return this.Modules[(row * this.Columns) + column];
	}

	/// <summary>
	/// Makes a linear symbol from its bars' and spaces' widths, the first a bar.
	/// </summary>
	/// <param name="widths">The widths, in modules.</param>
	/// <param name="quietLeft">The quiet zone on the left, in modules.</param>
	/// <param name="quietRight">The quiet zone on the right.</param>
	/// <param name="text">The human-readable line.</param>
	/// <returns>The symbol.</returns>
	public static BarcodeSymbol Linear(IEnumerable<int> widths, int quietLeft, int quietRight, string text)
	{
		List<bool> modules = new List<bool>();
		bool bar = true;

		foreach (int width in widths)
		{
			modules.AddRange(Enumerable.Repeat(bar, width));
			bar = !bar;
		}

		return new BarcodeSymbol(modules.Count, 1, [.. modules], 0, (quietLeft, 0, quietRight, 0), text);
	}
}
