using Latiprimere.Documents.Elements;

namespace Latiprimere.Documents.Designer.Editing;

/// <summary>
/// The elements the toolbox inserts, each ready to see and change: text says "Text", a box has an outline and a size,
/// a row has two items, a table a header and a row (ADR 0081, D7).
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
	/// Makes a new element of a kind.
	/// </summary>
	/// <param name="kind">The kind.</param>
	/// <returns>The element.</returns>
	public static DocumentElement Make(NewElementKind kind)
	{
		return kind switch
		{
			NewElementKind.Text      => NewElements.Text("Text"),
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
			NewElementKind.Column    => PanelElement.Stacked([NewElements.Text("Text")]),
			NewElementKind.Row       => new PanelElement
			{
				Mode    = PanelMode.StackHorizontally,
				Spacing = Length.FromMillimeters(2),
				Items   = [new PanelItem { Content = NewElements.Text("Left") }, new PanelItem { Content = NewElements.Text("Right") }],
			},
			NewElementKind.Layers    => new PanelElement { Mode = PanelMode.Absolute, Items = [new PanelItem { Fill = true, Content = NewElements.Text("Text") }] },
			NewElementKind.Absolute  => new SizeElement
			{
				Height  = Length.FromMillimeters(30),
				Content = new PanelElement
				{
					Mode  = PanelMode.Absolute,
					Items =
					[
						new PanelItem
						{
							Width   = ItemWidth.Fixed(Panels.PlacedWidth),
							Height  = Length.FromMillimeters(15),
							Content = new BoxElement { Stroke = Color.Black },
						},
					],
				},
			},
			NewElementKind.Table     => new TableElement
			{
				Columns     = [ItemWidth.Relative(1), ItemWidth.Relative(1)],
				CellPadding = Edges.All(Length.FromMillimeters(1)),
				Header      = [NewElements.Row("Heading", "Heading")],
				Rows        = [NewElements.Row("Cell", "Cell")],
			},
			_ => throw new ArgumentOutOfRangeException(nameof(kind), kind, null),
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
