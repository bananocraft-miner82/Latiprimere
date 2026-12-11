namespace Latiprimere.Documents;

/// <summary>
/// A length for each side of a box: its margins, padding or border (ADR 0078, D1 and D2).
/// </summary>
/// <param name="Left">The left side's.</param>
/// <param name="Top">The top's.</param>
/// <param name="Right">The right side's.</param>
/// <param name="Bottom">The bottom's.</param>
public readonly record struct Edges(Length Left, Length Top, Length Right, Length Bottom)
{
	/// <summary>
	/// Gets edges of zero on every side.
	/// </summary>
	public static Edges Zero
	{
		get
		{
			return default;
		}
	}

	/// <summary>
	/// Gets the left and right together.
	/// </summary>
	public Length Horizontal
	{
		get
		{
			return this.Left + this.Right;
		}
	}

	/// <summary>
	/// Gets the top and bottom together.
	/// </summary>
	public Length Vertical
	{
		get
		{
			return this.Top + this.Bottom;
		}
	}

	/// <summary>
	/// Makes edges the same on every side.
	/// </summary>
	/// <param name="length">Each side's length.</param>
	/// <returns>The edges.</returns>
	public static Edges All(Length length)
	{
		return new Edges(length, length, length, length);
	}

	/// <summary>
	/// Makes edges with one length for the left and right, and another for the top and bottom.
	/// </summary>
	/// <param name="horizontal">The left's and right's.</param>
	/// <param name="vertical">The top's and bottom's.</param>
	/// <returns>The edges.</returns>
	public static Edges Symmetric(Length horizontal, Length vertical)
	{
		return new Edges(horizontal, vertical, horizontal, vertical);
	}
}
