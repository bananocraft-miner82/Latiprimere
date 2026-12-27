using System.Text.Json;
using Latiprimere.Documents.Elements;

namespace Latiprimere.Documents.Templates;

/// <summary>
/// Writes a template's <c>document.json</c> and <c>manifest.json</c> (ADR 0079, T2). Lengths are written in points;
/// values left at their defaults are left out.
/// </summary>
/// <param name="writer">Where the JSON goes.</param>
/// <param name="assetName">Gives an image's name in the ZIP, such as <c>assets/….png</c>.</param>
/// <param name="fonts">The template's font families, which styles name and the document lists.</param>
internal sealed class TemplateJsonWriter(Utf8JsonWriter writer, Func<DocumentImage, string> assetName, TemplateFonts fonts)
{
	/// <summary>The JSON Schema of <c>document.json</c>'s first format version, which editors check it against.</summary>
	public const string SchemaUrl = "https://latiprimere.com/schemas/document-template-1.json";

	/// <summary>
	/// Writes <c>document.json</c>.
	/// </summary>
	/// <param name="template">The template.</param>
	public void WriteDocument(DocumentTemplate template)
	{
		writer.WriteStartObject();
		writer.WriteString("$schema", TemplateJsonWriter.SchemaUrl);
		this.Information("title", template.Title);
		this.Information("author", template.Author);
		this.Information("subject", template.Subject);
		fonts.Write(writer);

		if (template.DefaultTextStyle != TextStyle.Default)
		{
			this.Style("defaultTextStyle", template.DefaultTextStyle);
		}

		this.Element("header", template.Header);
		this.Element("content", template.Content);
		this.Element("footer", template.Footer);
		writer.WriteEndObject();
	}

	/// <summary>
	/// Writes <c>manifest.json</c>.
	/// </summary>
	/// <param name="template">The template.</param>
	/// <param name="savedBy">The package and version saving it.</param>
	public void WriteManifest(DocumentTemplate template, string savedBy)
	{
		PageSettings page = template.Page;

		writer.WriteStartObject();
		writer.WriteNumber("formatVersion", DocumentTemplate.FormatVersion);

		if (template.ModelName is not null)
		{
			writer.WriteString("model", template.ModelName);
		}

		writer.WriteString("culture", template.Culture.Name);
		writer.WriteString("savedBy", savedBy);
		writer.WriteStartObject("page");
		writer.WriteStartObject("size");
		writer.WriteString("name", page.Size.Name);
		writer.WriteString("displayName", page.Size.DisplayName);
		writer.WriteNumber("width", page.Size.WidthMillimeters);
		writer.WriteNumber("height", page.Size.HeightMillimeters);
		writer.WriteEndObject();

		// Only for a roll, so other templates are saved as they were before there were rolls
		if (page.IsRoll)
		{
			writer.WriteBoolean("roll", true);
		}

		writer.WriteBoolean("landscape", page.IsLandscape);
		writer.WriteBoolean("borderless", page.IsBorderless);
		this.Edges("margins", page.Margins);
		this.Edges("printerMargins", page.PrinterMargins);
		writer.WriteBoolean("canPrintBorderless", page.CanPrintBorderless);
		writer.WriteEndObject();
		writer.WriteEndObject();
	}

	/// <summary>
	/// Writes a piece of the document's information, if it has it.
	/// </summary>
	private void Information(string name, string? value)
	{
		if (value is not null)
		{
			writer.WriteString(name, value);
		}
	}

	/// <summary>
	/// Writes an element, as a property, if there is one.
	/// </summary>
	private void Element(string name, DocumentElement? element)
	{
		if (element is not null)
		{
			writer.WritePropertyName(name);
			this.Element(element);
		}
	}

	/// <summary>
	/// Writes a list of elements, as a property.
	/// </summary>
	private void Elements(string name, IReadOnlyList<DocumentElement> elements)
	{
		writer.WriteStartArray(name);

		foreach (DocumentElement element in elements)
		{
			this.Element(element);
		}

		writer.WriteEndArray();
	}

