using System.Globalization;
using Latiprimere.Documents.Barcodes;
using Latiprimere.Documents.Elements;
using Latiprimere.Documents.Resources;
using Latiprimere.Documents.Text;

namespace Latiprimere.Documents.Layout;

/// <summary>
/// Checks an element tree before it is laid out: no element missing, no length negative, every value in its range,
/// and every character of its text printable in the style it has there (ADR 0078, D3), so a mistake is found when the
/// document is made, not when it is printed.
/// </summary>
internal static class DocumentValidator
{
	/// <summary>The most characters a page number's format may have.</summary>
	internal const int MaxPageNumberFormatLength = 64;

	/// <summary>Whether a template is being checked, whose placeholders, repetition and conditions are allowed.</summary>
	[ThreadStatic]
	private static bool isTemplate;

	/// <summary>
	/// Checks a template's tree: as a document's, but with placeholders, repetition and conditions, whose paths are
	/// checked to be paths (ADR 0079, T3).
	/// </summary>
	/// <param name="element">The tree's root.</param>
	/// <param name="owner">What holds it, for the message if it is missing.</param>
	/// <param name="style">The text style around it.</param>
	/// <exception cref="ArgumentException">Something in the tree is missing or out of range.</exception>
	internal static void ValidateTemplate(DocumentElement? element, string owner, TextStyle style)
	{
		DocumentValidator.isTemplate = true;

		try
		{
			DocumentValidator.Validate(element, owner, style);
		}
		finally
		{
			DocumentValidator.isTemplate = false;
		}
	}

	/// <summary>
	/// Checks a tree.
	/// </summary>
	/// <param name="element">The tree's root.</param>
	/// <param name="owner">What holds it, for the message if it is missing, such as "document's content".</param>
	/// <param name="style">The text style around it.</param>
	/// <exception cref="ArgumentException">Something in the tree is missing or out of range, or text can't be
	/// printed.</exception>
	internal static void Validate(DocumentElement? element, string owner, TextStyle style)
	{
		if (element is null)
		{
			throw new ArgumentException(ExceptionMessages.FormatElementMissing(owner), nameof(element));
		}

		DocumentValidator.TemplatePaths(element.Repeat, element.When, element.Unless, owner);

		switch (element)
		{
			case PanelElement panel:
				DocumentValidator.ValidatePanel(panel, style);
				break;

			case TextElement text:
				DocumentValidator.ValidateText(text, style);
				break;

			case TableElement table:
				DocumentValidator.ValidateTable(table, style);
				break;

			case ImageElement image:
				if (image.ImagePlaceholder is not null)
				{
					DocumentValidator.TemplateOnly("image");

					if (image.ImagePlaceholder.Default is not null)
					{
						throw new ArgumentException(ExceptionMessages.TemplateImageDefault, nameof(element));
					}
				}

				if ((image.Image is null) == (image.ImagePlaceholder is null))
				{
					throw new ArgumentException(ExceptionMessages.FormatElementMissing("image"), nameof(element));
				}

				DocumentValidator.Defined(image.Fit, "fit", "image", "contain, cover or stretch");
				break;

			case BarcodeElement barcode:
				DocumentValidator.ValidateBarcode(barcode);
				break;

			case LineElement line:
				DocumentValidator.NotNegative(line.Thickness, "thickness", "line");
				DocumentValidator.Defined(line.Direction, "direction", "line", "horizontal or vertical");
				DocumentValidator.Defined(line.Style, "style", "line", "solid, dashed or dotted");
				DocumentValidator.Defined(line.Cap, "cap", "line", "butt, round or square");
				break;

			case ShapeElement shape:
				string kind = shape is EllipseElement ? "ellipse" : "rectangle";
				DocumentValidator.NotNegative(shape.StrokeThickness, "outline's thickness", kind);
				DocumentValidator.Defined(shape.StrokeStyle, "outline's style", kind, "solid, dashed or dotted");
				DocumentValidator.NotNegative((shape as BoxElement)?.CornerRadius, "corner radius", kind);
				break;

			case SpacerElement spacer:
				DocumentValidator.NotNegative(spacer.Width, "width", "spacer");
				DocumentValidator.NotNegative(spacer.Height, "height", "spacer");
				break;

			case PaddingElement padding:
				DocumentValidator.NotNegative(padding.Padding, "padding", "padded element");
				DocumentValidator.Validate(padding.Content, "padded element", style);
				break;

			case BorderElement border:
				DocumentValidator.NotNegative(border.Thickness, "thickness", "border");
				DocumentValidator.Validate(border.Content, "border", style);
				break;

			case SizeElement size:
				DocumentValidator.ValidateSize(size);
				DocumentValidator.Validate(size.Content, "box", style);
				break;

			case DefaultTextStyleElement styled:
				if (styled.Style is null)
				{
					throw new ArgumentException(ExceptionMessages.FormatElementMissing("default text style"), nameof(element));
				}

				DocumentValidator.Validate(styled.Content, "default text style", styled.Style);
				break;

			case DecorationElement decoration:
				DocumentValidator.Validate(decoration.Content, "decoration", style);
				break;
		}
	}

