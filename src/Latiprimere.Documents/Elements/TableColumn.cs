namespace Latiprimere.Documents.Elements;

/// <summary>
/// A column of a table: its width, and how its cells' content is placed across it.
/// </summary>
public sealed record TableColumn
{
	/// <summary>
	/// Gets the column's width: fixed, a share of the width the fixed and automatic columns leave, or as wide as its
	/// widest cell.
	/// </summary>
	public ItemWidth Width { get; init; } = ItemWidth.Relative(1);

	/// <summary>
	/// Gets how each of the column's cells' content is placed across the cell, at the content's own width, as an
	/// <see cref="AlignElement"/> around it would, or <see langword="null"/> to leave it as it is.
	/// </summary>
	/// <remarks>
	/// A cell whose content is aligned across already, or is text with an alignment of its own other than left, keeps
	/// its own. A cell spanning columns takes the first one's.
	/// </remarks>
	public HorizontalAlignment? Alignment { get; init; }

	/// <summary>
	/// Makes a column of a fixed width.
	/// </summary>
	/// <param name="width">The width.</param>
	/// <param name="alignment">How its cells' content is placed across it, or <see langword="null"/>.</param>
	/// <returns>The column.</returns>
	public static TableColumn Fixed(Length width, HorizontalAlignment? alignment = null)
	{
		return new TableColumn { Width = ItemWidth.Fixed(width), Alignment = alignment };
	}

	/// <summary>
	/// Makes a column with a share of the width the fixed and automatic columns leave.
	/// </summary>
	/// <param name="share">Its share, more than zero.</param>
	/// <param name="alignment">How its cells' content is placed across it, or <see langword="null"/>.</param>
	/// <returns>The column.</returns>
	public static TableColumn Relative(double share = 1, HorizontalAlignment? alignment = null)
	{
		return new TableColumn { Width = ItemWidth.Relative(share), Alignment = alignment };
	}

	/// <summary>
	/// Makes a column as wide as its widest cell.
	/// </summary>
	/// <param name="alignment">How its cells' content is placed across it, or <see langword="null"/>.</param>
	/// <returns>The column.</returns>
	public static TableColumn Auto(HorizontalAlignment? alignment = null)
	{
		return new TableColumn { Width = ItemWidth.Auto(), Alignment = alignment };
	}
}
