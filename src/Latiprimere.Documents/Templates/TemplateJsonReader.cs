using System.Text.Json;
using Latiprimere.Documents.Elements;
using Latiprimere.Documents.Resources;
using Values = Latiprimere.Documents.Templates.TemplateJsonValues;

namespace Latiprimere.Documents.Templates;

/// <summary>
/// Reads a template's <c>document.json</c> into its tree (ADR 0079, T2 and T5). Nothing unknown is ignored: a type,
/// property or value this release doesn't know throws, naming where it is, rather than printing without it.
/// </summary>
/// <param name="asset">Finds an image by its name in the ZIP, or gives <see langword="null"/>.</param>
/// <param name="face">Reads a font's face by its name in the ZIP, its number in the file, and where it's named, or
/// gives <see langword="null"/> when there's no such asset.</param>
/// <param name="maxElements">The most elements, runs, rows, cells and font families to read.</param>
internal sealed class TemplateJsonReader(Func<string, DocumentImage?> asset, Func<string, int, string, FontFace?> face, int maxElements)
{
	/// <summary>The file read, for messages.</summary>
	public const string File = "document.json";

	/// <summary>Properties every element may have.</summary>
	private static readonly string[] Common = ["type", "repeat", "when", "unless"];

	/// <summary>The elements, runs, rows, cells and font families read so far.</summary>
	private int count;

	/// <summary>The font families in the document's <c>fonts</c> list, by name.</summary>
	private IReadOnlyDictionary<string, FontFamily> families = new Dictionary<string, FontFamily>();

	/// <summary>
	/// Reads the document.
	/// </summary>
	/// <param name="root">The JSON.</param>
	/// <returns>Its parts.</returns>
	/// <exception cref="DocumentTemplateException">It isn't a template's document.</exception>
	public TemplateParts ReadDocument(JsonElement root)
	{
		const string location = "(document)";

		Values.Allowed(File, root, location, "$schema", "title", "author", "subject", TemplateFonts.Property, "defaultTextStyle", "header", "content", "footer");

		// The fonts first, wherever they are, as styles name them
		if (root.TryGetProperty(TemplateFonts.Property, out JsonElement fonts))
		{
			this.families = TemplateFonts.Read(fonts, face, this.Count);
		}

		DocumentElement content = root.TryGetProperty("content", out JsonElement json)
			? this.Element(json, "content")
			: throw Values.Problem(File, location, ExceptionMessages.FormatTemplatePropertyMissing("content"));

		return new TemplateParts(
			content,
			root.TryGetProperty("header", out json) ? this.Element(json, "header") : null,
			root.TryGetProperty("footer", out json) ? this.Element(json, "footer") : null,
			root.TryGetProperty("defaultTextStyle", out json) ? this.Style(json, "defaultTextStyle") : TextStyle.Default,
			Values.String(File, root, "title", location),
			Values.String(File, root, "author", location),
			Values.String(File, root, "subject", location));
	}

	/// <summary>
	/// Reads an element.
	/// </summary>
	private DocumentElement Element(JsonElement json, string location)
	{
		this.Count(location);

		if (json.ValueKind != JsonValueKind.Object)
		{
			throw Values.Problem(File, location, ExceptionMessages.FormatTemplateValueKind("an element"));
		}

		string type = Values.String(File, json, "type", location) ?? throw Values.Problem(File, location, ExceptionMessages.FormatTemplatePropertyMissing("type"));

		try
		{
			DocumentElement element = this.ElementOfType(type, json, location);

			return element with
			{
				Repeat = Values.String(File, json, "repeat", location),
				When = Values.String(File, json, "when", location),
				Unless = Values.String(File, json, "unless", location),
			};
		}
		catch (ArgumentException exception)
		{
			throw Values.Problem(File, location, exception.Message, exception);
		}
	}

