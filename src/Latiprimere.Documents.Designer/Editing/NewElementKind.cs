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

	/// <summary>A panel, holding other elements, stacked vertically until its mode is changed.</summary>
	Panel = 8,

	/// <summary>A table.</summary>
	Table = 9,

	/// <summary>Text with the page's number and how many there are.</summary>
	PageNumber = 10,

	/// <summary>A block: a heading, in bold and larger than the text under it.</summary>
	Heading = 11,

	/// <summary>A block: a label with its value beside it.</summary>
	LabelValue = 12,

	/// <summary>A block: the lines of an address.</summary>
	Address = 13,

	/// <summary>A block: a total, on the right under a line.</summary>
	Total = 14,

	/// <summary>A block: a logo beside the sender's details.</summary>
	Letterhead = 15,

	/// <summary>A block: two panels beside each other.</summary>
	TwoColumns = 16,

	/// <summary>A block: a line to sign on.</summary>
	Signature = 17
}
