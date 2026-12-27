using Latiprimere.Documents.Elements;

namespace Latiprimere.Documents;

/// <summary>
/// Sets a table's columns and adds its rows (ADR 0078, D6).
/// </summary>
public sealed class TableBuilder
{
	/// <summary>The columns.</summary>
	private readonly List<TableColumn> columns = new List<TableColumn>();

	/// <summary>The header rows.</summary>
	private readonly List<TableRow> header = new List<TableRow>();

	/// <summary>The rows.</summary>
	private readonly List<TableRow> rows = new List<TableRow>();

	/// <summary>The footer rows.</summary>
	private readonly List<TableRow> footer = new List<TableRow>();

	/// <summary>The space inside each cell.</summary>
	private Edges cellPadding;

	/// <summary>Every second row's background.</summary>
	private Color? alternateRowBackground;

	/// <summary>The colour behind the header rows, or <see langword="null"/> for none.</summary>
	private Color? headerBackground;

	/// <summary>The lines on the cells' edges, or <see langword="null"/> for none.</summary>
	private TableLines? lines;

	/// <summary>The header's text style.</summary>
	private TextStyle? headerStyle;

	/// <summary>
	/// Initialises a new instance of the <see cref="TableBuilder"/> class.
	/// </summary>
	internal TableBuilder()
	{
	}

	/// <summary>
	/// Adds columns, left to right.
	/// </summary>
	/// <param name="build">Adds them, such as <c>columns =&gt; columns.Relative(3).Relative(1).Fixed(…)</c>.</param>
	/// <exception cref="ArgumentNullException"><paramref name="build"/> is <see langword="null"/>.</exception>
	public void Columns(Action<TableColumnsBuilder> build)
	{
		ArgumentNullException.ThrowIfNull(build);

		build(new TableColumnsBuilder(this.columns));
	}

	/// <summary>
	/// Adds a header row of text, one cell to a column; the header is repeated at the top of each page the table
	/// continues on.
	/// </summary>
	/// <param name="cells">Each cell's text.</param>
	/// <exception cref="ArgumentNullException"><paramref name="cells"/>, or a cell's text, is
	/// <see langword="null"/>.</exception>
	public void Header(params string[] cells)
	{
		this.header.Add(TableBuilder.TextRow(cells));
	}

	/// <summary>
	/// Adds a header row of cells holding any element.
	/// </summary>
	/// <param name="build">Adds its cells.</param>
	/// <exception cref="ArgumentNullException"><paramref name="build"/> is <see langword="null"/>.</exception>
	public void Header(Action<TableRowBuilder> build)
	{
		this.header.Add(TableBuilder.BuildRow(build));
	}

	/// <summary>
	/// Adds a row of text, one cell to a column.
	/// </summary>
	/// <param name="cells">Each cell's text.</param>
	/// <exception cref="ArgumentNullException"><paramref name="cells"/>, or a cell's text, is
	/// <see langword="null"/>.</exception>
	public void Row(params string[] cells)
	{
		this.rows.Add(TableBuilder.TextRow(cells));
	}

	/// <summary>
	/// Adds a row of cells holding any element.
	/// </summary>
	/// <param name="build">Adds its cells.</param>
	/// <exception cref="ArgumentNullException"><paramref name="build"/> is <see langword="null"/>.</exception>
	public void Row(Action<TableRowBuilder> build)
	{
		this.rows.Add(TableBuilder.BuildRow(build));
	}

	/// <summary>
	/// Adds a row for each item of a collection in the model, in a template (ADR 0079, T3). In its cells, paths start
	/// at the item; <c>$root.</c> starts them at the model, and <c>$index</c> is the item's number, from 1.
	/// </summary>
	/// <param name="path">The collection's path.</param>
	/// <param name="build">Adds the row's cells.</param>
	/// <exception cref="ArgumentNullException">An argument is <see langword="null"/>.</exception>
	/// <exception cref="ArgumentException"><paramref name="path"/> isn't a path.</exception>
	public void RowsFor(string path, Action<TableRowBuilder> build)
	{
		ContainerBuilder.CheckPath(path);

		this.rows.Add(TableBuilder.BuildRow(build) with { Repeat = path });
	}

