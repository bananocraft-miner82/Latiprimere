using System.Diagnostics.CodeAnalysis;
using Latiprimere.Documents.Elements;

namespace Latiprimere.Documents;

/// <summary>
/// A place elements go, as a builder describes a document: a column, or one element's place, such as a row's item.
/// Its methods add content there, or decorate what comes next, such as <c>Padding(…).Text(…)</c>.
/// </summary>
/// <remarks>
/// A decoration gives an <see cref="ElementSlot"/>: a place for one element, which the decoration wraps. Decorations
/// chain, the first outermost: <c>Background(…).Padding(…).Text(…)</c> pads the text inside the background.
/// </remarks>
public abstract class ContainerBuilder
{
	/// <summary>
	/// Initialises a new instance of the <see cref="ContainerBuilder"/> class.
	/// </summary>
	private protected ContainerBuilder()
	{
	}

	/// <summary>
	/// Adds a paragraph of text in one style.
	/// </summary>
	/// <param name="text">The text. A line break starts a new line.</param>
	/// <param name="style">Its style, or <see langword="null"/> for the style around it.</param>
	/// <param name="alignment">How its lines are aligned.</param>
	/// <exception cref="ArgumentNullException"><paramref name="text"/> is <see langword="null"/>.</exception>
	[SuppressMessage
	(
		"ApiDesign",
		"RS0026:Do not add multiple public overloads with optional parameters",
		Justification = "A placeholder's overload matches its literal twin, its type telling the two apart, so both read alike."
	)]
	public void Text(string text, TextStyle? style = null, TextAlignment alignment = TextAlignment.Left)
	{
		ArgumentNullException.ThrowIfNull(text);

		this.Add(new TextElement { Runs = [new PlainTextRun { Text = text, Style = style }], Alignment = alignment });
	}

	/// <summary>
	/// Adds a paragraph holding a value from the model, in a template (ADR 0079).
	/// </summary>
	/// <param name="value">The value's placeholder.</param>
	/// <param name="style">Its style, or <see langword="null"/> for the style around it.</param>
	/// <param name="alignment">How its lines are aligned.</param>
	/// <exception cref="ArgumentNullException"><paramref name="value"/> is <see langword="null"/>.</exception>
	[SuppressMessage
	(
		"ApiDesign",
		"RS0026:Do not add multiple public overloads with optional parameters",
		Justification = "A placeholder's overload matches its literal twin, its type telling the two apart, so both read alike."
	)]
	public void Text(Placeholder value, TextStyle? style = null, TextAlignment alignment = TextAlignment.Left)
	{
		ArgumentNullException.ThrowIfNull(value);

		this.Add(new TextElement { Runs = [new PlaceholderRun { Placeholder = value, Style = style }], Alignment = alignment });
	}

	/// <summary>
	/// Adds a paragraph of runs in different styles, such as a bold word in a sentence.
	/// </summary>
	/// <param name="build">Adds the runs and sets the paragraph's options.</param>
	/// <exception cref="ArgumentNullException"><paramref name="build"/> is <see langword="null"/>.</exception>
	public void Text(Action<TextBuilder> build)
	{
		ArgumentNullException.ThrowIfNull(build);

		TextBuilder builder = new TextBuilder();
		build(builder);
		this.Add(builder.Build());
	}

	/// <summary>
	/// Adds the page's number, such as "Page 2 of 5".
	/// </summary>
	/// <param name="format"><c>{0}</c> for the page's number and <c>{1}</c> for how many pages there are.</param>
	/// <param name="style">Its style, or <see langword="null"/> for the style around it.</param>
	/// <param name="alignment">How it is aligned.</param>
	/// <exception cref="ArgumentNullException"><paramref name="format"/> is <see langword="null"/>.</exception>
	public void PageNumber(string format = "{0}", TextStyle? style = null, TextAlignment alignment = TextAlignment.Left)
	{
		ArgumentNullException.ThrowIfNull(format);

		this.Add(new TextElement { Runs = [new PageNumberRun { Format = format, Style = style }], Alignment = alignment });
	}