	/// <summary>
	/// Checks a paragraph: its runs, its limits and its characters.
	/// </summary>
	private static void ValidateText(TextElement text, TextStyle style)
	{
		DocumentValidator.NotMissing(text.Runs, "paragraph");

		if (text.MaxLines is < 1)
		{
			throw new ArgumentException(ExceptionMessages.FormatElementValueInvalid("most lines", "paragraph", "at least 1", text.MaxLines.Value), nameof(text));
		}

		if (text.MinimumLinesAtPageBreak < 1)
		{
			throw new ArgumentException(ExceptionMessages.FormatElementValueInvalid("fewest lines at a page break", "paragraph", "at least 1", text.MinimumLinesAtPageBreak), nameof(text));
		}

		List<StyledText> runs = new List<StyledText>();

		foreach (TextRun? run in text.Runs)
		{
			switch (run)
			{
				case PlainTextRun { Text: not null } plain:
					runs.Add(new StyledText(plain.Text, plain.Style ?? style));
					break;

				case PageNumberRun pageNumber:
					runs.Add(new StyledText(DocumentValidator.FormatPageNumber(pageNumber.Format), pageNumber.Style ?? style));
					break;

				case PlaceholderRun { Placeholder: not null } placeholder:
					DocumentValidator.TemplateOnly("paragraph");

					// The value is only known when the template is filled, but its default can be checked now
					if (!string.IsNullOrEmpty(placeholder.Placeholder.Default))
					{
						runs.Add(new StyledText(placeholder.Placeholder.Default, placeholder.Style ?? style));
					}

					break;

				default:
					throw new ArgumentException(ExceptionMessages.FormatElementMissing("paragraph"), nameof(text));
			}
		}

		// Every character printable now, not when the document is printed
		TextShaper.Shape(runs);
	}

