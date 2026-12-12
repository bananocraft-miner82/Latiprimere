using Latiprimere.Documents.Elements;

namespace Latiprimere.Documents.Designer.Editing;

/// <summary>
/// The elements the toolbox inserts, each ready to see and change: text says "Text", a box has an outline and a size,
/// a row has two items, a table a header and a row (ADR 0081, D7).
/// </summary>
internal static class NewElements
{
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
			NewElementKind.Column    => new ColumnElement { Children = [NewElements.Text("Text")] },
			NewElementKind.Row       => new RowElement
			{
				Spacing = Length.FromMillimeters(2),
				Items   = [new RowItem { Content = NewElements.Text("Left") }, new RowItem { Content = NewElements.Text("Right") }],
			},
			NewElementKind.Layers    => new LayersElement { Layers = [NewElements.Text("Text")] },
			NewElementKind.Absolute  => new AbsoluteElement
			{
				Height = Length.FromMillimeters(30),
				Items  =
				[
					new AbsoluteItem
					{
						Width   = Length.FromMillimeters(30),
						Height  = Length.FromMillimeters(15),
						Content = new BoxElement { Stroke = Color.Black },
					},
				],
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
	/// Makes the wrapper for a decoration, with an element in it.
	/// </summary>
	/// <param name="kind">The decoration.</param>
	/// <param name="content">What it wraps.</param>
	/// <param name="defaultStyle">The text style around it, for a text style decoration to start from.</param>
	/// <returns>The decoration.</returns>
	public static DecorationElement Wrap(WrapKind kind, DocumentElement content, TextStyle defaultStyle)
	{
		ArgumentNullException.ThrowIfNull(content);
		ArgumentNullException.ThrowIfNull(defaultStyle);

		return kind switch
		{
			WrapKind.Padding      => new PaddingElement { Padding = Edges.All(Length.FromMillimeters(2)), Content = content },
			WrapKind.Border       => new BorderElement { Thickness = Edges.All(Length.FromPoints(1)), Content = content },
			WrapKind.Background   => new BackgroundElement { Color = Color.FromRgb(0xEE, 0xEE, 0xEE), Content = content },
			WrapKind.Size         => new SizeElement { Width = Length.FromMillimeters(50), Content = content },
			WrapKind.Align        => new AlignElement { Horizontal = HorizontalAlignment.Center, Content = content },
			WrapKind.KeepTogether => new KeepTogetherElement { Content = content },
			WrapKind.ShowOnce     => new ShowOnceElement { Content = content },
			WrapKind.TextStyle    => new DefaultTextStyleElement { Style = defaultStyle, Content = content },
			_                     => throw new ArgumentOutOfRangeException(nameof(kind), kind, null),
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
