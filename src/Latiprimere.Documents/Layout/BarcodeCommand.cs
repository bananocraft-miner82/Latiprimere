using Latiprimere.Documents.Barcodes;

namespace Latiprimere.Documents.Layout;

/// <summary>
/// A barcode's bars or modules, without its quiet zone or its human-readable line. Kept as one command, rather than a
/// rectangle for each bar, so a page drawn in a printer's dots can place the whole symbol on them (ADR 0090, D2).
/// </summary>
/// <param name="Symbol">The symbol.</param>
/// <param name="X">The left of its first module.</param>
/// <param name="Y">The top of its first row.</param>
/// <param name="Module">A module's width.</param>
/// <param name="RowHeight">Each row's height: a linear symbol's bars', or a two-dimensional symbol's rows'.</param>
internal sealed record BarcodeCommand(BarcodeSymbol Symbol, double X, double Y, double Module, double RowHeight) : DrawCommand
{
	/// <inheritdoc/>
	public override DrawCommand MovedDown(double dy)
	{
		return this with { Y = this.Y + dy };
	}

	/// <summary>
	/// Gives the rectangles that draw the symbol: each run of dark modules in a row as one.
	/// </summary>
	/// <returns>The rectangles, row by row, left to right.</returns>
	public IEnumerable<FillCommand> ToFills()
	{
		for (int row = 0; row < this.Symbol.Rows; row++)
		{
			for (int column = 0; column < this.Symbol.Columns;)
			{
				if (!this.Symbol.IsDark(row, column))
				{
					column++;
					continue;
				}

				int start = column;

				while (column < this.Symbol.Columns && this.Symbol.IsDark(row, column))
				{
					column++;
				}

				yield return new FillCommand(this.X + (start * this.Module), this.Y + (row * this.RowHeight), (column - start) * this.Module, this.RowHeight, Color.Black);
			}
		}
	}
}