	/// <summary>
	/// Reads an element of a type.
	/// </summary>
	private DocumentElement ElementOfType(string type, JsonElement json, string location)
	{
		switch (type)
		{
			case "panel":
				TemplateJsonReader.Only(json, location, "mode", "spacing", "lineSpacing", "items");

				return new PanelElement
				{
					Mode = TemplateJsonReader.Name(json, "mode", TemplateNames.PanelModes, location, PanelMode.StackVertically),
					Spacing = Values.Length(File, json, "spacing", location) ?? Length.Zero,
					LineSpacing = Values.Length(File, json, "lineSpacing", location) ?? Length.Zero,
					Items = this.Array(json, "items", location, (item, itemLocation) =>
					{
						Values.Allowed(File, item, itemLocation, "width", "x", "y", "height", "fill", "content");

						return new PanelItem
						{
							Width = item.TryGetProperty("width", out JsonElement width) ? TemplateJsonReader.Width(width, itemLocation + ".width") : null,
							X = Values.Length(File, item, "x", itemLocation),
							Y = Values.Length(File, item, "y", itemLocation),
							Height = Values.Length(File, item, "height", itemLocation),
							Fill = Values.Flag(File, item, "fill", itemLocation) ?? false,
							Content = this.Content(item, itemLocation),
						};
					}),
				};

			case "text":
				return this.Text(json, location);

			case "spacer":
				TemplateJsonReader.Only(json, location, "width", "height");

				return new SpacerElement { Width = Values.Length(File, json, "width", location) ?? Length.Zero, Height = Values.Length(File, json, "height", location) ?? Length.Zero };

			case "pageBreak":
				TemplateJsonReader.Only(json, location);

				return new PageBreakElement();

			case "image":
				return this.Image(json, location);

			case "line":
				TemplateJsonReader.Only(json, location, "direction", "thickness", "color", "style", "cap");

				return new LineElement
				{
					Direction = TemplateJsonReader.Name(json, "direction", TemplateNames.LineDirections, location, LineDirection.Horizontal),
					Thickness = Values.Length(File, json, "thickness", location) ?? Length.FromPoints(1),
					Color = Values.Color(File, json, "color", location) ?? Color.Black,
					Style = TemplateJsonReader.Name(json, "style", TemplateNames.LineStyles, location, LineStyle.Solid),
					Cap = TemplateJsonReader.Name(json, "cap", TemplateNames.LineCaps, location, LineCap.Butt),
				};

			case "box":
				TemplateJsonReader.Only(json, location, "fill", "stroke", "strokeThickness", "strokeStyle", "cornerRadius");

				return TemplateJsonReader.Shape(new BoxElement { CornerRadius = Values.Length(File, json, "cornerRadius", location) ?? Length.Zero }, json, location);

			case "ellipse":
				TemplateJsonReader.Only(json, location, "fill", "stroke", "strokeThickness", "strokeStyle");

				return TemplateJsonReader.Shape(new EllipseElement(), json, location);

			case "table":
				return this.Table(json, location);

			case "barcode":
				return this.Barcode(json, location);

			case "padding":
				TemplateJsonReader.Only(json, location, "padding", "content");

				return new PaddingElement { Padding = TemplateJsonReader.EdgesOf(json, "padding", location), Content = this.Content(json, location) };

			case "border":
				TemplateJsonReader.Only(json, location, "thickness", "color", "content");

				return new BorderElement { Thickness = TemplateJsonReader.EdgesOf(json, "thickness", location), Color = Values.Color(File, json, "color", location) ?? Color.Black, Content = this.Content(json, location) };

			case "background":
				TemplateJsonReader.Only(json, location, "color", "content");

				return new BackgroundElement
				{
					Color = Values.Color(File, json, "color", location) ?? throw Values.Problem(File, location, ExceptionMessages.FormatTemplatePropertyMissing("color")),
					Content = this.Content(json, location),
				};

			case "align":
				TemplateJsonReader.Only(json, location, "horizontal", "vertical", "content");

				return new AlignElement
				{
					Horizontal = Values.Name(File, json, "horizontal", TemplateNames.HorizontalAlignments, location, out HorizontalAlignment horizontal) ? horizontal : null,
					Vertical = Values.Name(File, json, "vertical", TemplateNames.VerticalAlignments, location, out VerticalAlignment vertical) ? vertical : null,
					Content = this.Content(json, location),
				};

			case "size":
				TemplateJsonReader.Only(json, location, "width", "minWidth", "maxWidth", "height", "minHeight", "maxHeight", "content");

				return new SizeElement
				{
					Width = Values.Length(File, json, "width", location),
					MinWidth = Values.Length(File, json, "minWidth", location),
					MaxWidth = Values.Length(File, json, "maxWidth", location),
					Height = Values.Length(File, json, "height", location),
					MinHeight = Values.Length(File, json, "minHeight", location),
					MaxHeight = Values.Length(File, json, "maxHeight", location),
					Content = this.Content(json, location),
				};

			case "keepTogether":
				TemplateJsonReader.Only(json, location, "content");

				return new KeepTogetherElement { Content = this.Content(json, location) };

			case "showOnce":
				TemplateJsonReader.Only(json, location, "content");

				return new ShowOnceElement { Content = this.Content(json, location) };

			case "defaultTextStyle":
				TemplateJsonReader.Only(json, location, "style", "content");

				return new DefaultTextStyleElement
				{
					Style = json.TryGetProperty("style", out JsonElement style)
						? this.Style(style, location + ".style")
						: throw Values.Problem(File, location, ExceptionMessages.FormatTemplatePropertyMissing("style")),
					Content = this.Content(json, location),
				};

			default:
				throw Values.Problem(File, location + ".type", ExceptionMessages.FormatTemplateElementUnknown(type));
		}
	}

