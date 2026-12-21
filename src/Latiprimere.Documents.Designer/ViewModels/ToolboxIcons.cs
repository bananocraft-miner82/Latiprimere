namespace Latiprimere.Documents.Designer.ViewModels;

/// <summary>
/// The toolbox's icons (ADR 0081, D7 as amended on 2026-12-18), as path data on a 24 by 24 grid, filled in the
/// theme's text colour, so they're sharp at any scale, follow light, dark and high contrast, and bring no image files
/// or icon licences. <c>F0</c> fills by the even-odd rule, so a shape inside another is a hole.
/// </summary>
internal static class ToolboxIcons
{
	/// <summary>Text: a letter T.</summary>
	public const string Text = "M4,4 H20 V8.5 H18 V6.5 H13.25 V17.5 H15.5 V20 H8.5 V17.5 H10.75 V6.5 H6 V8.5 H4 Z";

	/// <summary>An image: a frame with hills and the sun.</summary>
	public const string Image = "F0 M3,4 H21 V20 H3 Z M5,6 V18 H19 V6 Z "
		+ "M6,17 L10,11 L13,15 L15,12.5 L18,17 Z "
		+ "M17.5,8.75 A1.75,1.75 0 1 0 14,8.75 A1.75,1.75 0 1 0 17.5,8.75 Z";

	/// <summary>A barcode: bars of different widths.</summary>
	public const string Barcode = "M3,5 H4.5 V19 H3 Z M6,5 H7 V19 H6 Z M8.5,5 H11 V19 H8.5 Z M12.5,5 H13.5 V19 H12.5 Z "
		+ "M15,5 H17.5 V19 H15 Z M19,5 H19.75 V19 H19 Z M20.5,5 H21 V19 H20.5 Z";

	/// <summary>A table: a heading row and four cells.</summary>
	public const string Table = "F0 M3,4 H21 V20 H3 Z M5,9 V12.5 H11 V9 Z M13,9 V12.5 H19 V9 Z M5,14.5 V18 H11 V14.5 Z M13,14.5 V18 H19 V14.5 Z";

	/// <summary>A line across.</summary>
	public const string Line = "M3,11 H21 V13 H3 Z";

	/// <summary>A box: a rectangle's outline.</summary>
	public const string Box = "F0 M4,5 H20 V19 H4 Z M6,7 V17 H18 V7 Z";

	/// <summary>An ellipse's outline.</summary>
	public const string Ellipse = "F0 M3,12 A9,7 0 1 1 21,12 A9,7 0 1 1 3,12 Z M5,12 A7,5 0 1 0 19,12 A7,5 0 1 0 5,12 Z";

	/// <summary>A column: three bars one under another.</summary>
	public const string Column = "M4,4 H20 V8 H4 Z M4,10 H20 V14 H4 Z M4,16 H20 V20 H4 Z";

	/// <summary>A row: three bars side by side.</summary>
	public const string Row = "M3,5 H8 V19 H3 Z M9.5,5 H14.5 V19 H9.5 Z M16,5 H21 V19 H16 Z";

	/// <summary>Layers: one square on top of another.</summary>
	public const string Layers = "F0 M8,3 H21 V16 H8 Z M10,5 V14 H19 V5 Z M3,8 H6.5 V10 H5 V19 H14 V17.5 H16 V21 H3 Z";

	/// <summary>Placed items: a frame with two items at their places.</summary>
	public const string Absolute = "F0 M3,3 H21 V21 H3 Z M5,5 V19 H19 V5 Z M7,7 H12 V11 H7 Z M13,13 H17 V17 H13 Z";

	/// <summary>A spacer: an arrow up and down between two edges.</summary>
	public const string Spacer = "M4,3 H20 V5 H4 Z M4,19 H20 V21 H4 Z M12,6.5 L15.5,10 H13 V14 H15.5 L12,17.5 L8.5,14 H11 V10 H8.5 Z";

	/// <summary>A page break: the foot of one page and the head of the next, with a dashed line between.</summary>
	public const string PageBreak = "M5,2 H19 V9 H17 V4 H7 V9 H5 Z M5,15 H7 V20 H17 V15 H19 V22 H5 Z "
		+ "M2,11 H5 V13 H2 Z M7,11 H10.5 V13 H7 Z M13.5,11 H17 V13 H13.5 Z M19,11 H22 V13 H19 Z";
}
