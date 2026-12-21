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

		// A decoration's properties are its element's
		path = Decorations.ElementOf(document, path);
		DocumentElement element = document.Get(path);
		List<DesignProperty> properties = new List<DesignProperty>();

		ElementProperties.AddOwn(properties, element, path);

		if (!path.IsRoot)
		{
			ElementProperties.AddPlacement(properties, document.Get(path.Parent()), path);
		}

		ElementProperties.AddDecorations(properties, document, path);

		// What the element is repeated over and shown when goes on the outermost of its decorations, so its border is
		// hidden with it; where they're already set further in, they're edited there
		string data = DesignerStrings.GroupData;
		string paths = DesignerStrings.HintPath;

		ElementPath[] set = Decorations.Read(document, path).Paths.Append(Decorations.ElementOf(document, path))
			.Where(at => document.Get(at) is { Repeat: not null } or { When: not null } or { Unless: not null })
			.ToArray();

		ElementPath conditions = set.Length > 0 ? set[0] : EditCommands.Wrapped(document, path);

		properties.Add(PropertyFactory.Text<DocumentElement>(conditions, data, DesignerStrings.PropertyRepeat, paths, e => PropertyValues.FormatOptionalText(e.Repeat), (e, v) => e with { Repeat = PropertyValues.ParseOptionalText(v) }));
		properties.Add(PropertyFactory.Text<DocumentElement>(conditions, data, DesignerStrings.PropertyWhen, paths, e => PropertyValues.FormatOptionalText(e.When), (e, v) => e with { When = PropertyValues.ParseOptionalText(v) }));
		properties.Add(PropertyFactory.Text<DocumentElement>(conditions, data, DesignerStrings.PropertyUnless, paths, e => PropertyValues.FormatOptionalText(e.Unless), (e, v) => e with { Unless = PropertyValues.ParseOptionalText(v) }));

		if (set.Length > 1)
		{
			properties.Add(new TextDesignProperty(data, DesignerStrings.PropertyNote, null, _ => DesignerStrings.NoteConditionsInPlaces, null) { IsMultiline = true });
		}

		return properties;
	}

	/// <summary>
	/// Adds the element's decorations as its properties (ADR 0081, D7 as amended on 2026-12-20, decorations as
	/// properties), under Layout, Appearance and Behaviour: each written in its place in the run around it, added when
	/// it's given a value and taken away when it's cleared, and the panel shown afresh after each, as what's around the
	/// element changes. A row's width for the run stays under Placement.
	/// </summary>
	/// <param name="properties">The list to add to.</param>
	/// <param name="document">The document.</param>
	/// <param name="path">The element.</param>
	private static void AddDecorations(List<DesignProperty> properties, DesignDocument document, ElementPath path)
	{
		if (document.Get(path) is PageBreakElement)
		{
			return;
		}

		DecorationRun run = Decorations.Read(document, path);
		ElementPath wrapped = run.Outermost;

		if (!wrapped.Equals(path) && !wrapped.IsRoot && document.Get(wrapped.Parent()) is PanelElement { Mode: PanelMode.StackHorizontally } row)
		{
			ElementProperties.AddPlacement(properties, row, wrapped);
		}

		// Layout: the size, the alignment, and the margin and padding
		string layout = DesignerStrings.GroupLayout;
		properties.Add(ElementProperties.SizeProperty(path, DesignerStrings.PropertyWidth, size => size.Width, (size, value) => size with { Width = value }));
		properties.Add(ElementProperties.SizeProperty(path, DesignerStrings.PropertyHeight, size => size.Height, (size, value) => size with { Height = value }));
		properties.Add(ElementProperties.SizeProperty(path, DesignerStrings.PropertyMinHeight, size => size.MinHeight, (size, value) => size with { MinHeight = value }));

		if (Alignments.CanAlign(document, path))
		{
			properties.Add(new ChoiceDesignProperty(
				layout,
				DesignerStrings.PropertyAlignment,
				EnumChoices.Names<ElementAlignment>(),
				changed => (int)Alignments.Across(changed, path),
				(changed, index) => Alignments.SetAcross(changed, path, (ElementAlignment)index).Document) { Restructures = true });

			properties.Add(new ChoiceDesignProperty(
				layout,
				DesignerStrings.PropertyVerticalAlignment,
				EnumChoices.Names<VerticalAlignment>(),
				changed => (int)Alignments.Down(changed, path),
				(changed, index) => Alignments.SetDown(changed, path, (VerticalAlignment)index).Document) { Restructures = true });
		}

		// Without a border or a background, a margin and a padding are the same space, so it's just padding
		bool framed = run[DecorationSlot.Border] is not null || run[DecorationSlot.Background] is not null;

		if (framed)
		{
			properties.Add(ElementProperties.SpaceProperty(path, DecorationSlot.Margin, DesignerStrings.PropertyMargin));
		}

		properties.Add(ElementProperties.SpaceProperty(path, DecorationSlot.Padding, DesignerStrings.PropertyPadding));

		// Appearance: the border, the background and the text style for what's inside
		string appearance = DesignerStrings.GroupAppearance;
		properties.Add(ElementProperties.DecorationText(
			path,
			appearance,
			DecorationSlot.Border,
			DesignerStrings.PropertyBorder,
			DesignerStrings.HintOptionalEdges,
			decoration => decoration is BorderElement border ? PropertyValues.FormatEdges(border.Thickness) : string.Empty,
			(decoration, value) => value.Trim().Length == 0 ? null : ((decoration as BorderElement) ?? new BorderElement { Content = Decorations.Nothing }) with { Thickness = PropertyValues.ParseEdges(value) }));

		if (run[DecorationSlot.Border] is not null)
		{
			properties.Add(ElementProperties.DecorationText(
				path,
				appearance,
				DecorationSlot.Border,
				DesignerStrings.PropertyBorderColor,
				DesignerStrings.HintColor,
				decoration => decoration is BorderElement border ? PropertyValues.FormatColor(border.Color) : string.Empty,
				(decoration, value) => ((BorderElement)decoration!) with { Color = PropertyValues.ParseColor(value) }));
		}

		properties.Add(ElementProperties.DecorationText(
			path,
			appearance,
			DecorationSlot.Background,
			DesignerStrings.PropertyBackground,
			DesignerStrings.HintOptionalColor,
			decoration => decoration is BackgroundElement background ? PropertyValues.FormatColor(background.Color) : string.Empty,
			(decoration, value) => PropertyValues.ParseOptionalColor(value) is Color color
				? ((decoration as BackgroundElement) ?? new BackgroundElement { Content = Decorations.Nothing }) with { Color = color }
				: null));

		// Text has a style of its own; what holds text can give it one, and text already given one can lose it
		ElementPath? styled = run[DecorationSlot.TextStyle];

		if (document.Get(path) is not TextElement || styled is not null)
		{
			properties.Add(ElementProperties.DecorationFlag(
				path,
				appearance,
				DecorationSlot.TextStyle,
				DesignerStrings.PropertyOwnTextStyle,
				changed => new DefaultTextStyleElement { Style = changed.DefaultTextStyle, Content = Decorations.Nothing }));
		}

		if (styled is not null && document.Get(path) is not TextElement)
		{
			properties.AddRange(TextStyleProperties.For(
				DesignerStrings.GroupTextStyle,
				changed => ((DefaultTextStyleElement)changed.Get(Decorations.Read(changed, path)[DecorationSlot.TextStyle]!)).Style,
				(changed, change) =>
				{
					ElementPath at = Decorations.Read(changed, path)[DecorationSlot.TextStyle]!;
					DefaultTextStyleElement decoration = (DefaultTextStyleElement)changed.Get(at);

					return changed.With(at, decoration with { Style = change(decoration.Style) });
				}));
		}

		// Behaviour: kept together, and shown once
		string behaviour = DesignerStrings.GroupBehaviour;
		properties.Add(ElementProperties.DecorationFlag(path, behaviour, DecorationSlot.KeepTogether, DesignerStrings.PropertyKeepTogether, _ => new KeepTogetherElement { Content = Decorations.Nothing }));
		properties.Add(ElementProperties.DecorationFlag(path, behaviour, DecorationSlot.ShowOnce, DesignerStrings.PropertyShowOnce, _ => new ShowOnceElement { Content = Decorations.Nothing }));

		if (!run.InOrder)
		{
			properties.Add(new TextDesignProperty(behaviour, DesignerStrings.PropertyNote, null, _ => DesignerStrings.NoteDecorationsOutOfOrder, null) { IsMultiline = true });
		}
	}

	/// <summary>
	/// Makes a property for one of the size around an element, taking the size away when it's left with none.
	/// </summary>
	/// <param name="path">The element.</param>
	/// <param name="name">The property's name.</param>
	/// <param name="read">Reads the value from the size.</param>
	/// <param name="write">Makes the size with the value changed.</param>
	/// <returns>The property.</returns>
	private static TextDesignProperty SizeProperty(ElementPath path, string name, Func<SizeElement, Length?> read, Func<SizeElement, Length?, SizeElement> write)
	{
		return ElementProperties.DecorationText(
			path,
			DesignerStrings.GroupLayout,
			DecorationSlot.Size,
			name,
			DesignerStrings.HintOptionalLength,
			decoration => decoration is SizeElement size ? PropertyValues.FormatOptionalLength(read(size)) : string.Empty,
			(decoration, value) =>
			{
				SizeElement size = write((decoration as SizeElement) ?? new SizeElement { Content = Decorations.Nothing }, PropertyValues.ParseOptionalLength(value));

				return size is { Width: null, MinWidth: null, MaxWidth: null, Height: null, MinHeight: null, MaxHeight: null } ? null : size;
			});
	}

	/// <summary>
	/// Makes a property for the margin or the padding around an element, taken away when it's cleared.
	/// </summary>
	/// <param name="path">The element.</param>
	/// <param name="slot">The margin's slot or the padding's.</param>
	/// <param name="name">The property's name.</param>
	/// <returns>The property.</returns>
	private static TextDesignProperty SpaceProperty(ElementPath path, DecorationSlot slot, string name)
	{
		return ElementProperties.DecorationText(
			path,
			DesignerStrings.GroupLayout,
			slot,
			name,
			DesignerStrings.HintOptionalEdges,
			decoration => decoration is PaddingElement padding ? PropertyValues.FormatEdges(padding.Padding) : string.Empty,
			(decoration, value) => value.Trim().Length == 0 ? null : ((decoration as PaddingElement) ?? new PaddingElement { Content = Decorations.Nothing }) with { Padding = PropertyValues.ParseEdges(value) });
	}

	/// <summary>
	/// Makes a typed property for a decoration around an element, written in its place in the run.
	/// </summary>
	/// <param name="path">The element.</param>
	/// <param name="group">The heading it's shown under.</param>
	/// <param name="slot">The decoration's slot.</param>
	/// <param name="name">The property's name.</param>
	/// <param name="hint">What can be typed.</param>
	/// <param name="read">Reads the value from the decoration, or from none.</param>
	/// <param name="write">Makes the decoration with the value, from the one there or none, or none to take it away.</param>
	/// <returns>The property.</returns>
	private static TextDesignProperty DecorationText(ElementPath path, string group, DecorationSlot slot, string name, string hint, Func<DecorationElement?, string> read, Func<DecorationElement?, string, DecorationElement?> write)
	{
		return new TextDesignProperty(
			group,
			name,
			hint,
			document => read(Decorations.Read(document, path)[slot] is ElementPath at ? (DecorationElement)document.Get(at) : null),
			(document, value) => Decorations.Set(document, path, slot, decoration => write(decoration, value)).Document) { Restructures = true };
	}

	/// <summary>
	/// Makes an on-or-off property for a decoration around an element, added when it's turned on.
	/// </summary>
	/// <param name="path">The element.</param>
	/// <param name="group">The heading it's shown under.</param>
	/// <param name="slot">The decoration's slot.</param>
	/// <param name="name">The property's name.</param>
	/// <param name="make">Makes the decoration, for the document.</param>
	/// <returns>The property.</returns>
	private static BooleanDesignProperty DecorationFlag(ElementPath path, string group, DecorationSlot slot, string name, Func<DesignDocument, DecorationElement> make)
	{
		return new BooleanDesignProperty(
			group,
			name,
			document => Decorations.Read(document, path)[slot] is not null,
			(document, on) => Decorations.Set(document, path, slot, decoration => on ? decoration ?? make(document) : null).Document) { Restructures = true };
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
			case PanelElement { Mode: PanelMode.StackVertically or PanelMode.StackHorizontally }:
				properties.Add(ElementProperties.Length<PanelElement>(path, DesignerStrings.PropertySpacing, e => e.Spacing, (e, v) => e with { Spacing = v }));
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

			default:
				// Layers and page breaks have no properties of their own; decorations are their element's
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

		// The picture is embedded, kept in the template's file, so nothing depends on where it came from
		properties.Add(new ActionDesignProperty(group, DesignerStrings.ActionChooseImage, path, DesignAction.ChooseImage, document => true) { IsMain = true });
		properties.Add(new ActionDesignProperty(group, DesignerStrings.ActionRemoveImage, path, DesignAction.RemoveImage, document => document.Get(path) is ImageElement { Image: not null }));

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
			case PanelElement { Mode: PanelMode.StackHorizontally }:
				properties.Add(PropertyFactory.Placement<PanelElement>(
					path,
					group,
					DesignerStrings.PropertyWidth,
					DesignerStrings.HintItemWidth,
					(row, i) => PropertyValues.FormatItemWidth(Panels.RowWidth(row.Items[i])),
					(row, i, v) => ElementProperties.WithItem(row, i, row.Items[i] with { Width = PropertyValues.ParseItemWidth(v) })));
				break;

			case PanelElement { Mode: PanelMode.Absolute } absolute when !absolute.Items[path.Indexes[^1]].Fill:
				properties.Add(PropertyFactory.Placement<PanelElement>(path, group, DesignerStrings.PropertyX, millimetres, (a, i) => PropertyValues.FormatLength(a.Items[i].X ?? Documents.Length.Zero), (a, i, v) => ElementProperties.WithItem(a, i, a.Items[i] with { X = PropertyValues.ParseLength(v) })));
				properties.Add(PropertyFactory.Placement<PanelElement>(path, group, DesignerStrings.PropertyY, millimetres, (a, i) => PropertyValues.FormatLength(a.Items[i].Y ?? Documents.Length.Zero), (a, i, v) => ElementProperties.WithItem(a, i, a.Items[i] with { Y = PropertyValues.ParseLength(v) })));
				properties.Add(PropertyFactory.Placement<PanelElement>(path, group, DesignerStrings.PropertyWidth, optional, (a, i) => PropertyValues.FormatOptionalLength(Panels.PlacedWidthOf(a.Items[i])), (a, i, v) => ElementProperties.WithItem(a, i, a.Items[i] with { Width = PropertyValues.ParseOptionalLength(v) is Documents.Length width ? ItemWidth.Fixed(width) : null })));
				properties.Add(PropertyFactory.Placement<PanelElement>(path, group, DesignerStrings.PropertyHeight, optional, (a, i) => PropertyValues.FormatOptionalLength(a.Items[i].Height), (a, i, v) => ElementProperties.WithItem(a, i, a.Items[i] with { Height = PropertyValues.ParseOptionalLength(v) })));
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
	/// Makes a copy of a panel with one item changed.
	/// </summary>
	/// <param name="panel">The panel.</param>
	/// <param name="index">The item's index.</param>
	/// <param name="item">The new item.</param>
	/// <returns>The new panel.</returns>
	private static PanelElement WithItem(PanelElement panel, int index, PanelItem item)
	{
		PanelItem[] items = panel.Items.ToArray();
		items[index] = item;

		return panel with { Items = items };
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
