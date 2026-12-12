namespace Latiprimere.Documents.Designer.Editing;

/// <summary>
/// The kinds of element the toolbox inserts (ADR 0081, D7).
/// </summary>
internal enum NewElementKind
{
	/// <summary>Text.</summary>
	Text = 0,

	/// <summary>An image, from the model.</summary>
	Image = 1,

	/// <summary>A barcode.</summary>
	Barcode = 2,

	/// <summary>A line across.</summary>
	Line = 3,

	/// <summary>A box.</summary>
	Box = 4,

	/// <summary>An ellipse.</summary>
	Ellipse = 5,

	/// <summary>Empty space.</summary>
	Spacer = 6,

	/// <summary>A page break.</summary>
	PageBreak = 7,

	/// <summary>A column of elements, one under another.</summary>
	Column = 8,

	/// <summary>A row of elements, side by side.</summary>
	Row = 9,

	/// <summary>Elements on top of one another.</summary>
	Layers = 10,

	/// <summary>Items placed at a position.</summary>
	Absolute = 11,

	/// <summary>A table.</summary>
	Table = 12,
}
