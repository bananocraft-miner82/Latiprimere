using Latiprimere.Documents.Designer.Resources;
using Latiprimere.Documents.Elements;

namespace Latiprimere.Documents.Designer.Editing;

/// <summary>
/// The properties the properties panel shows for an element (ADR 0081, D7): its own, those of its place in its
/// parent, such as a row item's width or an absolute item's position, and the data it's repeated over or shown for.
/// </summary>
internal static class ElementProperties
{
	/// <summary>
	/// Gets an element's properties.
	/// </summary>
	/// <param name="document">The document.</param>
	/// <param name="path">Where the element is.</param>
	/// <returns>Its properties, in the order shown.</returns>
	public static IReadOnlyList<DesignProperty> For(DesignDocument document, ElementPath path)
	{
		ArgumentNullException.ThrowIfNull(document);
		ArgumentNullException.ThrowIfNull(path);

		DocumentElement element = document.Get(path);
		List<DesignProperty> properties = new List<DesignProperty>();

		ElementProperties.AddOwn(properties, element, path);

		if (!path.IsRoot)
		{
			ElementProperties.AddPlacement(properties, document.Get(path.Parent()), path);
		}

		string data = DesignerStrings.GroupData;
		string paths = DesignerStrings.HintPath;

		properties.Add(PropertyFactory.Text<DocumentElement>(path, data, DesignerStrings.PropertyRepeat, paths, e => PropertyValues.FormatOptionalText(e.Repeat), (e, v) => e with { Repeat = PropertyValues.ParseOptionalText(v) }));
		properties.Add(PropertyFactory.Text<DocumentElement>(path, data, DesignerStrings.PropertyWhen, paths, e => PropertyValues.FormatOptionalText(e.When), (e, v) => e with { When = PropertyValues.ParseOptionalText(v) }));
		properties.Add(PropertyFactory.Text<DocumentElement>(path, data, DesignerStrings.PropertyUnless, paths, e => PropertyValues.FormatOptionalText(e.Unless), (e, v) => e with { Unless = PropertyValues.ParseOptionalText(v) }));

		return properties;
	}

	/// <summary>
	/// Adds an element's own properties.
	/// </summary>
	/// <param name="properties">The list to add to.</param>
	/// <param name="element">The element.</param>
	/// <param name="path">Where it is.</param>
	private static void AddOwn(List<DesignProperty> properties, DocumentElement element, ElementPath path)
	{
		switch (element)
		{
			case ColumnElement:
				properties.Add(ElementProperties.Length<ColumnElement>(path, DesignerStrings.PropertySpacing, e => e.Spacing, (e, v) => e with { Spacing = v }));
				break;

			case RowElement:
				properties.Add(ElementProperties.Length<RowElement>(path, DesignerStrings.PropertySpacing, e => e.Spacing, (e, v) => e with { Spacing = v }));
				break;

			case AbsoluteElement:
				properties.Add(ElementProperties.OptionalLength<AbsoluteElement>(path, DesignerStrings.PropertyWidth, e => e.Width, (e, v) => e with { Width = v }));
				properties.Add(ElementProperties.OptionalLength<AbsoluteElement>(path, DesignerStrings.PropertyHeight, e => e.Height, (e, v) => e with { Height = v }));
				break;

			case TableElement:
				ElementProperties.AddTable(properties, path);
				break;

			case TextElement text:
				ElementProperties.AddText(properties, path, TextRuns.CanEdit(text.Runs));
				break;

			case ImageElement:
				ElementProperties.AddImage(properties, path);
				break;

			case BarcodeElement:
				ElementProperties.AddBarcode(properties, path);
				break;

			case LineElement:
				ElementProperties.AddLine(properties, path);
				break;

			case ShapeElement shape:
				ElementProperties.AddShape(properties, path, shape is BoxElement);
				break;

			case SpacerElement:
				properties.Add(ElementProperties.Length<SpacerElement>(path, DesignerStrings.PropertyWidth, e => e.Width, (e, v) => e with { Width = v }));
				properties.Add(ElementProperties.Length<SpacerElement>(path, DesignerStrings.PropertyHeight, e => e.Height, (e, v) => e with { Height = v }));
				break;

			case PaddingElement:
				properties.Add(ElementProperties.EdgesProperty<PaddingElement>(path, DesignerStrings.PropertyPadding, e => e.Padding, (e, v) => e with { Padding = v }));
				break;

			case BorderElement:
				properties.Add(ElementProperties.EdgesProperty<BorderElement>(path, DesignerStrings.PropertyThickness, e => e.Thickness, (e, v) => e with { Thickness = v }));
				properties.Add(ElementProperties.ColorProperty<BorderElement>(path, DesignerStrings.PropertyColor, e => e.Color, (e, v) => e with { Color = v }));
				break;

			case BackgroundElement:
				properties.Add(ElementProperties.ColorProperty<BackgroundElement>(path, DesignerStrings.PropertyColor, e => e.Color, (e, v) => e with { Color = v }));
				break;

			case SizeElement:
				ElementProperties.AddSize(properties, path);
				break;

			case AlignElement:
				properties.Add(PropertyFactory.OptionalChoice<AlignElement, HorizontalAlignment>(path, DesignerStrings.GroupElement, DesignerStrings.PropertyHorizontal, e => e.Horizontal, (e, v) => e with { Horizontal = v }));
				properties.Add(PropertyFactory.OptionalChoice<AlignElement, VerticalAlignment>(path, DesignerStrings.GroupElement, DesignerStrings.PropertyVertical, e => e.Vertical, (e, v) => e with { Vertical = v }));
				break;

			case DefaultTextStyleElement:
				properties.AddRange(TextStyleProperties.For(
					DesignerStrings.GroupTextStyle,
					document => ((DefaultTextStyleElement)document.Get(path)).Style,
					(document, change) =>
					{
						DefaultTextStyleElement decoration = (DefaultTextStyleElement)document.Get(path);

						return document.With(path, decoration with { Style = change(decoration.Style) });
					}));
				break;

			default:
				// Layers, page breaks, keeping together and showing once have no properties of their own
				break;
		}
	}