	/// <summary>
	/// Reads a paragraph: its runs, or one run's <c>text</c>, <c>style</c> and <c>default</c>, and its options.
	/// </summary>
	private TextElement Text(JsonElement json, string location)
	{
		TemplateJsonReader.Only(json, location, "runs", "text", "pageNumber", "style", "default", "alignment", "maxLines", "ellipsis", "minimumLinesAtPageBreak");

		List<TextRun> runs = new List<TextRun>();

		if (json.TryGetProperty("runs", out JsonElement list))
		{
			if (json.TryGetProperty("text", out _) || json.TryGetProperty("pageNumber", out _) || json.TryGetProperty("style", out _) || json.TryGetProperty("default", out _))
			{
				throw Values.Problem(File, location, ExceptionMessages.TemplateTextTwice);
			}

			foreach ((JsonElement run, string runLocation) in Values.Items(File, list, location + ".runs"))
			{
				this.Count(runLocation);
				Values.Allowed(File, run, runLocation, "text", "pageNumber", "style", "default");
				runs.AddRange(this.Run(run, runLocation));
			}
		}
		else
		{
			runs.AddRange(this.Run(json, location));
		}

		return new TextElement
		{
			Runs = runs,
			Alignment = TemplateJsonReader.Name(json, "alignment", TemplateNames.TextAlignments, location, TextAlignment.Left),
			MaxLines = Values.Integer(File, json, "maxLines", location),
			Ellipsis = Values.Flag(File, json, "ellipsis", location) ?? false,
			MinimumLinesAtPageBreak = Values.Integer(File, json, "minimumLinesAtPageBreak", location) ?? 2,
		};
	}

	/// <summary>
	/// Reads a table.
	/// </summary>
	private TableElement Table(JsonElement json, string location)
	{
		TemplateJsonReader.Only(json, location, "columns", "header", "rows", "footer", "cellPadding", "alternateRowBackground", "headerStyle", "headerBackground", "lines");

		return new TableElement
		{
			Columns = json.TryGetProperty("columns", out JsonElement columns)
				? Values.Items(File, columns, location + ".columns").Select(column => TemplateJsonReader.Column(column.Json, column.Location)).ToArray()
				: [],
			Header = this.Rows(json, "header", location),
			Rows = this.Rows(json, "rows", location),
			Footer = this.Rows(json, "footer", location),
			CellPadding = TemplateJsonReader.EdgesOf(json, "cellPadding", location),
			AlternateRowBackground = Values.Color(File, json, "alternateRowBackground", location),
			HeaderStyle = json.TryGetProperty("headerStyle", out JsonElement style) ? this.Style(style, location + ".headerStyle") : null,
			HeaderBackground = Values.Color(File, json, "headerBackground", location),
			Lines = json.TryGetProperty("lines", out JsonElement lines) ? TemplateJsonReader.Lines(lines, location + ".lines") : null,
		};
	}