	/// <summary>
	/// Writes an element.
	/// </summary>
	private void Element(DocumentElement element)
	{
		writer.WriteStartObject();
		writer.WriteString("type", TemplateJsonWriter.TypeName(element));
		this.TemplatePaths(element.Repeat, element.When, element.Unless);

		switch (element)
		{
			case PanelElement panel:
				this.Name("mode", TemplateNames.PanelModes, panel.Mode, PanelMode.StackVertically);
				this.Length("spacing", panel.Spacing, Documents.Length.Zero);
				this.Length("lineSpacing", panel.LineSpacing, Documents.Length.Zero);
				writer.WriteStartArray("items");

				foreach (PanelItem item in panel.Items)
				{
					writer.WriteStartObject();

					if (item.Width is ItemWidth width)
					{
						this.Width("width", width);
					}

					this.Length("x", item.X);
					this.Length("y", item.Y);
					this.Length("height", item.Height);
					this.Flag("fill", item.Fill, false);
					this.Element("content", item.Content);
					writer.WriteEndObject();
				}

				writer.WriteEndArray();
				break;

			case TextElement text:
				this.Text(text);
				break;

			case SpacerElement spacer:
				this.Length("width", spacer.Width, Documents.Length.Zero);
				this.Length("height", spacer.Height, Documents.Length.Zero);
				break;

			case ImageElement image:
				writer.WriteString("image", image.ImagePlaceholder?.ToString() ?? assetName(image.Image!));
				this.Name("fit", TemplateNames.ImageFits, image.Fit, ImageFit.Contain);
				break;

			case LineElement line:
				this.Name("direction", TemplateNames.LineDirections, line.Direction, LineDirection.Horizontal);
				this.Length("thickness", line.Thickness, Documents.Length.FromPoints(1));
				this.Color("color", line.Color, Documents.Color.Black);
				this.Name("style", TemplateNames.LineStyles, line.Style, LineStyle.Solid);
				this.Name("cap", TemplateNames.LineCaps, line.Cap, LineCap.Butt);
				break;

			case ShapeElement shape:
				this.Color("fill", shape.Fill);
				this.Color("stroke", shape.Stroke);
				this.Length("strokeThickness", shape.StrokeThickness, Documents.Length.FromPoints(1));
				this.Name("strokeStyle", TemplateNames.LineStyles, shape.StrokeStyle, LineStyle.Solid);

				if (shape is BoxElement box)
				{
					this.Length("cornerRadius", box.CornerRadius, Documents.Length.Zero);
				}

				break;

			case TableElement table:
				this.Table(table);
				break;

			case BarcodeElement barcode:
				this.Barcode(barcode);
				break;

			case PaddingElement padding:
				this.Edges("padding", padding.Padding);
				break;

			case BorderElement border:
				this.Edges("thickness", border.Thickness);
				this.Color("color", border.Color, Documents.Color.Black);
				break;

			case BackgroundElement background:
				this.Color("color", background.Color);
				break;

			case AlignElement align:
				if (align.Horizontal is HorizontalAlignment horizontal)
				{
					writer.WriteString("horizontal", TemplateNames.Of(TemplateNames.HorizontalAlignments, horizontal));
				}

				if (align.Vertical is VerticalAlignment vertical)
				{
					writer.WriteString("vertical", TemplateNames.Of(TemplateNames.VerticalAlignments, vertical));
				}

				break;

			case SizeElement size:
				this.Length("width", size.Width);
				this.Length("minWidth", size.MinWidth);
				this.Length("maxWidth", size.MaxWidth);
				this.Length("height", size.Height);
				this.Length("minHeight", size.MinHeight);
				this.Length("maxHeight", size.MaxHeight);
				break;

			case DefaultTextStyleElement styled:
				this.Style("style", styled.Style);
				break;
		}

		if (element is DecorationElement decoration)
		{
			this.Element("content", decoration.Content);
		}

		writer.WriteEndObject();
	}

	/// <summary>
	/// Writes a paragraph's runs and options.
	/// </summary>
	private void Text(TextElement text)
	{
		writer.WriteStartArray("runs");

		foreach (TextRun run in text.Runs)
		{
			writer.WriteStartObject();

			switch (run)
			{
				case PlainTextRun plain:
					writer.WriteString("text", TemplateText.Escape(plain.Text));
					break;

				case PlaceholderRun placeholder:
					writer.WriteString("text", placeholder.Placeholder.ToString());
					this.Information("default", placeholder.Placeholder.Default);
					break;

				case PageNumberRun pageNumber:
					writer.WriteString("pageNumber", pageNumber.Format);
					break;
			}

			if (run.Style is not null)
			{
				this.Style("style", run.Style);
			}

			writer.WriteEndObject();
		}

		writer.WriteEndArray();
		this.Name("alignment", TemplateNames.TextAlignments, text.Alignment, TextAlignment.Left);

		if (text.MaxLines is int maxLines)
		{
			writer.WriteNumber("maxLines", maxLines);
		}

		if (text.Ellipsis)
		{
			writer.WriteBoolean("ellipsis", true);
		}

		if (text.MinimumLinesAtPageBreak != 2)
		{
			writer.WriteNumber("minimumLinesAtPageBreak", text.MinimumLinesAtPageBreak);
		}
	}