	/// <summary>
	/// Adds a table's properties.
	/// </summary>
	/// <param name="properties">The list to add to.</param>
	/// <param name="path">Where the table is.</param>
	private static void AddTable(List<DesignProperty> properties, ElementPath path)
	{
		string group = DesignerStrings.GroupElement;

		properties.Add(PropertyFactory.Text<TableElement>(path, group, DesignerStrings.PropertyColumns, DesignerStrings.HintColumns, e => PropertyValues.FormatItemWidths(e.Columns), (e, v) => e with { Columns = PropertyValues.ParseItemWidths(v) }));
		properties.Add(ElementProperties.EdgesProperty<TableElement>(path, DesignerStrings.PropertyCellPadding, e => e.CellPadding, (e, v) => e with { CellPadding = v }));
		properties.Add(PropertyFactory.Text<TableElement>(path, group, DesignerStrings.PropertyAlternateRowBackground, DesignerStrings.HintOptionalColor, e => PropertyValues.FormatOptionalColor(e.AlternateRowBackground), (e, v) => e with { AlternateRowBackground = PropertyValues.ParseOptionalColor(v) }));
	}

	/// <summary>
	/// Adds a text element's properties, its style applied to every run.
	/// </summary>
	/// <param name="properties">The list to add to.</param>
	/// <param name="path">Where the text is.</param>
	/// <param name="canEditText">Whether its runs can be edited as one string; otherwise the text is shown only.</param>
	private static void AddText(List<DesignProperty> properties, ElementPath path, bool canEditText)
	{
		string group = DesignerStrings.GroupElement;

		properties.Add(new TextDesignProperty(
			group,
			DesignerStrings.PropertyText,
			canEditText ? DesignerStrings.HintText : DesignerStrings.TextStyledByRun,
			document => TextRuns.Format(((TextElement)document.Get(path)).Runs),
			canEditText
				? (document, value) =>
				{
					TextElement text = (TextElement)document.Get(path);

					return document.With(path, text with { Runs = TextRuns.Parse(value, text.Runs) });
				}
				: null)
		{
			IsMultiline = true,
		});

		properties.Add(PropertyFactory.Choice<TextElement, TextAlignment>(path, group, DesignerStrings.PropertyAlignment, e => e.Alignment, (e, v) => e with { Alignment = v }));
		properties.Add(PropertyFactory.Text<TextElement>(path, group, DesignerStrings.PropertyMaxLines, DesignerStrings.HintOptional, e => PropertyValues.FormatOptionalInteger(e.MaxLines), (e, v) => e with { MaxLines = PropertyValues.ParseOptionalInteger(v) }));
		properties.Add(PropertyFactory.Boolean<TextElement>(path, group, DesignerStrings.PropertyEllipsis, e => e.Ellipsis, (e, v) => e with { Ellipsis = v }));
		properties.Add(PropertyFactory.Text<TextElement>(path, group, DesignerStrings.PropertyMinimumLines, null, e => PropertyValues.FormatOptionalInteger(e.MinimumLinesAtPageBreak), (e, v) => e with { MinimumLinesAtPageBreak = PropertyValues.ParseInteger(v) }));

		properties.AddRange(TextStyleProperties.For(
			DesignerStrings.GroupTextStyle,
			document =>
			{
				TextElement text = (TextElement)document.Get(path);

				return text.Runs.Count == 0 ? document.DefaultTextStyle : text.Runs[0].Style ?? document.DefaultTextStyle;
			},
			(document, change) =>
			{
				TextElement text = (TextElement)document.Get(path);
				TextRun[] runs = text.Runs.Select(run => run with { Style = change(run.Style ?? document.DefaultTextStyle) }).ToArray();

				return document.With(path, text with { Runs = runs });
			}));
	}