	/// <summary>
	/// Adds a panel stacked vertically: elements one under another, flowing across pages (ADR 0078, D1 as amended on
	/// 2026-12-20, one Panel, with modes).
	/// </summary>
	/// <param name="build">Adds its elements.</param>
	/// <param name="spacing">The space between them.</param>
	/// <exception cref="ArgumentNullException"><paramref name="build"/> is <see langword="null"/>.</exception>
	public void StackVertically(Action<VerticalStackBuilder> build, Length spacing = default)
	{
		ArgumentNullException.ThrowIfNull(build);

		VerticalStackBuilder builder = new VerticalStackBuilder(spacing);
		build(builder);
		this.Add(builder.Build());
	}

	/// <summary>
	/// Adds a panel stacked horizontally: elements side by side, each in a width of its own.
	/// </summary>
	/// <param name="build">Adds its items.</param>
	/// <param name="spacing">The space between them.</param>
	/// <exception cref="ArgumentNullException"><paramref name="build"/> is <see langword="null"/>.</exception>
	public void StackHorizontally(Action<HorizontalStackBuilder> build, Length spacing = default)
	{
		ArgumentNullException.ThrowIfNull(build);

		HorizontalStackBuilder builder = new HorizontalStackBuilder();
		build(builder);
		this.Add(builder.Build(spacing));
	}

	/// <summary>
	/// Adds a panel that flows its elements along lines, left to right, each as wide as its content or at a fixed width,
	/// starting a new line when the next doesn't fit, as for cards from a collection. It splits across pages between its
	/// lines, never inside an element.
	/// </summary>
	/// <param name="build">Adds its items.</param>
	/// <param name="spacing">The space between the items of a line.</param>
	/// <param name="lineSpacing">The space between lines.</param>
	/// <exception cref="ArgumentNullException"><paramref name="build"/> is <see langword="null"/>.</exception>
	public void FlowHorizontally(Action<FlowBuilder> build, Length spacing = default, Length lineSpacing = default)
	{
		ArgumentNullException.ThrowIfNull(build);

		FlowBuilder builder = new FlowBuilder();
		build(builder);
		this.Add(builder.Build(PanelMode.FlowHorizontally, spacing, lineSpacing));
	}

	/// <summary>
	/// Adds a panel that flows its elements down columns, starting a new one to the right when the next doesn't fit the
	/// height: what a <see cref="Height"/> around it gives, or what's left of the page. It goes on on the next page when
	/// the width runs out, never splitting an element.
	/// </summary>
	/// <param name="build">Adds its items.</param>
	/// <param name="spacing">The space between the items of a column.</param>
	/// <param name="columnSpacing">The space between columns.</param>
	/// <exception cref="ArgumentNullException"><paramref name="build"/> is <see langword="null"/>.</exception>
	public void FlowVertically(Action<FlowBuilder> build, Length spacing = default, Length columnSpacing = default)
	{
		ArgumentNullException.ThrowIfNull(build);

		FlowBuilder builder = new FlowBuilder();
		build(builder);
		this.Add(builder.Build(PanelMode.FlowVertically, spacing, columnSpacing));
	}

	/// <summary>
	/// Adds a panel whose elements are placed at positions from its top left, as on a label, or over the whole of it,
	/// later ones drawn over earlier ones.
	/// </summary>
	/// <param name="build">Places the elements.</param>
	/// <param name="width">The panel's width, or <see langword="null"/> for the width there is.</param>
	/// <param name="height">The panel's height, or <see langword="null"/> for as tall as its elements reach.</param>
	/// <exception cref="ArgumentNullException"><paramref name="build"/> is <see langword="null"/>.</exception>
	public void Absolute(Action<AbsoluteBuilder> build, Length? width = null, Length? height = null)
	{
		ArgumentNullException.ThrowIfNull(build);

		AbsoluteBuilder builder = new AbsoluteBuilder();
		build(builder);
		PanelElement panel = builder.Build();
		this.Add(width is null && height is null ? panel : new SizeElement { Width = width, Height = height, Content = panel });
	}

	/// <summary>
	/// Adds empty space.
	/// </summary>
	/// <param name="height">Its height.</param>
	/// <param name="width">Its width, which matters in a row's automatic item.</param>
	public void Spacer(Length height, Length width = default)
	{
		this.Add(new SpacerElement { Width = width, Height = height });
	}