	/// <summary>
	/// Reads a table's column: its width, and its alignment if it has one.
	/// </summary>
	private static TableColumn Column(JsonElement json, string location)
	{
		Values.Allowed(File, json, location, "width", "alignment");

		return new TableColumn
		{
			Width = json.TryGetProperty("width", out JsonElement width) ? TemplateJsonReader.Width(width, location + ".width") : ItemWidth.Relative(1),
			Alignment = Values.Name(File, json, "alignment", TemplateNames.HorizontalAlignments, location, out HorizontalAlignment alignment) ? alignment : null,
		};
	}

	/// <summary>
	/// Reads a table's lines.
	/// </summary>
	private static TableLines Lines(JsonElement json, string location)
	{
		Values.Allowed(File, json, location, "outer", "betweenRows", "betweenColumns", "underHeader", "thickness", "color", "style");

		return new TableLines
		{
			Outer = Values.Flag(File, json, "outer", location) ?? false,
			BetweenRows = Values.Flag(File, json, "betweenRows", location) ?? false,
			BetweenColumns = Values.Flag(File, json, "betweenColumns", location) ?? false,
			UnderHeader = Values.Flag(File, json, "underHeader", location) ?? false,
			Thickness = Values.Length(File, json, "thickness", location) ?? Length.FromPoints(0.5),
			Color = Values.Color(File, json, "color", location) ?? Color.Black,
			Style = TemplateJsonReader.Name(json, "style", TemplateNames.LineStyles, location, LineStyle.Solid),
		};
	}

	/// <summary>
	/// Reads a table's part.
	/// </summary>
	private TableRow[] Rows(JsonElement json, string name, string location)
	{
		if (!json.TryGetProperty(name, out _))
		{
			return [];
		}

		return this.Array(json, name, location, (row, rowLocation) =>
		{
			Values.Allowed(File, row, rowLocation, "cells", "repeat", "when", "unless");

			return new TableRow
			{
				Repeat = Values.String(File, row, "repeat", rowLocation),
				When = Values.String(File, row, "when", rowLocation),
				Unless = Values.String(File, row, "unless", rowLocation),
				Cells = this.Array(row, "cells", rowLocation, (cell, cellLocation) =>
				{
					Values.Allowed(File, cell, cellLocation, "columnSpan", "rowSpan", "content");

					return new TableCell
					{
						ColumnSpan = Values.Integer(File, cell, "columnSpan", cellLocation) ?? 1,
						RowSpan = Values.Integer(File, cell, "rowSpan", cellLocation) ?? 1,
						Content = this.Content(cell, cellLocation),
					};
				}),
			};
		});
	}

	/// <summary>
	/// Reads an image: its asset, or a placeholder for its bytes.
	/// </summary>
	private ImageElement Image(JsonElement json, string location)
	{
		TemplateJsonReader.Only(json, location, "image", "fit");

		string source = Values.String(File, json, "image", location) ?? throw Values.Problem(File, location, ExceptionMessages.FormatTemplatePropertyMissing("image"));
		ImageFit fit = TemplateJsonReader.Name(json, "fit", TemplateNames.ImageFits, location, ImageFit.Contain);

		if (source.StartsWith("{{", StringComparison.Ordinal) && !source.StartsWith("{{{{", StringComparison.Ordinal))
		{
			List<object> parts = this.Parse(source, null, location + ".image");

			return parts is [Placeholder placeholder]
				? new ImageElement { ImagePlaceholder = placeholder, Fit = fit }
				: throw Values.Problem(File, location + ".image", ExceptionMessages.TemplateImageSource);
		}

		DocumentImage image = asset(source) ?? throw Values.Problem(File, location + ".image", ExceptionMessages.FormatTemplateAssetMissing(source));

		return new ImageElement { Image = image, Fit = fit };
	}

	/// <summary>
	/// Reads a decoration's or an item's content.
	/// </summary>
	private DocumentElement Content(JsonElement json, string location)
	{
		return json.TryGetProperty("content", out JsonElement content)
			? this.Element(content, location + ".content")
			: throw Values.Problem(File, location, ExceptionMessages.FormatTemplatePropertyMissing("content"));
	}

	/// <summary>
	/// Reads a list of elements, if there is one.
	/// </summary>
	private DocumentElement[] Elements(JsonElement json, string name, string location)
	{
		return json.TryGetProperty(name, out _) ? this.Array(json, name, location, this.Element) : [];
	}