	/// <summary>
	/// Adds a footer row of text, one cell to a column, at the end of the table.
	/// </summary>
	/// <param name="cells">Each cell's text.</param>
	/// <exception cref="ArgumentNullException"><paramref name="cells"/>, or a cell's text, is
	/// <see langword="null"/>.</exception>
	public void Footer(params string[] cells)
	{
		this.footer.Add(TableBuilder.TextRow(cells));
	}

	/// <summary>
	/// Adds a footer row of cells holding any element.
	/// </summary>
	/// <param name="build">Adds its cells.</param>
	/// <exception cref="ArgumentNullException"><paramref name="build"/> is <see langword="null"/>.</exception>
	public void Footer(Action<TableRowBuilder> build)
	{
		this.footer.Add(TableBuilder.BuildRow(build));
	}

	/// <summary>
	/// Sets the space inside every cell, the same on every side.
	/// </summary>
	/// <param name="padding">The space.</param>
	public void CellPadding(Length padding)
	{
		this.cellPadding = Edges.All(padding);
	}

	/// <summary>
	/// Sets the space inside every cell.
	/// </summary>
	/// <param name="padding">The space on each side.</param>
	public void CellPadding(Edges padding)
	{
		this.cellPadding = padding;
	}

	/// <summary>
	/// Sets the background of every second row, starting with the second; the header and footer are left as they are.
	/// </summary>
	/// <param name="color">The colour.</param>
	public void AlternateRowBackground(Color color)
	{
		this.alternateRowBackground = color;
	}

	/// <summary>
	/// Sets the colour behind the header rows.
	/// </summary>
	/// <param name="color">The colour.</param>
	public void HeaderBackground(Color color)
	{
		this.headerBackground = color;
	}

	/// <summary>
	/// Sets the lines drawn on the cells' edges, such as <see cref="TableLines.Grid"/> for every line, or
	/// <c>new TableLines { Outer = true, UnderHeader = true }</c>.
	/// </summary>
	/// <param name="lines">The lines.</param>
	/// <exception cref="ArgumentNullException"><paramref name="lines"/> is <see langword="null"/>.</exception>
	public void Lines(TableLines lines)
	{
		ArgumentNullException.ThrowIfNull(lines);

		this.lines = lines;
	}

	/// <summary>
	/// Sets the style of the header's text that gives none, such as bold.
	/// </summary>
	/// <param name="style">The style.</param>
	/// <exception cref="ArgumentNullException"><paramref name="style"/> is <see langword="null"/>.</exception>
	public void HeaderStyle(TextStyle style)
	{
		ArgumentNullException.ThrowIfNull(style);

		this.headerStyle = style;
	}

	/// <summary>
	/// Makes the table.
	/// </summary>
	/// <returns>The table.</returns>
	internal TableElement Build()
	{
		return new TableElement
		{
			Columns = this.columns.ToArray(),
			Header = this.header.ToArray(),
			Rows = this.rows.ToArray(),
			Footer = this.footer.ToArray(),
			CellPadding = this.cellPadding,
			AlternateRowBackground = this.alternateRowBackground,
			HeaderStyle = this.headerStyle,
			HeaderBackground = this.headerBackground,
			Lines = this.lines,
		};
	}

	/// <summary>
	/// Makes a row of text cells.
	/// </summary>
	private static TableRow TextRow(string[] cells)
	{
		ArgumentNullException.ThrowIfNull(cells);

		return new TableRow
		{
			Cells = cells.Select(text => new TableCell { Content = new TextElement { Runs = [new PlainTextRun { Text = text ?? throw new ArgumentNullException(nameof(cells)) }] } }).ToArray(),
		};
	}

	/// <summary>
	/// Makes a row with a builder.
	/// </summary>
	private static TableRow BuildRow(Action<TableRowBuilder> build)
	{
		ArgumentNullException.ThrowIfNull(build);

		TableRowBuilder builder = new TableRowBuilder();
		build(builder);

		return builder.Build();
	}
}