	/// <summary>
	/// Checks a barcode: its sizes and options, then its data, by encoding it.
	/// </summary>
	private static void ValidateBarcode(BarcodeElement barcode)
	{
		if (barcode.Data is null)
		{
			throw new ArgumentException(ExceptionMessages.FormatElementMissing("barcode"), nameof(barcode));
		}

		DocumentValidator.Defined(barcode.Kind, "kind", "barcode", "one of BarcodeKind's");
		DocumentValidator.Defined(barcode.QrErrorCorrection, "error correction", "QR code", "low, medium, quartile or high");
		DocumentValidator.NotNegative(barcode.Height, "height", "barcode");

		if (barcode.ModuleWidth is Length moduleWidth && moduleWidth <= Length.Zero)
		{
			throw new ArgumentException(ExceptionMessages.FormatElementValueInvalid("module width", "barcode", "more than 0", moduleWidth), nameof(barcode));
		}

		if (barcode.Pdf417ErrorCorrectionLevel is < 0 or > 8)
		{
			throw new ArgumentException(ExceptionMessages.FormatElementValueInvalid("error correction level", "PDF417 symbol", "0 to 8", barcode.Pdf417ErrorCorrectionLevel.Value), nameof(barcode));
		}

		if (barcode.Pdf417Columns is < 1 or > 30)
		{
			throw new ArgumentException(ExceptionMessages.FormatElementValueInvalid("columns", "PDF417 symbol", "1 to 30", barcode.Pdf417Columns.Value), nameof(barcode));
		}

		if (barcode.DataPlaceholder is not null)
		{
			// The data is only known when the template is filled
			DocumentValidator.TemplateOnly("barcode");

			if (barcode.Data.Length > 0)
			{
				throw new ArgumentException(ExceptionMessages.TemplateBarcodeDataTwice, nameof(barcode));
			}

			return;
		}

		BarcodeEncoder.Encode(barcode);
	}

	/// <summary>
	/// Checks a table: its columns, its rows and cells, and that its cells fit in its columns.
	/// </summary>
	private static void ValidateTable(TableElement table, TextStyle style)
	{
		DocumentValidator.NotMissing(table.Columns, "table");
		DocumentValidator.NotNegative(table.CellPadding, "cell padding", "table");

		foreach (TableColumn? column in table.Columns)
		{
			if (column is null)
			{
				throw new ArgumentException(ExceptionMessages.FormatElementMissing("table"), nameof(table));
			}

			DocumentValidator.ValidateWidth(column.Width, "table column");

			if (column.Alignment is HorizontalAlignment alignment)
			{
				DocumentValidator.Defined(alignment, "alignment", "table column", "left, centre or right");
			}
		}

		if (table.Lines is { } lines)
		{
			DocumentValidator.NotNegative(lines.Thickness, "line thickness", "table");
			DocumentValidator.Defined(lines.Style, "line style", "table", "solid, dashed or dotted");
		}

		foreach ((IReadOnlyList<TableRow> rows, TextStyle partStyle) in new[] { (table.Header, table.HeaderStyle ?? style), (table.Rows, style), (table.Footer, style) })
		{
			DocumentValidator.NotMissing(rows, "table");

			foreach (TableRow? row in rows)
			{
				if (row?.Cells is null)
				{
					throw new ArgumentException(ExceptionMessages.FormatElementMissing("table"), nameof(table));
				}

				DocumentValidator.TemplatePaths(row.Repeat, row.When, row.Unless, "table row");

				foreach (TableCell? cell in row.Cells)
				{
					if (cell is null)
					{
						throw new ArgumentException(ExceptionMessages.FormatElementMissing("table row"), nameof(table));
					}

					if (cell.ColumnSpan < 1)
					{
						throw new ArgumentException(ExceptionMessages.FormatElementValueInvalid("column span", "table cell", "at least 1", cell.ColumnSpan), nameof(table));
					}

					if (cell.RowSpan < 1)
					{
						throw new ArgumentException(ExceptionMessages.FormatElementValueInvalid("row span", "table cell", "at least 1", cell.RowSpan), nameof(table));
					}

					DocumentValidator.Validate(cell.Content, "table cell", partStyle);
				}
			}

			if (rows.Count > 0 && table.Columns.Count == 0)
			{
				throw new ArgumentException(ExceptionMessages.TableWithoutColumns, nameof(table));
			}

			// Rows a template repeats or hides are placed once it is filled
			if (!rows.Any(row => row.Repeat is not null || row.When is not null || row.Unless is not null))
			{
				TableGrid.Place(rows, table.Columns.Count);
			}
		}
	}