	/// <summary>
	/// Reads an array property, each item with where it is, counting each.
	/// </summary>
	private T[] Array<T>(JsonElement json, string name, string location, Func<JsonElement, string, T> read)
	{
		if (!json.TryGetProperty(name, out JsonElement list))
		{
			throw Values.Problem(File, location, ExceptionMessages.FormatTemplatePropertyMissing(name));
		}

		List<T> items = new List<T>();

		foreach ((JsonElement item, string itemLocation) in Values.Items(File, list, $"{location}.{name}"))
		{
			if (typeof(T) != typeof(DocumentElement))
			{
				this.Count(itemLocation);
			}

			items.Add(read(item, itemLocation));
		}

		return [.. items];
	}

	/// <summary>
	/// Counts an element, run, row, cell or font family read.
	/// </summary>
	private void Count(string location)
	{
		if (++this.count > maxElements)
		{
			throw Values.Problem(File, location, ExceptionMessages.FormatTemplateTooManyElements(maxElements));
		}
	}

	/// <summary>
	/// Reads a run, which may be several: text with placeholders in it is a run for each part, in one style.
	/// </summary>
	private TextRun[] Run(JsonElement json, string location)
	{
		TextStyle? style = json.TryGetProperty("style", out JsonElement styleJson) ? this.Style(styleJson, location + ".style") : null;
		string? text = Values.String(File, json, "text", location);
		string? pageNumber = Values.String(File, json, "pageNumber", location);
		string? defaultValue = Values.String(File, json, "default", location);

		if ((text is null) == (pageNumber is null))
		{
			throw Values.Problem(File, location, ExceptionMessages.TemplateRunText);
		}

		if (pageNumber is not null)
		{
			return [new PageNumberRun { Format = pageNumber, Style = style }];
		}

		return this.Parse(text!, defaultValue, location + ".text")
			.Select(part => part is Placeholder placeholder
				? (TextRun)new PlaceholderRun { Placeholder = placeholder, Style = style }
				: new PlainTextRun { Text = (string)part, Style = style })
			.ToArray();
	}

	/// <summary>
	/// Reads a barcode: its data is text, or one placeholder.
	/// </summary>
	private BarcodeElement Barcode(JsonElement json, string location)
	{
		TemplateJsonReader.Only(json, location, "kind", "data", "default", "moduleWidth", "height", "showText", "qrErrorCorrection", "pdf417ErrorCorrectionLevel", "pdf417Columns");

		string data = Values.String(File, json, "data", location) ?? throw Values.Problem(File, location, ExceptionMessages.FormatTemplatePropertyMissing("data"));
		List<object> parts = this.Parse(data, Values.String(File, json, "default", location), location + ".data");

		if (parts.Count != 1)
		{
			throw Values.Problem(File, location + ".data", ExceptionMessages.TemplateBarcodeData);
		}

		return new BarcodeElement
		{
			Kind = Values.Name(File, json, "kind", TemplateNames.BarcodeKinds, location, out BarcodeKind kind)
				? kind
				: throw Values.Problem(File, location, ExceptionMessages.FormatTemplatePropertyMissing("kind")),
			Data = parts[0] as string ?? string.Empty,
			DataPlaceholder = parts[0] as Placeholder,
			ModuleWidth = Values.Length(File, json, "moduleWidth", location),
			Height = Values.Length(File, json, "height", location),
			ShowText = Values.Flag(File, json, "showText", location) ?? true,
			QrErrorCorrection = TemplateJsonReader.Name(json, "qrErrorCorrection", TemplateNames.QrErrorCorrections, location, QrErrorCorrection.Medium),
			Pdf417ErrorCorrectionLevel = Values.Integer(File, json, "pdf417ErrorCorrectionLevel", location),
			Pdf417Columns = Values.Integer(File, json, "pdf417Columns", location),
		};
	}

	/// <summary>
	/// Reads a shape's fill and outline.
	/// </summary>
	private static ShapeElement Shape(ShapeElement shape, JsonElement json, string location)
	{
		return shape with
		{
			Fill = Values.Color(File, json, "fill", location),
			Stroke = Values.Color(File, json, "stroke", location),
			StrokeThickness = Values.Length(File, json, "strokeThickness", location) ?? Length.FromPoints(1),
			StrokeStyle = TemplateJsonReader.Name(json, "strokeStyle", TemplateNames.LineStyles, location, LineStyle.Solid),
		};
	}