	/// <summary>
	/// Adds an image's properties.
	/// </summary>
	/// <param name="properties">The list to add to.</param>
	/// <param name="path">Where the image is.</param>
	private static void AddImage(List<DesignProperty> properties, ElementPath path)
	{
		string group = DesignerStrings.GroupElement;

		properties.Add(PropertyFactory.Text<ImageElement>(
			path,
			group,
			DesignerStrings.PropertyImage,
			null,
			e => e.Image is DocumentImage image ? DesignerStrings.FormatImageSummary(image.PixelWidth, image.PixelHeight) : DesignerStrings.ImageNone,
			null));

		properties.Add(PropertyFactory.Text<ImageElement>(
			path,
			group,
			DesignerStrings.PropertyImagePlaceholder,
			DesignerStrings.HintPlaceholder,
			e => e.ImagePlaceholder?.ToString() ?? string.Empty,
			(e, v) =>
			{
				(string literal, Placeholder? placeholder) = TextRuns.ParseSingle(v, e.ImagePlaceholder);

				if (literal.Length > 0)
				{
					throw new FormatException(DesignerStrings.FormatImagePlaceholderInvalid(v));
				}

				return e with { ImagePlaceholder = placeholder };
			}));

		properties.Add(PropertyFactory.Choice<ImageElement, ImageFit>(path, group, DesignerStrings.PropertyFit, e => e.Fit, (e, v) => e with { Fit = v }));
	}

	/// <summary>
	/// Adds a barcode's properties.
	/// </summary>
	/// <param name="properties">The list to add to.</param>
	/// <param name="path">Where the barcode is.</param>
	private static void AddBarcode(List<DesignProperty> properties, ElementPath path)
	{
		string group = DesignerStrings.GroupElement;

		properties.Add(PropertyFactory.Choice<BarcodeElement, BarcodeKind>(path, group, DesignerStrings.PropertyBarcodeKind, e => e.Kind, (e, v) => e with { Kind = v }));

		properties.Add(PropertyFactory.Text<BarcodeElement>(
			path,
			group,
			DesignerStrings.PropertyData,
			DesignerStrings.HintBarcodeData,
			e => TextRuns.FormatSingle(e.Data, e.DataPlaceholder),
			(e, v) =>
			{
				(string literal, Placeholder? placeholder) = TextRuns.ParseSingle(v, e.DataPlaceholder);

				return e with { Data = literal, DataPlaceholder = placeholder };
			}));

		properties.Add(ElementProperties.OptionalLength<BarcodeElement>(path, DesignerStrings.PropertyModuleWidth, e => e.ModuleWidth, (e, v) => e with { ModuleWidth = v }));
		properties.Add(ElementProperties.OptionalLength<BarcodeElement>(path, DesignerStrings.PropertyHeight, e => e.Height, (e, v) => e with { Height = v }));
		properties.Add(PropertyFactory.Boolean<BarcodeElement>(path, group, DesignerStrings.PropertyShowText, e => e.ShowText, (e, v) => e with { ShowText = v }));
		properties.Add(PropertyFactory.Choice<BarcodeElement, QrErrorCorrection>(path, group, DesignerStrings.PropertyQrErrorCorrection, e => e.QrErrorCorrection, (e, v) => e with { QrErrorCorrection = v }));
		properties.Add(PropertyFactory.Text<BarcodeElement>(path, group, DesignerStrings.PropertyPdf417ErrorCorrection, DesignerStrings.HintOptional, e => PropertyValues.FormatOptionalInteger(e.Pdf417ErrorCorrectionLevel), (e, v) => e with { Pdf417ErrorCorrectionLevel = PropertyValues.ParseOptionalInteger(v) }));
		properties.Add(PropertyFactory.Text<BarcodeElement>(path, group, DesignerStrings.PropertyPdf417Columns, DesignerStrings.HintOptional, e => PropertyValues.FormatOptionalInteger(e.Pdf417Columns), (e, v) => e with { Pdf417Columns = PropertyValues.ParseOptionalInteger(v) }));
	}