	/// <summary>
	/// Adds an image, as wide as its space and as tall as its shape makes it, unless it is fitted differently.
	/// </summary>
	/// <param name="image">The image.</param>
	/// <param name="fit">How it fills its space: <see cref="ImageFit.Cover"/> and <see cref="ImageFit.Stretch"/> fill
	/// a space whose height is set, such as by <see cref="Height"/>.</param>
	/// <exception cref="ArgumentNullException"><paramref name="image"/> is <see langword="null"/>.</exception>
	[SuppressMessage
	(
		"ApiDesign",
		"RS0026:Do not add multiple public overloads with optional parameters",
		Justification = "A placeholder's overload matches its literal twin, its type telling the two apart, so both read alike."
	)]
	public void Image(DocumentImage image, ImageFit fit = ImageFit.Contain)
	{
		ArgumentNullException.ThrowIfNull(image);

		this.Add(new ImageElement { Image = image, Fit = fit });
	}

	/// <summary>
	/// Adds an image from the model, in a template: its bytes, a JPEG or a PNG (ADR 0079). If the model gives none,
	/// nothing is added.
	/// </summary>
	/// <param name="image">The image's placeholder.</param>
	/// <param name="fit">How it fills its space.</param>
	/// <exception cref="ArgumentNullException"><paramref name="image"/> is <see langword="null"/>.</exception>
	[SuppressMessage
	(
		"ApiDesign",
		"RS0026:Do not add multiple public overloads with optional parameters",
		Justification = "A placeholder's overload matches its literal twin, its type telling the two apart, so both read alike."
	)]
	public void Image(Placeholder image, ImageFit fit = ImageFit.Contain)
	{
		ArgumentNullException.ThrowIfNull(image);

		this.Add(new ImageElement { ImagePlaceholder = image, Fit = fit });
	}

	/// <summary>
	/// Adds a line across the space, such as a rule under a heading.
	/// </summary>
	/// <param name="thickness">How thick it is: 1 point if not given.</param>
	/// <param name="color">Its colour: black if not given.</param>
	/// <param name="style">How it is drawn.</param>
	public void HorizontalLine(Length? thickness = null, Color? color = null, LineStyle style = LineStyle.Solid)
	{
		this.Add(new LineElement { Thickness = thickness ?? Length.FromPoints(1), Color = color ?? Documents.Color.Black, Style = style });
	}

	/// <summary>
	/// Adds a line down the space, as tall as the space is made, such as between a row's items.
	/// </summary>
	/// <param name="thickness">How thick it is: 1 point if not given.</param>
	/// <param name="color">Its colour: black if not given.</param>
	/// <param name="style">How it is drawn.</param>
	public void VerticalLine(Length? thickness = null, Color? color = null, LineStyle style = LineStyle.Solid)
	{
		this.Add(new LineElement { Direction = LineDirection.Vertical, Thickness = thickness ?? Length.FromPoints(1), Color = color ?? Documents.Color.Black, Style = style });
	}

	/// <summary>
	/// Adds a rectangle filling the space, as tall as the space is made, such as by <see cref="Height"/>.
	/// </summary>
	/// <param name="fill">The colour inside, or <see langword="null"/> for none.</param>
	/// <param name="stroke">The outline's colour, or <see langword="null"/> for none.</param>
	/// <param name="strokeThickness">The outline's thickness: 1 point if not given.</param>
	/// <param name="cornerRadius">The corners' radius: square if not given.</param>
	public void Box(Color? fill = null, Color? stroke = null, Length? strokeThickness = null, Length? cornerRadius = null)
	{
		this.Add(new BoxElement { Fill = fill, Stroke = stroke, StrokeThickness = strokeThickness ?? Length.FromPoints(1), CornerRadius = cornerRadius ?? Length.Zero });
	}

