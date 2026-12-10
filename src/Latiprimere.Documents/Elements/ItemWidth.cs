namespace Latiprimere.Documents.Elements;

/// <summary>
/// How wide a row item's space or a table's column is: fixed, a share of the width the fixed and automatic ones leave,
/// or as wide as the content.
/// </summary>
public readonly record struct ItemWidth
{
	/// <summary>
	/// Initialises a new instance of the <see cref="ItemWidth"/> struct.
	/// </summary>
	/// <param name="sizing">How the width is found.</param>
	/// <param name="width">The fixed width.</param>
	/// <param name="share">The share.</param>
	private ItemWidth(ItemSizing sizing, Length width, double share)
	{
		this.Sizing = sizing;
		this.FixedWidth = width;
		this.Share = share;
	}

	/// <summary>
	/// Gets how the width is found.
	/// </summary>
	public ItemSizing Sizing { get; }

	/// <summary>
	/// Gets the width, for <see cref="ItemSizing.Fixed"/>.
	/// </summary>
	public Length FixedWidth { get; }

	/// <summary>
	/// Gets the share, for <see cref="ItemSizing.Relative"/>: one with 2 is twice as wide as one with 1.
	/// </summary>
	public double Share { get; }

	/// <summary>
	/// Makes a fixed width.
	/// </summary>
	/// <param name="width">The width.</param>
	/// <returns>The width.</returns>
	public static ItemWidth Fixed(Length width)
	{
		return new ItemWidth(ItemSizing.Fixed, width, 0);
	}

	/// <summary>
	/// Makes a share of the width the fixed and automatic ones leave.
	/// </summary>
	/// <param name="share">The share, more than 0.</param>
	/// <returns>The width.</returns>
	public static ItemWidth Relative(double share)
	{
		return new ItemWidth(ItemSizing.Relative, Length.Zero, share);
	}

	/// <summary>
	/// Makes a width as wide as the content, up to what the fixed ones leave.
	/// </summary>
	/// <returns>The width.</returns>
	public static ItemWidth Auto()
	{
		return new ItemWidth(ItemSizing.Auto, Length.Zero, 0);
	}
}