	/// <summary>
	/// Writes a table's columns, rows and options.
	/// </summary>
	private void Table(TableElement table)
	{
		writer.WriteStartArray("columns");

		foreach (TableColumn column in table.Columns)
		{
			writer.WriteStartObject();
			this.Width("width", column.Width);

			if (column.Alignment is HorizontalAlignment alignment)
			{
				writer.WriteString("alignment", TemplateNames.Of(TemplateNames.HorizontalAlignments, alignment));
			}

			writer.WriteEndObject();
		}

		writer.WriteEndArray();
		this.Rows("header", table.Header);
		this.Rows("rows", table.Rows);
		this.Rows("footer", table.Footer);

		if (table.CellPadding != Documents.Edges.Zero)
		{
			this.Edges("cellPadding", table.CellPadding);
		}

		this.Color("alternateRowBackground", table.AlternateRowBackground);

		if (table.HeaderStyle is not null)
		{
			this.Style("headerStyle", table.HeaderStyle);
		}

		this.Color("headerBackground", table.HeaderBackground);

		if (table.Lines is { } lines)
		{
			writer.WriteStartObject("lines");
			this.Flag("outer", lines.Outer, false);
			this.Flag("betweenRows", lines.BetweenRows, false);
			this.Flag("betweenColumns", lines.BetweenColumns, false);
			this.Flag("underHeader", lines.UnderHeader, false);
			this.Length("thickness", lines.Thickness, Documents.Length.FromPoints(0.5));
			this.Color("color", lines.Color, Documents.Color.Black);
			this.Name("style", TemplateNames.LineStyles, lines.Style, LineStyle.Solid);
			writer.WriteEndObject();
		}
	}

	/// <summary>
	/// Writes a table's part, if it has rows.
	/// </summary>
	private void Rows(string name, IReadOnlyList<TableRow> rows)
	{
		if (rows.Count == 0)
		{
			return;
		}

		writer.WriteStartArray(name);

		foreach (TableRow row in rows)
		{
			writer.WriteStartObject();
			this.TemplatePaths(row.Repeat, row.When, row.Unless);
			writer.WriteStartArray("cells");

			foreach (TableCell cell in row.Cells)
			{
				writer.WriteStartObject();

				if (cell.ColumnSpan != 1)
				{
					writer.WriteNumber("columnSpan", cell.ColumnSpan);
				}

				if (cell.RowSpan != 1)
				{
					writer.WriteNumber("rowSpan", cell.RowSpan);
				}

				this.Element("content", cell.Content);
				writer.WriteEndObject();
			}

			writer.WriteEndArray();
			writer.WriteEndObject();
		}

		writer.WriteEndArray();
	}

	/// <summary>
	/// Writes a barcode's symbology, data and options.
	/// </summary>
	private void Barcode(BarcodeElement barcode)
	{
		writer.WriteString("kind", TemplateNames.Of(TemplateNames.BarcodeKinds, barcode.Kind));

		if (barcode.DataPlaceholder is Placeholder placeholder)
		{
			writer.WriteString("data", placeholder.ToString());
			this.Information("default", placeholder.Default);
		}
		else
		{
			writer.WriteString("data", TemplateText.Escape(barcode.Data));
		}

		this.Length("moduleWidth", barcode.ModuleWidth);
		this.Length("height", barcode.Height);

		if (!barcode.ShowText)
		{
			writer.WriteBoolean("showText", false);
		}

		this.Name("qrErrorCorrection", TemplateNames.QrErrorCorrections, barcode.QrErrorCorrection, QrErrorCorrection.Medium);

		if (barcode.Pdf417ErrorCorrectionLevel is int level)
		{
			writer.WriteNumber("pdf417ErrorCorrectionLevel", level);
		}

		if (barcode.Pdf417Columns is int columns)
		{
			writer.WriteNumber("pdf417Columns", columns);
		}
	}

	/// <summary>
	/// Writes an element's or a row's repetition and conditions.
	/// </summary>
	private void TemplatePaths(string? repeat, string? when, string? unless)
	{
		this.Information("repeat", repeat);
		this.Information("when", when);
		this.Information("unless", unless);
	}