	/// <summary>
	/// Adds an ellipse filling the space, as tall as the space is made; a circle in a square space.
	/// </summary>
	/// <param name="fill">The colour inside, or <see langword="null"/> for none.</param>
	/// <param name="stroke">The outline's colour, or <see langword="null"/> for none.</param>
	/// <param name="strokeThickness">The outline's thickness: 1 point if not given.</param>
	public void Ellipse(Color? fill = null, Color? stroke = null, Length? strokeThickness = null)
	{
		this.Add(new EllipseElement { Fill = fill, Stroke = stroke, StrokeThickness = strokeThickness ?? Length.FromPoints(1) });
	}

	/// <summary>
	/// Adds a barcode, fitted to the space's width unless a module width is given (ADR 0078, D8).
	/// </summary>
	/// <param name="kind">The symbology.</param>
	/// <param name="data">The data, checked when the document is made.</param>
	/// <param name="height">A linear symbol's bars' height: 15 mm if not given.</param>
	/// <param name="moduleWidth">The narrowest bar's width, or <see langword="null"/> to fit the space.</param>
	/// <param name="showText">Whether a linear symbol has its human-readable line under it.</param>
	/// <exception cref="ArgumentNullException"><paramref name="data"/> is <see langword="null"/>.</exception>
	[SuppressMessage
	(
		"ApiDesign",
		"RS0026:Do not add multiple public overloads with optional parameters",
		Justification = "A placeholder's overload matches its literal twin, its type telling the two apart, so both read alike."
	)]
	public void Barcode(BarcodeKind kind, string data, Length? height = null, Length? moduleWidth = null, bool showText = true)
	{
		ArgumentNullException.ThrowIfNull(data);

		this.Add(new BarcodeElement { Kind = kind, Data = data, Height = height, ModuleWidth = moduleWidth, ShowText = showText });
	}

	/// <summary>
	/// Adds a barcode whose data comes from the model, in a template (ADR 0079). If the model gives none, nothing is
	/// added.
	/// </summary>
	/// <param name="kind">The symbology.</param>
	/// <param name="data">The data's placeholder.</param>
	/// <param name="height">A linear symbol's bars' height: 15 mm if not given.</param>
	/// <param name="moduleWidth">The narrowest bar's width, or <see langword="null"/> to fit the space.</param>
	/// <param name="showText">Whether a linear symbol has its human-readable line under it.</param>
	/// <exception cref="ArgumentNullException"><paramref name="data"/> is <see langword="null"/>.</exception>
	[SuppressMessage
	(
		"ApiDesign",
		"RS0026:Do not add multiple public overloads with optional parameters",
		Justification = "A placeholder's overload matches its literal twin, its type telling the two apart, so both read alike."
	)]
	public void Barcode(BarcodeKind kind, Placeholder data, Length? height = null, Length? moduleWidth = null, bool showText = true)
	{
		ArgumentNullException.ThrowIfNull(data);

		this.Add(new BarcodeElement { Kind = kind, DataPlaceholder = data, Height = height, ModuleWidth = moduleWidth, ShowText = showText });
	}

	/// <summary>
	/// Adds a QR code, fitted to the space's width unless a module width is given.
	/// </summary>
	/// <param name="data">The data, checked when the document is made.</param>
	/// <param name="errorCorrection">How much of it can be damaged and still be read.</param>
	/// <param name="moduleWidth">A module's width, or <see langword="null"/> to fit the space.</param>
	/// <exception cref="ArgumentNullException"><paramref name="data"/> is <see langword="null"/>.</exception>
	public void QrCode(string data, QrErrorCorrection errorCorrection = QrErrorCorrection.Medium, Length? moduleWidth = null)
	{
		ArgumentNullException.ThrowIfNull(data);

		this.Add(new BarcodeElement { Kind = BarcodeKind.QrCode, Data = data, QrErrorCorrection = errorCorrection, ModuleWidth = moduleWidth });
	}

	/// <summary>
	/// Adds a Data Matrix symbol, the smallest square that holds the data, fitted to the space's width unless a
	/// module width is given.
	/// </summary>
	/// <param name="data">The data, checked when the document is made.</param>
	/// <param name="moduleWidth">A module's width, or <see langword="null"/> to fit the space.</param>
	/// <exception cref="ArgumentNullException"><paramref name="data"/> is <see langword="null"/>.</exception>
	public void DataMatrix(string data, Length? moduleWidth = null)
	{
		ArgumentNullException.ThrowIfNull(data);

		this.Add(new BarcodeElement { Kind = BarcodeKind.DataMatrix, Data = data, ModuleWidth = moduleWidth });
	}

