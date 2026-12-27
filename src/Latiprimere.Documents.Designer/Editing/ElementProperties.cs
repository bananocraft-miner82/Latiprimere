using Latiprimere.Documents.Designer.Resources;
using Latiprimere.Documents.Elements;
using Latiprimere.Documents.Templates;

namespace Latiprimere.Documents.Designer.Editing;

/// <summary>
/// The properties the properties panel shows for an element (ADR 0081, D7): its own, those of its place in its
/// parent, such as a row item's width or an absolute item's position, and the data it's repeated over or shown for.
/// </summary>
internal static class ElementProperties
{
	/// <summary>What up and down start a barcode's module width from, in millimetres: a common one, 13 mil.</summary>
	private const double ModuleStart = 0.33;

	/// <summary>
	/// Gets an element's properties.
	/// </summary>
	/// <param name="document">The document.</param>
	/// <param name="path">Where the element is.</param>
	/// <param name="page">Measures things on the pages, or <see langword="null"/> where there are none.</param>
	/// <returns>Its properties, in the order shown.</returns>
	public static IReadOnlyList<DesignProperty> For(DesignDocument document, ElementPath path, PageMeasures? page = null)
	{
		ArgumentNullException.ThrowIfNull(document);
		ArgumentNullException.ThrowIfNull(path);

		// A decoration's properties are its element's
		path = Decorations.ElementOf(document, path);
		DocumentElement element = document.Get(path);
		List<DesignProperty> properties = new List<DesignProperty>();

		ElementProperties.AddOwn(properties, document, element, path, page);

		if (!path.IsRoot)
		{
			ElementProperties.AddPlacement(properties, document, document.Get(path.Parent()), path, page);
		}

		ElementProperties.AddDecorations(properties, document, path, page);

		// What the element is repeated over and shown when goes on the outermost of its decorations, so its border is
		// hidden with it; where they're already set further in, they're edited there
		string data = DesignerStrings.GroupData;
		string paths = DesignerStrings.HintPath;
		string condition = DesignerStrings.HintCondition;

		ElementPath[] set = Decorations.Read(document, path).Paths.Append(Decorations.ElementOf(document, path))
			.Where(at => document.Get(at) is { Repeat: not null } or { When: not null } or { Unless: not null })
			.ToArray();

		ElementPath conditions = set.Length > 0 ? set[0] : EditCommands.Wrapped(document, path);
		OutlineTarget target = OutlineTarget.Element(conditions);

		properties.Add(PropertyFactory.Text<DocumentElement>(conditions, data, DesignerStrings.PropertyRepeat, paths, e => PropertyValues.FormatOptionalText(e.Repeat), (e, v) => e with { Repeat = PropertyValues.ParseOptionalText(v) }, new PathInput(TemplatePathUse.Repeat, target, isPlaceholder: false)));
		properties.Add(PropertyFactory.Text<DocumentElement>(conditions, data, DesignerStrings.PropertyWhen, condition, e => PropertyValues.FormatOptionalText(e.When), (e, v) => e with { When = PropertyValues.ParseOptionalText(v) }, new PathInput(TemplatePathUse.Condition, target, isPlaceholder: false)));
		properties.Add(PropertyFactory.Text<DocumentElement>(conditions, data, DesignerStrings.PropertyUnless, condition, e => PropertyValues.FormatOptionalText(e.Unless), (e, v) => e with { Unless = PropertyValues.ParseOptionalText(v) }, new PathInput(TemplatePathUse.Condition, target, isPlaceholder: false)));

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
	/// <param name="page">Measures things on the pages, or <see langword="null"/>.</param>
	private static void AddDecorations(List<DesignProperty> properties, DesignDocument document, ElementPath path, PageMeasures? page)
	{
		if (document.Get(path) is PageBreakElement)
		{
			return;
		}

		DecorationRun run = Decorations.Read(document, path);
		ElementPath wrapped = run.Outermost;

		if (!wrapped.Equals(path) && !wrapped.IsRoot && document.Get(wrapped.Parent()) is PanelElement { Mode: not PanelMode.StackVertically } holder)
		{
			ElementProperties.AddPlacement(properties, document, holder, wrapped, page);
		}

		// Layout: the size, the alignment, and the margin and padding
		string layout = DesignerStrings.GroupLayout;

		// Up and down on a size it hasn't been given start from the one it has on the page, that of what a size would
		// go around
		ElementPath sized = run[DecorationSlot.Margin] ?? run[DecorationSlot.Border] ?? run[DecorationSlot.Background] ?? run[DecorationSlot.Padding] ?? run[DecorationSlot.TextStyle] ?? path;
		Func<double?> width = () => page?.Size(sized) is (double across, _) ? ElementProperties.Shown(across) : null;
		Func<double?> height = () => page?.Size(sized) is (_, double down) ? ElementProperties.Shown(down) : null;

		// A placed item has its size under Placement, unless there's one inside the item as well
		bool placed = !wrapped.IsRoot && document.Get(wrapped.Parent()) is PanelElement { Mode: PanelMode.Absolute } panel && !panel.Items[wrapped.Indexes[^1]].Fill;

		if (!placed || run[DecorationSlot.Size] is not null)
		{
			properties.Add(ElementProperties.SizeProperty(path, DesignerStrings.PropertyWidth, width, size => size.Width, (size, value) => size with { Width = value }));
			properties.Add(ElementProperties.SizeProperty(path, DesignerStrings.PropertyHeight, height, size => size.Height, (size, value) => size with { Height = value }));
			properties.Add(ElementProperties.SizeProperty(path, DesignerStrings.PropertyMinHeight, height, size => size.MinHeight, (size, value) => size with { MinHeight = value }));
		}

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
			(decoration, value) => value.Trim().Length == 0 ? null : ((decoration as BorderElement) ?? new BorderElement { Content = Decorations.Nothing }) with { Thickness = PropertyValues.ParseEdges(value) },
			new EdgesInput { IsOptional = true }));

