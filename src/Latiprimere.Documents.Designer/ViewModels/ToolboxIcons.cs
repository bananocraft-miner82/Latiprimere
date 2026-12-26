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

	/// <summary>A page number: a page with a number sign at its foot.</summary>
	public const string PageNumber = "F0 M5,2 H19 V22 H5 Z M7,4 V20 H17 V4 Z "
		+ "M9.75,10 H11 V11.75 H13 V10 H14.25 V11.75 H15.5 V13 H14.25 V15 H15.5 V16.25 H14.25 V18 H13 V16.25 H11 V18 H9.75 V16.25 H8.5 V15 H9.75 V13 H8.5 V11.75 H9.75 Z "
		+ "M11,13 V15 H13 V13 Z";

	/// <summary>A line across.</summary>
	public const string Line = "M3,11 H21 V13 H3 Z";

	/// <summary>A box: a rectangle's outline.</summary>
	public const string Box = "F0 M4,5 H20 V19 H4 Z M6,7 V17 H18 V7 Z";

	/// <summary>An ellipse's outline.</summary>
	public const string Ellipse = "F0 M3,12 A9,7 0 1 1 21,12 A9,7 0 1 1 3,12 Z M5,12 A7,5 0 1 0 19,12 A7,5 0 1 0 5,12 Z";

	/// <summary>A panel: a frame with items of different shapes in it.</summary>
	public const string Panel = "F0 M3,3 H21 V21 H3 Z M5,5 V19 H19 V5 Z M7,7 H17 V10.5 H7 Z M7,12.5 H11 V17 H7 Z M13,12.5 H17 V17 H13 Z";

	/// <summary>A spacer: an arrow up and down between two edges.</summary>
	public const string Spacer = "M4,3 H20 V5 H4 Z M4,19 H20 V21 H4 Z M12,6.5 L15.5,10 H13 V14 H15.5 L12,17.5 L8.5,14 H11 V10 H8.5 Z";

	/// <summary>A page break: the foot of one page and the head of the next, with a dashed line between.</summary>
	public const string PageBreak = "M5,2 H19 V9 H17 V4 H7 V9 H5 Z M5,15 H7 V20 H17 V15 H19 V22 H5 Z "
		+ "M2,11 H5 V13 H2 Z M7,11 H10.5 V13 H7 Z M13.5,11 H17 V13 H13.5 Z M19,11 H22 V13 H19 Z";

	/// <summary>A heading: a letter H.</summary>
	public const string Heading = "M4,4 H7 V10.5 H17 V4 H20 V20 H17 V13.5 H7 V20 H4 Z";

	/// <summary>A label and its value: a heavy bar with a longer, lighter one beside it, twice.</summary>
	public const string LabelValue = "M3,7 H9 V10 H3 Z M11,7.75 H21 V9.25 H11 Z M3,14 H9 V17 H3 Z M11,14.75 H21 V16.25 H11 Z";

	/// <summary>An address: an envelope.</summary>
	public const string Address = "F0 M2,5 H22 V19 H2 Z M4,8.4 V17 H20 V8.4 L12,13.7 Z M4.9,7 L12,11.7 L19.1,7 Z";

	/// <summary>A total: a sum sign.</summary>
	public const string Total = "M5,4 H19 V8.5 H17 V6 H8.8 L14,12 L8.8,18 H17 V15.5 H19 V20 H5 V18.2 L10.6,12 L5,5.8 Z";

	/// <summary>A letterhead: a page with a logo and lines beside it at its top.</summary>
	public const string Letterhead = "F0 M4,2 H20 V22 H4 Z M6,4 V20 H18 V4 Z M7.5,5.5 H11.5 V9.5 H7.5 Z M12.75,5.75 H16.5 V7 H12.75 Z M12.75,8 H16.5 V9.25 H12.75 Z";

	/// <summary>Two columns: two frames beside each other.</summary>
	public const string TwoColumns = "F0 M3,4 H11 V20 H3 Z M5,6 V18 H9 V6 Z M13,4 H21 V20 H13 Z M15,6 V18 H19 V6 Z";

	/// <summary>A block of the user's own: a frame with a bookmark in it.</summary>
	public const string Saved = "F0 M3,3 H21 V21 H3 Z M5,5 V19 H19 V5 Z M8.5,7 H15.5 V17 L12,14.2 L8.5,17 Z";

	/// <summary>A signature: a pen over a line.</summary>
	public const string Signature = "M3,19 H21 V20.75 H3 Z M6,16.75 L7,12.5 L16.25,3.25 L19.75,6.75 L10.5,16 Z";
}