	/// <summary>
	/// Adds a PDF417 symbol, fitted to the space's width unless a module width is given.
	/// </summary>
	/// <param name="data">The data, checked when the document is made.</param>
	/// <param name="errorCorrectionLevel">The error correction level, 0 to 8, or <see langword="null"/> for the level
	/// recommended for the data's length.</param>
	/// <param name="columns">The data columns, 1 to 30, or <see langword="null"/> to choose.</param>
	/// <param name="moduleWidth">A module's width, or <see langword="null"/> to fit the space.</param>
	/// <exception cref="ArgumentNullException"><paramref name="data"/> is <see langword="null"/>.</exception>
	public void Pdf417(string data, int? errorCorrectionLevel = null, int? columns = null, Length? moduleWidth = null)
	{
		ArgumentNullException.ThrowIfNull(data);

		this.Add(new BarcodeElement { Kind = BarcodeKind.Pdf417, Data = data, Pdf417ErrorCorrectionLevel = errorCorrectionLevel, Pdf417Columns = columns, ModuleWidth = moduleWidth });
	}

	/// <summary>
	/// Adds a table: columns, header rows repeated on each page it continues on, rows, and footer rows.
	/// </summary>
	/// <param name="build">Sets its columns and adds its rows.</param>
	/// <exception cref="ArgumentNullException"><paramref name="build"/> is <see langword="null"/>.</exception>
	public void Table(Action<TableBuilder> build)
	{
		ArgumentNullException.ThrowIfNull(build);

		TableBuilder builder = new TableBuilder();
		build(builder);
		this.Add(builder.Build());
	}

	/// <summary>
	/// Adds an element made directly.
	/// </summary>
	/// <param name="element">The element.</param>
	/// <exception cref="ArgumentNullException"><paramref name="element"/> is <see langword="null"/>.</exception>
	public void Element(DocumentElement element)
	{
		ArgumentNullException.ThrowIfNull(element);

		this.Add(element);
	}

	/// <summary>
	/// Pads what comes next by the same on every side.
	/// </summary>
	/// <param name="padding">The padding.</param>
	/// <returns>The place for the padded element.</returns>
	public ElementSlot Padding(Length padding)
	{
		return this.Padding(Edges.All(padding));
	}

	/// <summary>
	/// Pads what comes next.
	/// </summary>
	/// <param name="padding">The padding on each side.</param>
	/// <returns>The place for the padded element.</returns>
	public ElementSlot Padding(Edges padding)
	{
		return this.Wrap(content => new PaddingElement { Padding = padding, Content = content });
	}

	/// <summary>
	/// Draws a black border of one thickness around what comes next.
	/// </summary>
	/// <param name="thickness">The thickness.</param>
	/// <returns>The place for the bordered element.</returns>
	public ElementSlot Border(Length thickness)
	{
		return this.Border(Edges.All(thickness), Documents.Color.Black);
	}

	/// <summary>
	/// Draws a border of one thickness around what comes next.
	/// </summary>
	/// <param name="thickness">The thickness.</param>
	/// <param name="color">The colour.</param>
	/// <returns>The place for the bordered element.</returns>
	public ElementSlot Border(Length thickness, Color color)
	{
		return this.Border(Edges.All(thickness), color);
	}

	/// <summary>
	/// Draws a border around what comes next, each side its own thickness.
	/// </summary>
	/// <param name="thickness">Each side's thickness; zero for none.</param>
	/// <param name="color">The colour.</param>
	/// <returns>The place for the bordered element.</returns>
	public ElementSlot Border(Edges thickness, Color color)
	{
		return this.Wrap(content => new BorderElement { Thickness = thickness, Color = color, Content = content });
	}

	/// <summary>
	/// Fills the space of what comes next with a colour, behind it.
	/// </summary>
	/// <param name="color">The colour.</param>
	/// <returns>The place for the element.</returns>
	public ElementSlot Background(Color color)
	{
		return this.Wrap(content => new BackgroundElement { Color = color, Content = content });
	}