	/// <summary>
	/// Adds a line's properties.
	/// </summary>
	/// <param name="properties">The list to add to.</param>
	/// <param name="path">Where the line is.</param>
	private static void AddLine(List<DesignProperty> properties, ElementPath path)
	{
		string group = DesignerStrings.GroupElement;

		properties.Add(PropertyFactory.Choice<LineElement, LineDirection>(path, group, DesignerStrings.PropertyDirection, e => e.Direction, (e, v) => e with { Direction = v }));
		properties.Add(ElementProperties.Length<LineElement>(path, DesignerStrings.PropertyThickness, e => e.Thickness, (e, v) => e with { Thickness = v }));
		properties.Add(ElementProperties.ColorProperty<LineElement>(path, DesignerStrings.PropertyColor, e => e.Color, (e, v) => e with { Color = v }));
		properties.Add(PropertyFactory.Choice<LineElement, LineStyle>(path, group, DesignerStrings.PropertyLineStyle, e => e.Style, (e, v) => e with { Style = v }));
		properties.Add(PropertyFactory.Choice<LineElement, LineCap>(path, group, DesignerStrings.PropertyLineCap, e => e.Cap, (e, v) => e with { Cap = v }));
	}

	/// <summary>
	/// Adds a box's or an ellipse's properties.
	/// </summary>
	/// <param name="properties">The list to add to.</param>
	/// <param name="path">Where the shape is.</param>
	/// <param name="isBox">Whether it's a box, which has rounded corners.</param>
	private static void AddShape(List<DesignProperty> properties, ElementPath path, bool isBox)
	{
		string group = DesignerStrings.GroupElement;
		string colour = DesignerStrings.HintOptionalColor;

		properties.Add(PropertyFactory.Text<ShapeElement>(path, group, DesignerStrings.PropertyFill, colour, e => PropertyValues.FormatOptionalColor(e.Fill), (e, v) => e with { Fill = PropertyValues.ParseOptionalColor(v) }));
		properties.Add(PropertyFactory.Text<ShapeElement>(path, group, DesignerStrings.PropertyStroke, colour, e => PropertyValues.FormatOptionalColor(e.Stroke), (e, v) => e with { Stroke = PropertyValues.ParseOptionalColor(v) }));
		properties.Add(ElementProperties.Length<ShapeElement>(path, DesignerStrings.PropertyStrokeThickness, e => e.StrokeThickness, (e, v) => e with { StrokeThickness = v }));
		properties.Add(PropertyFactory.Choice<ShapeElement, LineStyle>(path, group, DesignerStrings.PropertyStrokeStyle, e => e.StrokeStyle, (e, v) => e with { StrokeStyle = v }));

		if (isBox)
		{
			properties.Add(ElementProperties.Length<BoxElement>(path, DesignerStrings.PropertyCornerRadius, e => e.CornerRadius, (e, v) => e with { CornerRadius = v }));
		}
	}

	/// <summary>
	/// Adds a size element's properties.
	/// </summary>
	/// <param name="properties">The list to add to.</param>
	/// <param name="path">Where it is.</param>
	private static void AddSize(List<DesignProperty> properties, ElementPath path)
	{
		properties.Add(ElementProperties.OptionalLength<SizeElement>(path, DesignerStrings.PropertyWidth, e => e.Width, (e, v) => e with { Width = v }));
		properties.Add(ElementProperties.OptionalLength<SizeElement>(path, DesignerStrings.PropertyMinWidth, e => e.MinWidth, (e, v) => e with { MinWidth = v }));
		properties.Add(ElementProperties.OptionalLength<SizeElement>(path, DesignerStrings.PropertyMaxWidth, e => e.MaxWidth, (e, v) => e with { MaxWidth = v }));
		properties.Add(ElementProperties.OptionalLength<SizeElement>(path, DesignerStrings.PropertyHeight, e => e.Height, (e, v) => e with { Height = v }));
		properties.Add(ElementProperties.OptionalLength<SizeElement>(path, DesignerStrings.PropertyMinHeight, e => e.MinHeight, (e, v) => e with { MinHeight = v }));
		properties.Add(ElementProperties.OptionalLength<SizeElement>(path, DesignerStrings.PropertyMaxHeight, e => e.MaxHeight, (e, v) => e with { MaxHeight = v }));
	}