	/// <summary>
	/// Writes a text style: what differs from <see cref="TextStyle.Default"/>.
	/// </summary>
	private void Style(string name, TextStyle style)
	{
		TextStyle basis = TextStyle.Default;

		writer.WriteStartObject(name);

		if (style.Family != basis.Family)
		{
			writer.WriteString("family", fonts.Name(style.Family));
		}

		if (style.Size != basis.Size)
		{
			writer.WriteNumber("size", style.Size);
		}

		this.Flag("bold", style.IsBold, basis.IsBold);
		this.Flag("italic", style.IsItalic, basis.IsItalic);
		this.Color("color", style.Color, basis.Color);
		this.Flag("underline", style.IsUnderlined, basis.IsUnderlined);
		this.Flag("strikethrough", style.IsStrikethrough, basis.IsStrikethrough);

		if (style.LineHeight != basis.LineHeight)
		{
			writer.WriteNumber("lineHeight", style.LineHeight);
		}

		this.Length("letterSpacing", style.LetterSpacing, basis.LetterSpacing);
		this.Flag("kerning", style.Kerning, basis.Kerning);

		if (style.MissingCharacter is char missing)
		{
			writer.WriteString("missingCharacter", missing.ToString());
		}

		writer.WriteEndObject();
	}

	/// <summary>
	/// Writes a flag, where it differs from the default.
	/// </summary>
	private void Flag(string name, bool value, bool basis)
	{
		if (value != basis)
		{
			writer.WriteBoolean(name, value);
		}
	}

	/// <summary>
	/// Writes a length, in points, where it is given.
	/// </summary>
	private void Length(string name, Length? length)
	{
		if (length is Length value)
		{
			writer.WriteNumber(name, value.Points);
		}
	}

	/// <summary>
	/// Writes a length, in points, where it differs from the default.
	/// </summary>
	private void Length(string name, Length length, Length basis)
	{
		if (length != basis)
		{
			writer.WriteNumber(name, length.Points);
		}
	}

	/// <summary>
	/// Writes edges: one length where all four are alike, otherwise each side.
	/// </summary>
	private void Edges(string name, Edges edges)
	{
		if (edges.Left == edges.Top && edges.Left == edges.Right && edges.Left == edges.Bottom)
		{
			writer.WriteNumber(name, edges.Left.Points);

			return;
		}

		writer.WriteStartObject(name);
		writer.WriteNumber("left", edges.Left.Points);
		writer.WriteNumber("top", edges.Top.Points);
		writer.WriteNumber("right", edges.Right.Points);
		writer.WriteNumber("bottom", edges.Bottom.Points);
		writer.WriteEndObject();
	}

	/// <summary>
	/// Writes a colour, where it is given.
	/// </summary>
	private void Color(string name, Color? color)
	{
		if (color is Color value)
		{
			writer.WriteString(name, value.ToHex());
		}
	}

	/// <summary>
	/// Writes a colour, where it differs from the default.
	/// </summary>
	private void Color(string name, Color color, Color basis)
	{
		if (color != basis)
		{
			writer.WriteString(name, color.ToHex());
		}
	}

	/// <summary>
	/// Writes a row item's or table column's width: <c>"auto"</c>, <c>{"relative": share}</c> or
	/// <c>{"fixed": points}</c>.
	/// </summary>
	private void Width(string? name, ItemWidth width)
	{
		if (name is not null)
		{
			writer.WritePropertyName(name);
		}

		switch (width.Sizing)
		{
			case ItemSizing.Auto:
				writer.WriteStringValue("auto");
				break;

			case ItemSizing.Fixed:
				writer.WriteStartObject();
				writer.WriteNumber("fixed", width.FixedWidth.Points);
				writer.WriteEndObject();
				break;

			default:
				writer.WriteStartObject();
				writer.WriteNumber("relative", width.Share);
				writer.WriteEndObject();
				break;
		}
	}

	/// <summary>
	/// Writes an enumeration's value by its name in the format, where it differs from the default.
	/// </summary>
	private void Name<T>(string name, (T Value, string Name)[] names, T value, T basis)
	{
		if (!EqualityComparer<T>.Default.Equals(value, basis))
		{
			writer.WriteString(name, TemplateNames.Of(names, value));
		}
	}

	/// <summary>
	/// Gives an element's type, as the format names it.
	/// </summary>
	private static string TypeName(DocumentElement element)
	{
		return element switch
		{
			PanelElement             => "panel",
			TextElement              => "text",
			SpacerElement            => "spacer",
			PageBreakElement         => "pageBreak",
			ImageElement             => "image",
			LineElement              => "line",
			BoxElement               => "box",
			EllipseElement           => "ellipse",
			TableElement             => "table",
			BarcodeElement           => "barcode",
			PaddingElement           => "padding",
			BorderElement            => "border",
			BackgroundElement        => "background",
			AlignElement             => "align",
			SizeElement              => "size",
			KeepTogetherElement      => "keepTogether",
			ShowOnceElement          => "showOnce",
			DefaultTextStyleElement  => "defaultTextStyle",
			_                        => throw new ArgumentOutOfRangeException(nameof(element), element.GetType().Name, null),
		};
	}
}