	/// <summary>
	/// Gives what comes next only the width it needs, against the left.
	/// </summary>
	/// <returns>The place for the element.</returns>
	public ElementSlot AlignLeft()
	{
		return this.Wrap(content => new AlignElement { Horizontal = HorizontalAlignment.Left, Content = content });
	}

	/// <summary>
	/// Gives what comes next only the width it needs, centred.
	/// </summary>
	/// <returns>The place for the element.</returns>
	public ElementSlot AlignCenter()
	{
		return this.Wrap(content => new AlignElement { Horizontal = HorizontalAlignment.Center, Content = content });
	}

	/// <summary>
	/// Gives what comes next only the width it needs, against the right.
	/// </summary>
	/// <returns>The place for the element.</returns>
	public ElementSlot AlignRight()
	{
		return this.Wrap(content => new AlignElement { Horizontal = HorizontalAlignment.Right, Content = content });
	}

	/// <summary>
	/// Places what comes next in the middle of a space taller than it, such as its row's.
	/// </summary>
	/// <returns>The place for the element.</returns>
	public ElementSlot AlignMiddle()
	{
		return this.Wrap(content => new AlignElement { Vertical = VerticalAlignment.Middle, Content = content });
	}

	/// <summary>
	/// Places what comes next at the bottom of a space taller than it, such as its row's.
	/// </summary>
	/// <returns>The place for the element.</returns>
	public ElementSlot AlignBottom()
	{
		return this.Wrap(content => new AlignElement { Vertical = VerticalAlignment.Bottom, Content = content });
	}

	/// <summary>
	/// Makes what comes next a fixed width.
	/// </summary>
	/// <param name="width">The width.</param>
	/// <returns>The place for the element.</returns>
	public ElementSlot Width(Length width)
	{
		return this.Wrap(content => new SizeElement { Width = width, Content = content });
	}

	/// <summary>
	/// Makes what comes next at least a width.
	/// </summary>
	/// <param name="width">The least width.</param>
	/// <returns>The place for the element.</returns>
	public ElementSlot MinWidth(Length width)
	{
		return this.Wrap(content => new SizeElement { MinWidth = width, Content = content });
	}

	/// <summary>
	/// Makes what comes next at most a width.
	/// </summary>
	/// <param name="width">The most width.</param>
	/// <returns>The place for the element.</returns>
	public ElementSlot MaxWidth(Length width)
	{
		return this.Wrap(content => new SizeElement { MaxWidth = width, Content = content });
	}

	/// <summary>
	/// Makes what comes next a fixed height. It isn't split across pages, and text taller than it is cut.
	/// </summary>
	/// <param name="height">The height.</param>
	/// <returns>The place for the element.</returns>
	public ElementSlot Height(Length height)
	{
		return this.Wrap(content => new SizeElement { Height = height, Content = content });
	}

	/// <summary>
	/// Makes what comes next at least a height.
	/// </summary>
	/// <param name="height">The least height.</param>
	/// <returns>The place for the element.</returns>
	public ElementSlot MinHeight(Length height)
	{
		return this.Wrap(content => new SizeElement { MinHeight = height, Content = content });
	}

	/// <summary>
	/// Makes what comes next at most a height. It isn't split across pages, and text taller than it is cut.
	/// </summary>
	/// <param name="height">The most height.</param>
	/// <returns>The place for the element.</returns>
	public ElementSlot MaxHeight(Length height)
	{
		return this.Wrap(content => new SizeElement { MaxHeight = height, Content = content });
	}

	/// <summary>
	/// Moves what comes next to the next page whole rather than splitting it, unless it is taller than a page.
	/// </summary>
	/// <returns>The place for the element.</returns>
	public ElementSlot KeepTogether()
	{
		return this.Wrap(content => new KeepTogetherElement { Content = content });
	}

	/// <summary>
	/// Shows what comes next only the first time: in a header or footer, on the first page.
	/// </summary>
	/// <returns>The place for the element.</returns>
	public ElementSlot ShowOnce()
	{
		return this.Wrap(content => new ShowOnceElement { Content = content });
	}