	/// <summary>
	/// Adds the properties of an element's place in its parent: a row item's width, an absolute item's position and
	/// size, or a table cell's spans.
	/// </summary>
	/// <param name="properties">The list to add to.</param>
	/// <param name="parent">The parent.</param>
	/// <param name="path">Where the element is.</param>
	private static void AddPlacement(List<DesignProperty> properties, DocumentElement parent, ElementPath path)
	{
		string group = DesignerStrings.GroupPlacement;
		string millimetres = DesignerStrings.HintLength;
		string optional = DesignerStrings.HintOptionalLength;

		switch (parent)
		{
			case RowElement:
				properties.Add(PropertyFactory.Placement<RowElement>(
					path,
					group,
					DesignerStrings.PropertyWidth,
					DesignerStrings.HintItemWidth,
					(row, i) => PropertyValues.FormatItemWidth(row.Items[i].Width),
					(row, i, v) => ElementProperties.WithRowItem(row, i, row.Items[i] with { Width = PropertyValues.ParseItemWidth(v) })));
				break;

			case AbsoluteElement:
				properties.Add(PropertyFactory.Placement<AbsoluteElement>(path, group, DesignerStrings.PropertyX, millimetres, (a, i) => PropertyValues.FormatLength(a.Items[i].X), (a, i, v) => ElementProperties.WithAbsoluteItem(a, i, a.Items[i] with { X = PropertyValues.ParseLength(v) })));
				properties.Add(PropertyFactory.Placement<AbsoluteElement>(path, group, DesignerStrings.PropertyY, millimetres, (a, i) => PropertyValues.FormatLength(a.Items[i].Y), (a, i, v) => ElementProperties.WithAbsoluteItem(a, i, a.Items[i] with { Y = PropertyValues.ParseLength(v) })));
				properties.Add(PropertyFactory.Placement<AbsoluteElement>(path, group, DesignerStrings.PropertyWidth, optional, (a, i) => PropertyValues.FormatOptionalLength(a.Items[i].Width), (a, i, v) => ElementProperties.WithAbsoluteItem(a, i, a.Items[i] with { Width = PropertyValues.ParseOptionalLength(v) })));
				properties.Add(PropertyFactory.Placement<AbsoluteElement>(path, group, DesignerStrings.PropertyHeight, optional, (a, i) => PropertyValues.FormatOptionalLength(a.Items[i].Height), (a, i, v) => ElementProperties.WithAbsoluteItem(a, i, a.Items[i] with { Height = PropertyValues.ParseOptionalLength(v) })));
				break;

			case TableElement:
				properties.Add(PropertyFactory.Placement<TableElement>(path, group, DesignerStrings.PropertyColumnSpan, null, (t, i) => PropertyValues.FormatOptionalInteger(ElementProperties.Cell(t, i).ColumnSpan), (t, i, v) => ElementTree.WithCell(t, ElementTree.Locate(t, i), cell => cell with { ColumnSpan = PropertyValues.ParseInteger(v) })));
				properties.Add(PropertyFactory.Placement<TableElement>(path, group, DesignerStrings.PropertyRowSpan, null, (t, i) => PropertyValues.FormatOptionalInteger(ElementProperties.Cell(t, i).RowSpan), (t, i, v) => ElementTree.WithCell(t, ElementTree.Locate(t, i), cell => cell with { RowSpan = PropertyValues.ParseInteger(v) })));
				break;

			default:
				// Columns, layers and decorations give their children no place of their own to set
				break;
		}
	}

