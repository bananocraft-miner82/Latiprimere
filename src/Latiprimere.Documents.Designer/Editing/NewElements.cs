using Latiprimere.Documents.Designer.Resources;
using Latiprimere.Documents.Elements;

namespace Latiprimere.Documents.Designer.Editing;

/// <summary>
/// The elements the toolbox inserts, each ready to see and change: text says "Text", a box has an outline and a size,
/// a row has two items, a table a header and a row (ADR 0081, D7). The ready-made blocks are made by <see cref="Blocks"/>.
/// </summary>
internal static class NewElements
{
	/// <summary>
	/// Makes a new image with a picture of its own, as a file dropped on the pages gives (ADR 0081, D7 as amended on
	/// 2026-12-20): sized as a new image is, with no placeholder.
	/// </summary>
	/// <param name="picture">The picture.</param>
	/// <returns>The element.</returns>
	public static DocumentElement Image(DocumentImage picture)
	{
		ArgumentNullException.ThrowIfNull(picture);

		return NewElements.Make(NewElementKind.Image) is SizeElement { Content: ImageElement image } size
			? size with { Content = image with { Image = picture, ImagePlaceholder = null } }
			: new ImageElement { Image = picture };
	}

	/// <summary>
	/// Makes text with the page's number and how many there are, as the toolbox's <b>Page number</b> and a new footer
	/// have (ADR 0081, VD-8 step 6).
	/// </summary>
	/// <returns>The element.</returns>
	public static TextElement PageNumber()
	{
		return new TextElement { Runs = TextRuns.Parse($"Page {TextRuns.Page} of {TextRuns.Pages}", []) };
	}

	/// <summary>
	/// Gets whether text still says what it was made with, or nothing, so a value put in it takes that text's place.
	/// </summary>
	/// <param name="text">The text.</param>
	/// <returns>Whether it does.</returns>
	public static bool IsUntouched(TextElement text)
	{
		ArgumentNullException.ThrowIfNull(text);

		return text.Runs.All(run => run is PlainTextRun { Text.Length: 0 })
			|| (text.Runs is [PlainTextRun only] && (only.Text is "Text" or "Cell" || only.Text == DesignerStrings.PartHeader || Blocks.IsSample(only.Text)));
	}

	/// <summary>
	/// Makes a new element of a kind.
	/// </summary>
	/// <param name="kind">The kind.</param>
	/// <param name="document">The document it's for, whose text style a table's header is in, bold.</param>
	/// <returns>The element.</returns>
	public static DocumentElement Make(NewElementKind kind, DesignDocument? document = null)
	{
		return kind switch
		{
			NewElementKind.Text      => NewElements.Text("Text"),
			NewElementKind.PageNumber => NewElements.PageNumber(),
			NewElementKind.Image     => new SizeElement
			{
				Width   = Length.FromMillimeters(40),
				Content = new ImageElement { ImagePlaceholder = Placeholder.For("Image") },
			},
			NewElementKind.Barcode   => new BarcodeElement { Kind = BarcodeKind.Code128, Data = "123456" },
			NewElementKind.Line      => new LineElement(),
			NewElementKind.Box       => NewElements.Sized(new BoxElement { Stroke = Color.Black }),
			NewElementKind.Ellipse   => NewElements.Sized(new EllipseElement { Stroke = Color.Black }),
			NewElementKind.Spacer    => new SpacerElement { Height = Length.FromMillimeters(5) },
			NewElementKind.PageBreak => new PageBreakElement(),
			NewElementKind.Panel     => PanelElement.Stacked([NewElements.Text("Text")], Length.FromMillimeters(2)),
			NewElementKind.Table     => new TableElement
			{
				Columns     = [TableColumn.Relative(), TableColumn.Relative()],
				CellPadding = Edges.All(Length.FromMillimeters(1)),
				Header      = [NewElements.Row("Heading", "Heading")],
				Rows        = [NewElements.Row("Cell", "Cell")],
				HeaderStyle = (document?.DefaultTextStyle ?? TextStyle.Default) with { IsBold = true },
				Lines       = new TableLines { Outer = true, UnderHeader = true },
			},
			_                        => Blocks.Make(kind, document)
		};
	}

	/// <summary>
	/// Makes a table row of empty text, one cell for each column.
	/// </summary>
	/// <param name="columns">How many columns.</param>
	/// <returns>The row.</returns>
	public static TableRow EmptyRow(int columns)
	{
		return new TableRow { Cells = Enumerable.Range(0, columns).Select(column => NewElements.EmptyCell()).ToList() };
	}

	/// <summary>
	/// Makes a cell with empty text.
	/// </summary>
	/// <returns>The cell.</returns>
	public static TableCell EmptyCell()
	{
		return new TableCell { Content = NewElements.Text(string.Empty) };
	}

	/// <summary>
	/// Makes text of one run.
	/// </summary>
	/// <param name="text">The text.</param>
	/// <returns>The element.</returns>
	public static TextElement Text(string text)
	{
		return new TextElement { Runs = text.Length == 0 ? [] : [new PlainTextRun { Text = text }] };
	}

	/// <summary>
	/// Gives a shape a size, as one in a column would otherwise take the whole width and no height.
	/// </summary>
	/// <param name="shape">The shape.</param>
	/// <returns>The shape in a size element.</returns>
	private static SizeElement Sized(ShapeElement shape)
	{
		return new SizeElement { Width = Length.FromMillimeters(30), Height = Length.FromMillimeters(15), Content = shape };
	}

	/// <summary>
	/// Makes a table row with text in each cell.
	/// </summary>
	/// <param name="texts">The cells' text.</param>
	/// <returns>The row.</returns>
	private static TableRow Row(params string[] texts)
	{
		return new TableRow { Cells = texts.Select(text => new TableCell { Content = NewElements.Text(text) }).ToList() };
	}
}