	/// <summary>
	/// Sets the style of the text in what comes next that gives none of its own.
	/// </summary>
	/// <param name="style">The style.</param>
	/// <returns>The place for the element.</returns>
	/// <exception cref="ArgumentNullException"><paramref name="style"/> is <see langword="null"/>.</exception>
	public ElementSlot DefaultTextStyle(TextStyle style)
	{
		ArgumentNullException.ThrowIfNull(style);

		return this.Wrap(content => new DefaultTextStyleElement { Style = style, Content = content });
	}

	/// <summary>
	/// Repeats what comes next for each item of a collection in the model, in a template (ADR 0079, T3). Inside it,
	/// paths start at the item; <c>$root.</c> starts them at the model, and <c>$index</c> is the item's number, from 1.
	/// In a panel stacked vertically, the copies take its place; elsewhere they are stacked vertically in one.
	/// </summary>
	/// <param name="path">The collection's path.</param>
	/// <returns>The place for the element.</returns>
	/// <exception cref="ArgumentNullException"><paramref name="path"/> is <see langword="null"/>.</exception>
	/// <exception cref="ArgumentException"><paramref name="path"/> isn't a path.</exception>
	public ElementSlot Repeat(string path)
	{
		ContainerBuilder.CheckPath(path);

		return this.Wrap(content => content.Repeat is null && content.When is null && content.Unless is null
			? content with { Repeat = path }
			: PanelElement.Stacked([content]) with { Repeat = path });
	}

	/// <summary>
	/// Shows what comes next only when a value in the model is there, and isn't <see langword="false"/>, empty text
	/// or an empty collection, in a template (ADR 0079, T3).
	/// </summary>
	/// <param name="path">The value's path.</param>
	/// <returns>The place for the element.</returns>
	/// <exception cref="ArgumentNullException"><paramref name="path"/> is <see langword="null"/>.</exception>
	/// <exception cref="ArgumentException"><paramref name="path"/> isn't a path.</exception>
	public ElementSlot When(string path)
	{
		ContainerBuilder.CheckPath(path);

		return this.Wrap(content => content.When is null && content.Unless is null
			? content with { When = path }
			: PanelElement.Stacked([content]) with { When = path });
	}

	/// <summary>
	/// Shows what comes next only when a value in the model is missing, <see langword="false"/>, empty text or an
	/// empty collection, in a template (ADR 0079, T3).
	/// </summary>
	/// <param name="path">The value's path.</param>
	/// <returns>The place for the element.</returns>
	/// <exception cref="ArgumentNullException"><paramref name="path"/> is <see langword="null"/>.</exception>
	/// <exception cref="ArgumentException"><paramref name="path"/> isn't a path.</exception>
	public ElementSlot Unless(string path)
	{
		ContainerBuilder.CheckPath(path);

		return this.Wrap(content => content.Unless is null
			? content with { Unless = path }
			: PanelElement.Stacked([content]) with { Unless = path });
	}

	/// <summary>
	/// Checks a path given for repetition or a condition.
	/// </summary>
	/// <param name="path">The path.</param>
	/// <exception cref="ArgumentNullException"><paramref name="path"/> is <see langword="null"/>.</exception>
	/// <exception cref="ArgumentException"><paramref name="path"/> isn't a path.</exception>
	internal static void CheckPath(string path)
	{
		ArgumentNullException.ThrowIfNull(path);

		if (PlaceholderPath.Parse(path) is null)
		{
			throw new ArgumentException(Resources.ExceptionMessages.FormatPlaceholderPathInvalid(path), nameof(path));
		}
	}

	/// <summary>
	/// Adds an element here.
	/// </summary>
	/// <param name="element">The element.</param>
	private protected abstract void Add(DocumentElement element);

	/// <summary>
	/// Gives a place for one element, which a decoration wraps before it comes here.
	/// </summary>
	/// <param name="wrap">Wraps the element.</param>
	/// <returns>The place.</returns>
	private ElementSlot Wrap(Func<DocumentElement, DocumentElement> wrap)
	{
		return new ElementSlot(element => this.Add(wrap(element)));
	}
}
