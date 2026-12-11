namespace Latiprimere.Documents.Layout;

/// <summary>
/// What laying an element out gave.
/// </summary>
/// <param name="Status">How it went.</param>
/// <param name="Height">The height placed, in points.</param>
/// <param name="Width">The width its content needs, in points, at most the width it was given: what an alignment or a
/// row's automatic item makes its width.</param>
/// <param name="Resume">Where to carry on, for <see cref="LayoutStatus.Partial"/>: a state the element understands.</param>
internal readonly record struct LayoutResult(LayoutStatus Status, double Height, double Width, object? Resume)
{
	/// <summary>
	/// Gets the result for an element none of which fits.
	/// </summary>
	public static LayoutResult NothingFits
	{
		get
		{
			return new LayoutResult(LayoutStatus.NothingFits, 0, 0, null);
		}
	}

	/// <summary>
	/// Makes the result for an element placed whole.
	/// </summary>
	/// <param name="height">Its height.</param>
	/// <param name="width">The width its content needs.</param>
	/// <returns>The result.</returns>
	public static LayoutResult Complete(double height, double width)
	{
		return new LayoutResult(LayoutStatus.Complete, height, width, null);
	}

	/// <summary>
	/// Makes the result for an element placed in part.
	/// </summary>
	/// <param name="height">The height placed.</param>
	/// <param name="width">The width its content needs.</param>
	/// <param name="resume">Where to carry on.</param>
	/// <returns>The result.</returns>
	public static LayoutResult Partial(double height, double width, object? resume)
	{
		return new LayoutResult(LayoutStatus.Partial, height, width, resume);
	}
}