	/// <summary>
	/// Checks an element's or a row's repetition and conditions: only in a template, and paths.
	/// </summary>
	private static void TemplatePaths(string? repeat, string? when, string? unless, string owner)
	{
		foreach (string? path in new[] { repeat, when, unless })
		{
			if (path is null)
			{
				continue;
			}

			DocumentValidator.TemplateOnly(owner);

			PlaceholderPath? read = PlaceholderPath.Parse(path);

			if (read is null || (read.IsIndex && path == repeat))
			{
				throw new ArgumentException(ExceptionMessages.FormatPlaceholderPathInvalid(path), nameof(owner));
			}
		}
	}

	/// <summary>
	/// Refuses what only a template fills, in a document.
	/// </summary>
	private static void TemplateOnly(string owner)
	{
		if (!DocumentValidator.isTemplate)
		{
			throw new ArgumentException(ExceptionMessages.FormatTemplateInDocument(owner), nameof(owner));
		}
	}

	/// <summary>
	/// Formats a page number with sample numbers, checking its format.
	/// </summary>
	/// <param name="format">The format.</param>
	/// <returns>The page number, as page 8 of 8 would show it.</returns>
	/// <exception cref="ArgumentException">The format isn't one.</exception>
	private static string FormatPageNumber(string? format)
	{
		// Formatted again on every page, so a format can't ask for huge text: {0,999999} or {0:D999999999}
		if (format is not null && (format.Length > DocumentValidator.MaxPageNumberFormatLength || FormatLimits.HasLargeItem(format)))
		{
			throw new ArgumentException(ExceptionMessages.FormatPageNumberFormatTooLarge(format, DocumentValidator.MaxPageNumberFormatLength, FormatLimits.MaxAlignmentDigits), nameof(format));
		}

		try
		{
			return string.Format(CultureInfo.InvariantCulture, format ?? throw new FormatException(), 8, 8);
		}
		catch (FormatException exception)
		{
			throw new ArgumentException(ExceptionMessages.FormatPageNumberFormatInvalid(format, "{0}", "{1}"), nameof(format), exception);
		}
	}

	/// <summary>
	/// Checks a box's sizes: none negative, and no minimum above its maximum.
	/// </summary>
	private static void ValidateSize(SizeElement size)
	{
		DocumentValidator.NotNegative(size.Width, "width", "box");
		DocumentValidator.NotNegative(size.MinWidth, "minimum width", "box");
		DocumentValidator.NotNegative(size.MaxWidth, "maximum width", "box");
		DocumentValidator.NotNegative(size.Height, "height", "box");
		DocumentValidator.NotNegative(size.MinHeight, "minimum height", "box");
		DocumentValidator.NotNegative(size.MaxHeight, "maximum height", "box");

		if (size.MinWidth is Length minWidth && size.MaxWidth is Length maxWidth && minWidth > maxWidth)
		{
			throw new ArgumentException(ExceptionMessages.FormatElementSizeRangeInvalid("width", minWidth, maxWidth), nameof(size));
		}

		if (size.MinHeight is Length minHeight && size.MaxHeight is Length maxHeight && minHeight > maxHeight)
		{
			throw new ArgumentException(ExceptionMessages.FormatElementSizeRangeInvalid("height", minHeight, maxHeight), nameof(size));
		}
	}

	/// <summary>
	/// Checks a panel item's or a table column's width.
	/// </summary>
	private static void ValidateWidth(ItemWidth width, string owner)
	{
		switch (width.Sizing)
		{
			case ItemSizing.Fixed:
				DocumentValidator.NotNegative(width.FixedWidth, "width", owner);
				break;

			case ItemSizing.Relative when !double.IsFinite(width.Share) || width.Share <= 0:
				throw new ArgumentException(ExceptionMessages.FormatElementValueInvalid("share", owner, "more than 0", width.Share.ToString(CultureInfo.InvariantCulture)), nameof(width));

			case ItemSizing.Fixed or ItemSizing.Relative or ItemSizing.Auto:
				break;

			default:
				throw new ArgumentException(ExceptionMessages.FormatElementValueInvalid("sizing", owner, "fixed, relative or automatic", width.Sizing), nameof(width));
		}
	}