	/// <summary>
	/// Makes a property for a length.
	/// </summary>
	/// <typeparam name="T">The element's type.</typeparam>
	/// <param name="path">Where the element is.</param>
	/// <param name="name">The property's name.</param>
	/// <param name="read">Reads the length.</param>
	/// <param name="write">Makes the element with the length changed.</param>
	/// <returns>The property.</returns>
	private static TextDesignProperty Length<T>(ElementPath path, string name, Func<T, Length> read, Func<T, Length, T> write)
		where T : DocumentElement
	{
		return PropertyFactory.Text<T>(path, DesignerStrings.GroupElement, name, DesignerStrings.HintLength, e => PropertyValues.FormatLength(read(e)), (e, v) => write(e, PropertyValues.ParseLength(v)));
	}

	/// <summary>
	/// Makes a property for a length that may be left out.
	/// </summary>
	/// <typeparam name="T">The element's type.</typeparam>
	/// <param name="path">Where the element is.</param>
	/// <param name="name">The property's name.</param>
	/// <param name="read">Reads the length.</param>
	/// <param name="write">Makes the element with the length changed.</param>
	/// <returns>The property.</returns>
	private static TextDesignProperty OptionalLength<T>(ElementPath path, string name, Func<T, Length?> read, Func<T, Length?, T> write)
		where T : DocumentElement
	{
		return PropertyFactory.Text<T>(path, DesignerStrings.GroupElement, name, DesignerStrings.HintOptionalLength, e => PropertyValues.FormatOptionalLength(read(e)), (e, v) => write(e, PropertyValues.ParseOptionalLength(v)));
	}

	/// <summary>
	/// Makes a property for edges.
	/// </summary>
	/// <typeparam name="T">The element's type.</typeparam>
	/// <param name="path">Where the element is.</param>
	/// <param name="name">The property's name.</param>
	/// <param name="read">Reads the edges.</param>
	/// <param name="write">Makes the element with the edges changed.</param>
	/// <returns>The property.</returns>
	private static TextDesignProperty EdgesProperty<T>(ElementPath path, string name, Func<T, Edges> read, Func<T, Edges, T> write)
		where T : DocumentElement
	{
		return PropertyFactory.Text<T>(path, DesignerStrings.GroupElement, name, DesignerStrings.HintEdges, e => PropertyValues.FormatEdges(read(e)), (e, v) => write(e, PropertyValues.ParseEdges(v)));
	}

	/// <summary>
	/// Makes a property for a colour.
	/// </summary>
	/// <typeparam name="T">The element's type.</typeparam>
	/// <param name="path">Where the element is.</param>
	/// <param name="name">The property's name.</param>
	/// <param name="read">Reads the colour.</param>
	/// <param name="write">Makes the element with the colour changed.</param>
	/// <returns>The property.</returns>
	private static TextDesignProperty ColorProperty<T>(ElementPath path, string name, Func<T, Color> read, Func<T, Color, T> write)
		where T : DocumentElement
	{
		return PropertyFactory.Text<T>(path, DesignerStrings.GroupElement, name, DesignerStrings.HintColor, e => PropertyValues.FormatColor(read(e)), (e, v) => write(e, PropertyValues.ParseColor(v)));
	}

	/// <summary>
	/// Makes a copy of a row with one item changed.
	/// </summary>
	/// <param name="row">The row.</param>
	/// <param name="index">The item's index.</param>
	/// <param name="item">The new item.</param>
	/// <returns>The new row.</returns>
	private static RowElement WithRowItem(RowElement row, int index, RowItem item)
	{
		RowItem[] items = row.Items.ToArray();
		items[index] = item;

		return row with { Items = items };
	}

	/// <summary>
	/// Makes a copy of an absolute element with one item changed.
	/// </summary>
	/// <param name="absolute">The element.</param>
	/// <param name="index">The item's index.</param>
	/// <param name="item">The new item.</param>
	/// <returns>The new element.</returns>
	private static AbsoluteElement WithAbsoluteItem(AbsoluteElement absolute, int index, AbsoluteItem item)
	{
		AbsoluteItem[] items = absolute.Items.ToArray();
		items[index] = item;

		return absolute with { Items = items };
	}

	/// <summary>
	/// Gets a table's cell by its number among the table's children.
	/// </summary>
	/// <param name="table">The table.</param>
	/// <param name="index">The cell's number.</param>
	/// <returns>The cell.</returns>
	private static TableCell Cell(TableElement table, int index)
	{
		TableCellLocation location = ElementTree.Locate(table, index);

		return ElementTree.Rows(table, location.Section)[location.Row].Cells[location.Cell];
	}
}