	/// <summary>
	/// Reads a text style: its properties over <see cref="TextStyle.Default"/>'s, its family a standard one or one in
	/// the <c>fonts</c> list.
	/// </summary>
	private TextStyle Style(JsonElement json, string location)
	{
		Values.Allowed(File, json, location, "family", "size", "bold", "italic", "color", "underline", "strikethrough", "lineHeight", "letterSpacing", "kerning", "missingCharacter");

		TextStyle basis = TextStyle.Default;
		string? missing = Values.String(File, json, "missingCharacter", location);
		string? family = Values.String(File, json, "family", location);

		if (missing is not null && missing.Length != 1)
		{
			throw Values.Problem(File, location + ".missingCharacter", ExceptionMessages.FormatTemplateValueKind("one character"));
		}

		try
		{
			return basis with
			{
				Family = family is null ? basis.Family : TemplateFonts.Find(this.families, family, location + ".family"),
				Size = Values.Number(File, json, "size", location) ?? basis.Size,
				IsBold = Values.Flag(File, json, "bold", location) ?? basis.IsBold,
				IsItalic = Values.Flag(File, json, "italic", location) ?? basis.IsItalic,
				Color = Values.Color(File, json, "color", location) ?? basis.Color,
				IsUnderlined = Values.Flag(File, json, "underline", location) ?? basis.IsUnderlined,
				IsStrikethrough = Values.Flag(File, json, "strikethrough", location) ?? basis.IsStrikethrough,
				LineHeight = Values.Number(File, json, "lineHeight", location) ?? basis.LineHeight,
				LetterSpacing = Values.Length(File, json, "letterSpacing", location) ?? basis.LetterSpacing,
				Kerning = Values.Flag(File, json, "kerning", location) ?? basis.Kerning,
				MissingCharacter = missing?[0],
			};
		}
		catch (ArgumentException exception)
		{
			throw Values.Problem(File, location, exception.Message, exception);
		}
	}

	/// <summary>
	/// Reads a row item's or table column's width: <c>"auto"</c>, <c>{"relative": share}</c> or
	/// <c>{"fixed": length}</c>.
	/// </summary>
	private static ItemWidth Width(JsonElement json, string location)
	{
		if (json.ValueKind == JsonValueKind.String && json.GetString() == "auto")
		{
			return ItemWidth.Auto();
		}

		if (json.ValueKind == JsonValueKind.Object)
		{
			Values.Allowed(File, json, location, "fixed", "relative");

			bool isFixed = json.TryGetProperty("fixed", out JsonElement width);
			double? share = Values.Number(File, json, "relative", location);

			if (isFixed && share is null)
			{
				return ItemWidth.Fixed(Values.Length(File, width, location + ".fixed"));
			}

			if (!isFixed && share is double relative)
			{
				return ItemWidth.Relative(relative);
			}
		}

		throw Values.Problem(File, location, ExceptionMessages.TemplateWidth);
	}

	/// <summary>
	/// Reads an edges property: none if left out.
	/// </summary>
	private static Edges EdgesOf(JsonElement json, string name, string location)
	{
		return json.TryGetProperty(name, out JsonElement value) ? Values.Edges(File, value, $"{location}.{name}") : Edges.Zero;
	}

	/// <summary>
	/// Reads a value by its name in the format, or gives the default where there is none.
	/// </summary>
	private static T Name<T>(JsonElement json, string name, (T Value, string Name)[] names, string location, T basis)
	{
		return Values.Name(File, json, name, names, location, out T value) ? value : basis;
	}

	/// <summary>
	/// Reads text with placeholders in it.
	/// </summary>
	private List<object> Parse(string text, string? defaultValue, string location)
	{
		try
		{
			return TemplateText.Parse(text, defaultValue, () => this.Count(location));
		}
		catch (ArgumentException exception)
		{
			throw Values.Problem(File, location, exception.Message, exception);
		}
	}

	/// <summary>
	/// Checks an element has no properties but those every element has and those named.
	/// </summary>
	private static void Only(JsonElement json, string location, params string[] names)
	{
		Values.Allowed(File, json, location, [.. TemplateJsonReader.Common, .. names]);
	}
}