	/// <summary>
	/// Checks a value is one of its enumeration's.
	/// </summary>
	private static void Defined<T>(T value, string property, string owner, string allowed)
		where T : struct, Enum
	{
		if (!Enum.IsDefined(value))
		{
			throw new ArgumentException(ExceptionMessages.FormatElementValueInvalid(property, owner, allowed, value), nameof(value));
		}
	}

	/// <summary>
	/// Checks a container's elements.
	/// </summary>
	private static void Children(IReadOnlyList<DocumentElement> children, string owner, TextStyle style)
	{
		DocumentValidator.NotMissing(children, owner);

		foreach (DocumentElement child in children)
		{
			DocumentValidator.Validate(child, owner, style);
		}
	}

	/// <summary>
	/// Checks a panel: its mode and spacing, and that each item has only the placement the mode uses (ADR 0078, D1 as
	/// amended on 2026-12-20, one Panel, with modes).
	/// </summary>
	private static void ValidatePanel(PanelElement panel, TextStyle style)
	{
		DocumentValidator.Defined(panel.Mode, "mode", "panel", "stacked vertically, stacked horizontally, absolute, flowing horizontally or flowing vertically");
		DocumentValidator.NotNegative(panel.Spacing, "spacing", "panel");
		DocumentValidator.NotNegative(panel.LineSpacing, "line spacing", "panel");
		DocumentValidator.NotMissing(panel.Items, "panel");
		string mode = panel.Mode switch
		{
			PanelMode.StackHorizontally => "stacked horizontally",
			PanelMode.Absolute          => "placing its items absolutely",
			PanelMode.FlowHorizontally  => "flowing horizontally",
			PanelMode.FlowVertically    => "flowing vertically",
			_                           => "stacked vertically",
		};

		foreach (PanelItem? item in panel.Items)
		{
			if (item is null)
			{
				throw new ArgumentException(ExceptionMessages.FormatElementMissing("panel"), nameof(panel));
			}

			bool absolute = panel.Mode == PanelMode.Absolute;
			string? unused = item.Width is not null && panel.Mode == PanelMode.StackVertically ? "width"
				: item.Width is { Sizing: ItemSizing.Relative } && panel.Mode != PanelMode.StackHorizontally ? "share"
				: !absolute && item.X is not null ? "left"
				: !absolute && item.Y is not null ? "top"
				: !absolute && item.Height is not null ? "height"
				: !absolute && item.Fill ? "fill"
				: null;

			if (unused is not null)
			{
				throw new ArgumentException(ExceptionMessages.FormatElementPlacementUnused(mode, unused), nameof(panel));
			}

			if (item.Width is ItemWidth width)
			{
				DocumentValidator.ValidateWidth(width, "panel item");
			}

			DocumentValidator.NotNegative(item.Height, "height", "panel item");
			DocumentValidator.Validate(item.Content, "panel item", style);
		}
	}

	/// <summary>
	/// Checks a list is there.
	/// </summary>
	private static void NotMissing<T>(IReadOnlyList<T>? list, string owner)
	{
		if (list is null)
		{
			throw new ArgumentException(ExceptionMessages.FormatElementMissing(owner), nameof(list));
		}
	}

	/// <summary>
	/// Checks a length isn't negative.
	/// </summary>
	private static void NotNegative(Length? length, string property, string owner)
	{
		if (length is Length value && value < Length.Zero)
		{
			throw new ArgumentException(ExceptionMessages.FormatElementLengthNegative(property, owner, value), nameof(length));
		}
	}

	/// <summary>
	/// Checks no side of edges is negative.
	/// </summary>
	private static void NotNegative(Edges edges, string property, string owner)
	{
		foreach (Length side in new[] { edges.Left, edges.Top, edges.Right, edges.Bottom })
		{
			DocumentValidator.NotNegative(side, property, owner);
		}
	}
}