		if (run[DecorationSlot.Border] is not null)
		{
			properties.Add(ElementProperties.DecorationText(
				path,
				appearance,
				DecorationSlot.Border,
				DesignerStrings.PropertyBorderColor,
				DesignerStrings.HintColor,
				decoration => decoration is BorderElement border ? PropertyValues.FormatColor(border.Color) : string.Empty,
				(decoration, value) => ((BorderElement)decoration!) with { Color = PropertyValues.ParseColor(value) },
				new ColorInput()));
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
				: null,
			new ColorInput { IsOptional = true }));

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
	/// <param name="start">Gives what up and down start from when it has none, in millimetres.</param>
	/// <param name="read">Reads the value from the size.</param>
	/// <param name="write">Makes the size with the value changed.</param>
	/// <returns>The property.</returns>
	private static TextDesignProperty SizeProperty(ElementPath path, string name, Func<double?> start, Func<SizeElement, Length?> read, Func<SizeElement, Length?, SizeElement> write)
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
			},
			NumberInput.Length(isOptional: true, start));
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
			(decoration, value) => value.Trim().Length == 0 ? null : ((decoration as PaddingElement) ?? new PaddingElement { Content = Decorations.Nothing }) with { Padding = PropertyValues.ParseEdges(value) },
			new EdgesInput { IsOptional = true });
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
	/// <param name="input">What sort of value it takes.</param>
	/// <returns>The property.</returns>
	private static TextDesignProperty DecorationText(ElementPath path, string group, DecorationSlot slot, string name, string hint, Func<DecorationElement?, string> read, Func<DecorationElement?, string, DecorationElement?> write, PropertyInput input)
	{
		return new TextDesignProperty(
			group,
			name,
			hint,
			document => read(Decorations.Read(document, path)[slot] is ElementPath at ? (DecorationElement)document.Get(at) : null),
			(document, value) => Decorations.Set(document, path, slot, decoration => write(decoration, value)).Document) { Restructures = true, Input = input };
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
	/// <param name="document">The document.</param>
	/// <param name="element">The element.</param>
	/// <param name="path">Where it is.</param>
	/// <param name="page">Measures things on the pages, or <see langword="null"/>.</param>
	private static void AddOwn(List<DesignProperty> properties, DesignDocument document, DocumentElement element, ElementPath path, PageMeasures? page)
	{
		switch (element)
		{
			case PanelElement panel:
				properties.Add(new ChoiceDesignProperty(
					DesignerStrings.GroupElement,
					DesignerStrings.PropertyMode,
					EnumChoices.Names<PanelMode>(),
					changed => EnumChoices.IndexOf(((PanelElement)changed.Get(path)).Mode),
					(changed, index) => PanelModes.Set(changed, path, EnumChoices.Values<PanelMode>()[index], page)) { Restructures = true, NeedsRoom = true });

				// Placed items have no space between them but what their places leave
				if (panel.Mode != PanelMode.Absolute)
				{
					properties.Add(ElementProperties.Length<PanelElement>(path, DesignerStrings.PropertySpacing, e => e.Spacing, (e, v) => e with { Spacing = v }));
				}

				if (Panels.IsFlowing(panel))
				{
					properties.Add(ElementProperties.Length<PanelElement>(path, DesignerStrings.PropertyLineSpacing, e => e.LineSpacing, (e, v) => e with { LineSpacing = v }));
				}

				break;

			case TableElement:
				ElementProperties.AddTable(properties, path);
				break;

			case TextElement text:
				ElementProperties.AddText(properties, path, text, document);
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

		properties.Add(PropertyFactory.Text<TableElement>(path, group, DesignerStrings.PropertyColumns, DesignerStrings.HintColumns, e => PropertyValues.FormatOptionalInteger(e.Columns.Count), (e, v) => TableEdits.WithColumnCount(e, PropertyValues.ParseInteger(v)), NumberInput.Whole(1, TableEdits.MostTyped)));
		properties.Add(PropertyFactory.Text<TableElement>(path, group, DesignerStrings.PropertyRows, DesignerStrings.HintRows, e => PropertyValues.FormatOptionalInteger(e.Rows.Count), (e, v) => TableEdits.WithRowCount(e, PropertyValues.ParseInteger(v)), NumberInput.Whole(0, TableEdits.MostTyped)));
		properties.Add(ElementProperties.EdgesProperty<TableElement>(path, DesignerStrings.PropertyCellPadding, e => e.CellPadding, (e, v) => e with { CellPadding = v }));
		properties.Add(PropertyFactory.Text<TableElement>(path, group, DesignerStrings.PropertyAlternateRowBackground, DesignerStrings.HintOptionalColor, e => PropertyValues.FormatOptionalColor(e.AlternateRowBackground), (e, v) => e with { AlternateRowBackground = PropertyValues.ParseOptionalColor(v) }, new ColorInput { IsOptional = true }));

		// The header's text, in a style of its own from the one around the table
		string header = DesignerStrings.GroupHeaderText;

		properties.AddRange(TextStyleProperties.For(
			header,
			document => ((TableElement)document.Get(path)).HeaderStyle ?? document.StyleAround(path),
			(document, change) =>
			{
				TableElement table = (TableElement)document.Get(path);

				return document.With(path, table with { HeaderStyle = change(table.HeaderStyle ?? document.StyleAround(path)) });
			}));
		properties.Add(PropertyFactory.Text<TableElement>(path, header, DesignerStrings.PropertyBackground, DesignerStrings.HintOptionalColor, e => PropertyValues.FormatOptionalColor(e.HeaderBackground), (e, v) => e with { HeaderBackground = PropertyValues.ParseOptionalColor(v) }, new ColorInput { IsOptional = true }));

		properties.Add(ElementProperties.LinesAt(path, DesignerStrings.PropertyLinesOuter, lines => lines.Outer, (lines, v) => lines with { Outer = v }));
		properties.Add(ElementProperties.LinesAt(path, DesignerStrings.PropertyLinesUnderHeader, lines => lines.UnderHeader, (lines, v) => lines with { UnderHeader = v }));
		properties.Add(ElementProperties.LinesAt(path, DesignerStrings.PropertyLinesBetweenRows, lines => lines.BetweenRows, (lines, v) => lines with { BetweenRows = v }));
		properties.Add(ElementProperties.LinesAt(path, DesignerStrings.PropertyLinesBetweenColumns, lines => lines.BetweenColumns, (lines, v) => lines with { BetweenColumns = v }));

		string lined = DesignerStrings.GroupLines;
		NumberInput thickness = new NumberInput { Unit = DesignerStrings.UnitMillimetres, IsLength = true, Least = 0, IsLeastExcluded = true, Step = 0.1, FineStep = 0.05 };

		properties.Add(PropertyFactory.Text<TableElement>(path, lined, DesignerStrings.PropertyThickness, DesignerStrings.HintLength, e => PropertyValues.FormatLength((e.Lines ?? ElementProperties.NoLines).Thickness), (e, v) => e with { Lines = (e.Lines ?? ElementProperties.NoLines) with { Thickness = PropertyValues.ParseLength(v) } }, thickness));
		properties.Add(PropertyFactory.Text<TableElement>(path, lined, DesignerStrings.PropertyColor, DesignerStrings.HintColor, e => PropertyValues.FormatColor((e.Lines ?? ElementProperties.NoLines).Color), (e, v) => e with { Lines = (e.Lines ?? ElementProperties.NoLines) with { Color = PropertyValues.ParseColor(v) } }, new ColorInput()));
		properties.Add(PropertyFactory.Choice<TableElement, LineStyle>(path, lined, DesignerStrings.PropertyLineStyle, e => (e.Lines ?? ElementProperties.NoLines).Style, (e, v) => e with { Lines = (e.Lines ?? ElementProperties.NoLines) with { Style = v } }));
	}

	/// <summary>
	/// Makes the property for whether a table has its lines in one of their places.
	/// </summary>
	/// <param name="path">Where the table is.</param>
	/// <param name="name">The property's name.</param>
	/// <param name="read">Reads whether it has them.</param>
	/// <param name="write">Makes the lines with it changed.</param>
	/// <returns>The property.</returns>
	private static BooleanDesignProperty LinesAt(ElementPath path, string name, Func<TableLines, bool> read, Func<TableLines, bool, TableLines> write)
	{
		return PropertyFactory.Boolean<TableElement>(path, DesignerStrings.GroupLines, name, e => read(e.Lines ?? ElementProperties.NoLines), (e, v) => e with { Lines = write(e.Lines ?? ElementProperties.NoLines, v) });
	}

	/// <summary>
	/// Gets the properties of a table's cell: how many columns and rows it spans.
	/// </summary>
	/// <param name="content">Where what's in the cell is, with its decorations.</param>
	/// <returns>The properties.</returns>
	public static IReadOnlyList<DesignProperty> ForCell(ElementPath content)
	{
		ArgumentNullException.ThrowIfNull(content);

		List<DesignProperty> properties = new List<DesignProperty>();
		ElementProperties.AddSpans(properties, content, DesignerStrings.GroupCell);

		return properties;
	}

	/// <summary>
	/// Gets the properties of a table's column: its width, and the alignment of what's in its cells.
	/// </summary>
	/// <param name="document">The document.</param>
	/// <param name="table">Where the table is.</param>
	/// <param name="column">The column's index.</param>
	/// <param name="page">Measures things on the pages, or <see langword="null"/>.</param>
	/// <returns>The properties.</returns>
	public static IReadOnlyList<DesignProperty> ForColumn(DesignDocument document, ElementPath table, int column, PageMeasures? page)
	{
		ArgumentNullException.ThrowIfNull(document);
		ArgumentNullException.ThrowIfNull(table);

		string group = DesignerStrings.GroupColumn;
		List<DesignProperty> properties = new List<DesignProperty>();

		TableElement with(TableElement element, TableColumn changed)
		{
			TableColumn[] columns = element.Columns.ToArray();
			columns[column] = changed;

			return element with { Columns = columns };
		}

		ElementProperties.AddItemWidth(
			properties,
			group,
			DesignerStrings.PropertyColumnWidth,
			document,
			changed => ((TableElement)changed.Get(table)).Columns[column].Width,
			(changed, width) =>
			{
				TableElement element = (TableElement)changed.Get(table);

				return changed.With(table, with(element, element.Columns[column] with { Width = width }));
			},
			() => page?.ColumnWidth(table, column));

		// Left is how a cell is with no alignment of its column's, where its own is kept
		properties.Add(PropertyFactory.Choice<TableElement, HorizontalAlignment>(table, group, DesignerStrings.PropertyAlignment, e => e.Columns[column].Alignment ?? HorizontalAlignment.Left, (e, v) => with(e, e.Columns[column] with { Alignment = v == HorizontalAlignment.Left ? null : v })));

		return properties;
	}

	/// <summary>
	/// Adds how many columns and rows a table's cell spans.
	/// </summary>
	/// <param name="properties">The list to add to.</param>
	/// <param name="path">Where what's in the cell is, with its decorations.</param>
	/// <param name="group">The heading they go under.</param>
	private static void AddSpans(List<DesignProperty> properties, ElementPath path, string group)
	{
		properties.Add(PropertyFactory.Placement<TableElement>(path, group, DesignerStrings.PropertyColumnSpan, null, (t, i) => PropertyValues.FormatOptionalInteger(ElementProperties.Cell(t, i).ColumnSpan), (t, i, v) => ElementTree.WithCell(t, ElementTree.Locate(t, i), cell => cell with { ColumnSpan = PropertyValues.ParseInteger(v) }), NumberInput.Whole(1)));
		properties.Add(PropertyFactory.Placement<TableElement>(path, group, DesignerStrings.PropertyRowSpan, null, (t, i) => PropertyValues.FormatOptionalInteger(ElementProperties.Cell(t, i).RowSpan), (t, i, v) => ElementTree.WithCell(t, ElementTree.Locate(t, i), cell => cell with { RowSpan = PropertyValues.ParseInteger(v) }), NumberInput.Whole(1)));
	}

	/// <summary>
	/// Adds a text element's properties, its style applied to every run.
	/// </summary>
	/// <param name="properties">The list to add to.</param>
	/// <param name="path">Where the text is.</param>
	/// <param name="element">The text.</param>
	/// <param name="of">The document it's in.</param>
	private static void AddText(List<DesignProperty> properties, ElementPath path, TextElement element, DesignDocument of)
	{
		// Only a page number in a format of its own, set in code, can't be written in the text
		bool canEditText = TextRuns.CanEdit(element.Runs);
		string group = DesignerStrings.GroupElement;

		properties.Add(new TextDesignProperty(
			group,
			DesignerStrings.PropertyText,
			canEditText ? DesignerStrings.HintText : DesignerStrings.TextNumberFormatted,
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
			IsContent = true
		});

		ElementProperties.AddFormats(properties, path, element);

		properties.Add(PropertyFactory.Choice<TextElement, TextAlignment>(path, group, DesignerStrings.PropertyAlignment, e => e.Alignment, (e, v) => e with { Alignment = v }));
		properties.Add(PropertyFactory.Text<TextElement>(path, group, DesignerStrings.PropertyMaxLines, DesignerStrings.HintOptional, e => PropertyValues.FormatOptionalInteger(e.MaxLines), (e, v) => e with { MaxLines = PropertyValues.ParseOptionalInteger(v) }, NumberInput.Whole(1, isOptional: true)));
		properties.Add(PropertyFactory.Boolean<TextElement>(path, group, DesignerStrings.PropertyEllipsis, e => e.Ellipsis, (e, v) => e with { Ellipsis = v }));
		properties.Add(PropertyFactory.Text<TextElement>(path, group, DesignerStrings.PropertyMinimumLines, null, e => PropertyValues.FormatOptionalInteger(e.MinimumLinesAtPageBreak), (e, v) => e with { MinimumLinesAtPageBreak = PropertyValues.ParseInteger(v) }, NumberInput.Whole(1)));

		// Parts in different styles share the style's properties, as several elements do, so each keeps what isn't changed
		properties.AddRange(element.Runs.Select(run => run.Style).Distinct().Count() <= 1
			? ElementProperties.StyleOfRuns(path, null)
			: SharedProperties.Together(of, Enumerable.Range(0, element.Runs.Count).Select(run => ElementProperties.StyleOfRuns(path, run))));
	}

	/// <summary>
	/// Gets the properties of the style of a text's runs.
	/// </summary>
	/// <param name="path">Where the text is.</param>
	/// <param name="only">The run, or <see langword="null"/> for all of them, which have one style.</param>
	/// <returns>The properties.</returns>
	private static IReadOnlyList<DesignProperty> StyleOfRuns(ElementPath path, int? only)
	{
		return TextStyleProperties.For(
			DesignerStrings.GroupTextStyle,
			document => ((TextElement)document.Get(path)).Runs.ElementAtOrDefault(only ?? 0)?.Style ?? document.StyleAround(path),
			(document, change) =>
			{
				TextElement text = (TextElement)document.Get(path);
				TextStyle around = document.StyleAround(path);
				TextRun[] runs = text.Runs.Select((run, index) => only is null || index == only ? run with { Style = change(run.Style ?? around) } : run).ToArray();

				return document.With(path, text with { Runs = runs });
			});
	}

	/// <summary>
	/// Adds how each of a text's placeholders is written: a format for its value.
	/// </summary>
	/// <param name="properties">The list to add to.</param>
	/// <param name="path">Where the text is.</param>
	/// <param name="element">The text.</param>
	private static void AddFormats(List<DesignProperty> properties, ElementPath path, TextElement element)
	{
		for (int index = 0; index < element.Runs.Count; index++)
		{
			if (element.Runs[index] is not PlaceholderRun { Placeholder: Placeholder placeholder })
			{
				continue;
			}

			int at = index;

			properties.Add(PropertyFactory.Text<TextElement>(
				path,
				DesignerStrings.GroupElement,
				DesignerStrings.FormatPropertyFormatOf(placeholder.Path),
				DesignerStrings.ModelFormatHint,
				e => (e.Runs[at] as PlaceholderRun)?.Placeholder.Format ?? string.Empty,
				(e, v) =>
				{
					PlaceholderRun run = (PlaceholderRun)e.Runs[at];
					TextRun[] runs = e.Runs.ToArray();
					runs[at] = run with { Placeholder = Placeholder.For(run.Placeholder.Path, v.Length == 0 ? null : v, run.Placeholder.Default) };

					return e with { Runs = runs };
				},
				new FormatInput(OutlineTarget.Element(path), placeholder.Path)));
		}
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
			},
			new PathInput(TemplatePathUse.Image, OutlineTarget.Element(path), isPlaceholder: true),
			isContent: true));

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
			},
			new PathInput(TemplatePathUse.Text, OutlineTarget.Element(path), isPlaceholder: true),
			isContent: true));

		// A module is a third of a millimetre or so, too thin for a length's steps
		NumberInput module = new NumberInput { Unit = DesignerStrings.UnitMillimetres, IsLength = true, IsOptional = true, Least = 0, IsLeastExcluded = true, Step = 0.05, FineStep = 0.01, Start = () => ElementProperties.ModuleStart };
		properties.Add(PropertyFactory.Text<BarcodeElement>(path, group, DesignerStrings.PropertyModuleWidth, DesignerStrings.HintOptionalLength, e => PropertyValues.FormatOptionalLength(e.ModuleWidth), (e, v) => e with { ModuleWidth = PropertyValues.ParseOptionalLength(v) }, module));
		properties.Add(ElementProperties.OptionalLength<BarcodeElement>(path, DesignerStrings.PropertyHeight, e => e.Height, (e, v) => e with { Height = v }));
		properties.Add(PropertyFactory.Boolean<BarcodeElement>(path, group, DesignerStrings.PropertyShowText, e => e.ShowText, (e, v) => e with { ShowText = v }));
		properties.Add(PropertyFactory.Choice<BarcodeElement, QrErrorCorrection>(path, group, DesignerStrings.PropertyQrErrorCorrection, e => e.QrErrorCorrection, (e, v) => e with { QrErrorCorrection = v }));
		properties.Add(PropertyFactory.Text<BarcodeElement>(path, group, DesignerStrings.PropertyPdf417ErrorCorrection, DesignerStrings.HintOptional, e => PropertyValues.FormatOptionalInteger(e.Pdf417ErrorCorrectionLevel), (e, v) => e with { Pdf417ErrorCorrectionLevel = PropertyValues.ParseOptionalInteger(v) }, NumberInput.Whole(0, 8, isOptional: true)));
		properties.Add(PropertyFactory.Text<BarcodeElement>(path, group, DesignerStrings.PropertyPdf417Columns, DesignerStrings.HintOptional, e => PropertyValues.FormatOptionalInteger(e.Pdf417Columns), (e, v) => e with { Pdf417Columns = PropertyValues.ParseOptionalInteger(v) }, NumberInput.Whole(1, 30, isOptional: true)));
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

		properties.Add(PropertyFactory.Text<ShapeElement>(path, group, DesignerStrings.PropertyFill, colour, e => PropertyValues.FormatOptionalColor(e.Fill), (e, v) => e with { Fill = PropertyValues.ParseOptionalColor(v) }, new ColorInput { IsOptional = true }));
		properties.Add(PropertyFactory.Text<ShapeElement>(path, group, DesignerStrings.PropertyStroke, colour, e => PropertyValues.FormatOptionalColor(e.Stroke), (e, v) => e with { Stroke = PropertyValues.ParseOptionalColor(v) }, new ColorInput { IsOptional = true }));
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
	/// <param name="document">The document.</param>
	/// <param name="parent">The parent.</param>
	/// <param name="path">Where the element is.</param>
	/// <param name="page">Measures things on the pages, or <see langword="null"/>.</param>
	private static void AddPlacement(List<DesignProperty> properties, DesignDocument document, DocumentElement parent, ElementPath path, PageMeasures? page)
	{
		string group = DesignerStrings.GroupPlacement;
		string millimetres = DesignerStrings.HintLength;
		string optional = DesignerStrings.HintOptionalLength;

		// A placed item may start left of its panel, or above it
		NumberInput position = new NumberInput { Unit = DesignerStrings.UnitMillimetres, IsLength = true, Step = 0.5, FineStep = 0.1 };

		switch (parent)
		{
			case PanelElement { Mode: PanelMode.StackHorizontally }:
				ElementProperties.AddItemWidth(
					properties,
					group,
					DesignerStrings.PropertySlotWidth,
					document,
					changed => Panels.RowWidth(((PanelElement)changed.Get(path.Parent())).Items[path.Indexes[^1]]),
					(changed, width) =>
					{
						PanelElement panel = (PanelElement)changed.Get(path.Parent());
						int index = path.Indexes[^1];

						return changed.With(path.Parent(), ElementProperties.WithItem(panel, index, panel.Items[index] with { Width = width }));
					},
					() => page?.SlotWidth(path));
				break;

			case PanelElement { Mode: PanelMode.Absolute } absolute:
				properties.Add(new BooleanDesignProperty(
					group,
					DesignerStrings.PropertyFillPanel,
					changed => ((PanelElement)changed.Get(path.Parent())).Items[path.Indexes[^1]].Fill,
					(changed, fill) =>
					{
						PanelElement panel = (PanelElement)changed.Get(path.Parent());
						int index = path.Indexes[^1];

						return changed.With(path.Parent(), ElementProperties.WithItem(panel, index, panel.Items[index] with { Fill = fill }));
					}) { Restructures = true });

				// What fills the panel has no place or size of its own; the ones it had come back when it doesn't
				if (absolute.Items[path.Indexes[^1]].Fill)
				{
					break;
				}

				properties.Add(PropertyFactory.Placement<PanelElement>(path, group, DesignerStrings.PropertyX, millimetres, (a, i) => PropertyValues.FormatLength(a.Items[i].X ?? Documents.Length.Zero), (a, i, v) => ElementProperties.WithItem(a, i, a.Items[i] with { X = PropertyValues.ParseLength(v) }), position));
				properties.Add(PropertyFactory.Placement<PanelElement>(path, group, DesignerStrings.PropertyY, millimetres, (a, i) => PropertyValues.FormatLength(a.Items[i].Y ?? Documents.Length.Zero), (a, i, v) => ElementProperties.WithItem(a, i, a.Items[i] with { Y = PropertyValues.ParseLength(v) }), position));
				properties.Add(PropertyFactory.Placement<PanelElement>(path, group, DesignerStrings.PropertyWidth, optional, (a, i) => PropertyValues.FormatOptionalLength(Panels.PlacedWidthOf(a.Items[i])), (a, i, v) => ElementProperties.WithItem(a, i, a.Items[i] with { Width = PropertyValues.ParseOptionalLength(v) is Documents.Length width ? ItemWidth.Fixed(width) : null }), NumberInput.Length(isOptional: true, () => page?.Size(path) is (double across, _) ? ElementProperties.Shown(across) : null)));
				properties.Add(PropertyFactory.Placement<PanelElement>(path, group, DesignerStrings.PropertyHeight, optional, (a, i) => PropertyValues.FormatOptionalLength(a.Items[i].Height), (a, i, v) => ElementProperties.WithItem(a, i, a.Items[i] with { Height = PropertyValues.ParseOptionalLength(v) }), NumberInput.Length(isOptional: true, () => page?.Size(path) is (_, double down) ? ElementProperties.Shown(down) : null)));
				break;

			// An item that flows is as wide as its element, whose size is under Layout. One from a template made another way
			// may have a width of its own, to change or take away
			case PanelElement { Mode: PanelMode.FlowHorizontally or PanelMode.FlowVertically } flow when Panels.PlacedWidthOf(flow.Items[path.Indexes[^1]]) is not null:
				properties.Add(PropertyFactory.Placement<PanelElement>(path, group, DesignerStrings.PropertySlotWidth, optional, (a, i) => PropertyValues.FormatOptionalLength(Panels.PlacedWidthOf(a.Items[i])), (a, i, v) => ElementProperties.WithItem(a, i, a.Items[i] with { Width = PropertyValues.ParseOptionalLength(v) is Documents.Length width ? ItemWidth.Fixed(width) : null }), NumberInput.Length(isOptional: true, () => page?.Size(path) is (double across, _) ? ElementProperties.Shown(across) : null)));
				break;

			case TableElement:
				ElementProperties.AddSpans(properties, path, group);
				break;

			default:
				// Panels stacked vertically and decorations give their children no place of their own to set
				break;
		}
	}

	/// <summary>The lines of a table that has none, to change.</summary>
	private static readonly TableLines NoLines = new TableLines();

	/// <summary>
	/// Adds the width of a row's item or of a table's column (ADR 0081, VD-8 steps 1 and 4): whether it's a share, fits
	/// its content or is fixed; its share or its width; and how wide it is on the page.
	/// </summary>
	/// <param name="properties">The list to add to.</param>
	/// <param name="group">The heading they go under.</param>
	/// <param name="name">The name of the choice between the kinds of width.</param>
	/// <param name="document">The document as it is now.</param>
	/// <param name="read">Reads the width.</param>
	/// <param name="write">Makes the document with another width.</param>
	/// <param name="onPage">Measures the width on the page, in points, or gives <see langword="null"/>.</param>
	private static void AddItemWidth(List<DesignProperty> properties, string group, string name, DesignDocument document, Func<DesignDocument, ItemWidth> read, Func<DesignDocument, ItemWidth, DesignDocument> write, Func<double?> onPage)
	{
		ItemSizing[] sizings = [ItemSizing.Relative, ItemSizing.Auto, ItemSizing.Fixed];

		properties.Add(new ChoiceDesignProperty(
			group,
			name,
			[DesignerStrings.SlotShare, DesignerStrings.SlotFitContent, DesignerStrings.SlotFixed],
			changed => Array.IndexOf(sizings, read(changed).Sizing),
			(changed, choice) =>
			{
				ItemWidth now = read(changed);

				// A fixed width starts at the width it has on the page, so choosing it moves nothing
				return write(changed, sizings[choice] switch
				{
					ItemSizing.Relative => now.Sizing == ItemSizing.Relative ? now : ItemWidth.Relative(1),
					ItemSizing.Auto     => ItemWidth.Auto(),
					_                   => now.Sizing == ItemSizing.Fixed ? now : ItemWidth.Fixed(onPage() is double points
						? Documents.Length.FromMillimeters(ElementProperties.Shown(points))
						: Panels.PlacedWidth),
				});
			})
		{
			Restructures = true,
		});

		switch (read(document).Sizing)
		{
			case ItemSizing.Relative:
				properties.Add(new TextDesignProperty(
					group,
					DesignerStrings.PropertyShare,
					DesignerStrings.HintShare,
					changed => PropertyValues.FormatNumber(read(changed).Share),
					(changed, text) => write(changed, ItemWidth.Relative(PropertyValues.ParseNumber(text))))
				{
					Input = new NumberInput { Least = 0, IsLeastExcluded = true, Step = 0.1, FineStep = 0.01 },
				});
				break;

			case ItemSizing.Fixed:
				properties.Add(new TextDesignProperty(
					group,
					DesignerStrings.PropertyWidth,
					DesignerStrings.HintLength,
					changed => PropertyValues.FormatLength(read(changed).FixedWidth),
					(changed, text) => write(changed, ItemWidth.Fixed(PropertyValues.ParseLength(text))))
				{
					Input = NumberInput.Length(),
				});
				break;
		}

		properties.Add(new TextDesignProperty(
			group,
			DesignerStrings.PropertyOnThePage,
			null,
			_ => onPage() is double points
				? DesignerStrings.FormatOnThePageWidth(PropertyValues.FormatLength(Documents.Length.FromPoints(points)))
				: DesignerStrings.OnThePageUnknown,
			null));
	}

	/// <summary>
	/// Gives a size on the page as the panel shows it.
	/// </summary>
	/// <param name="points">The size, in points.</param>
	/// <returns>It in millimetres, to a tenth.</returns>
	private static double Shown(double points)
	{
		return Math.Round(Documents.Length.FromPoints(points).Millimeters, 1);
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
		return PropertyFactory.Text<T>(path, DesignerStrings.GroupElement, name, DesignerStrings.HintLength, e => PropertyValues.FormatLength(read(e)), (e, v) => write(e, PropertyValues.ParseLength(v)), NumberInput.Length());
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
		return PropertyFactory.Text<T>(path, DesignerStrings.GroupElement, name, DesignerStrings.HintOptionalLength, e => PropertyValues.FormatOptionalLength(read(e)), (e, v) => write(e, PropertyValues.ParseOptionalLength(v)), NumberInput.Length(isOptional: true));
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
		return PropertyFactory.Text<T>(path, DesignerStrings.GroupElement, name, DesignerStrings.HintEdges, e => PropertyValues.FormatEdges(read(e)), (e, v) => write(e, PropertyValues.ParseEdges(v)), new EdgesInput());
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
		return PropertyFactory.Text<T>(path, DesignerStrings.GroupElement, name, DesignerStrings.HintColor, e => PropertyValues.FormatColor(read(e)), (e, v) => write(e, PropertyValues.ParseColor(v)), new ColorInput());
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
