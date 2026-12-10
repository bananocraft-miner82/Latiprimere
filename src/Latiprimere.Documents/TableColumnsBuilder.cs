using Latiprimere.Documents.Elements;

namespace Latiprimere.Documents;

/// <summary>
/// Adds a table's columns, left to right, each method returning the builder so they chain.
/// </summary>
public sealed class TableColumnsBuilder
{
	/// <summary>The table's columns.</summary>
	private readonly List<ItemWidth> columns;

	/// <summary>
	/// Initialises a new instance of the <see cref="TableColumnsBuilder"/> class.
	/// </summary>
	/// <param name="columns">The table's columns.</param>
	internal TableColumnsBuilder(List<ItemWidth> columns)
	{
		this.columns = columns;
	}

	/// <summary>
	/// Adds a column of a fixed width.
	/// </summary>
	/// <param name="width">The width.</param>
	/// <returns>This builder.</returns>
	public TableColumnsBuilder Fixed(Length width)
	{
		this.columns.Add(ItemWidth.Fixed(width));

		return this;
	}

	/// <summary>
	/// Adds a column that takes a share of the width the fixed and automatic columns leave: one with 2 is twice as
	/// wide as one with 1.
	/// </summary>
	/// <param name="share">The share, more than 0.</param>
	/// <returns>This builder.</returns>
	/// <exception cref="ArgumentOutOfRangeException"><paramref name="share"/> isn't more than 0, or isn't
	/// finite.</exception>
	public TableColumnsBuilder Relative(double share = 1)
	{
		if (!double.IsFinite(share) || share <= 0)
		{
			throw new ArgumentOutOfRangeException(nameof(share), share, null);
		}

		this.columns.Add(ItemWidth.Relative(share));

		return this;
	}

	/// <summary>
	/// Adds a column as wide as its widest cell, among the cells that span it alone.
	/// </summary>
	/// <returns>This builder.</returns>
	public TableColumnsBuilder Auto()
	{
		this.columns.Add(ItemWidth.Auto());

		return this;
	}
}
