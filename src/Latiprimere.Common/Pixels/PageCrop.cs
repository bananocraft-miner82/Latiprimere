namespace Latiprimere;

/// <summary>
/// How much is cut off each side of a page, in millimetres, as it is seen upright. Rather than a frame, so it also suits a
/// page of another size (ADR 0103, D3).
/// </summary>
/// <param name="Left">Off the left.</param>
/// <param name="Top">Off the top.</param>
/// <param name="Right">Off the right.</param>
/// <param name="Bottom">Off the bottom.</param>
internal readonly record struct PageCrop(double Left, double Top, double Right, double Bottom)
{
	/// <summary>
	/// Gives the same crop as it is seen once the page is turned.
	/// </summary>
	/// <param name="quarters">How many quarters clockwise, or the other way if negative.</param>
	/// <returns>The crop.</returns>
	public PageCrop Turn(int quarters)
	{
		// What was at the top is now at the right
		return (quarters & 3) switch
		{
			1 => new PageCrop(this.Bottom, this.Left, this.Top, this.Right),
			2 => new PageCrop(this.Right, this.Bottom, this.Left, this.Top),
			3 => new PageCrop(this.Top, this.Right, this.Bottom, this.Left),
			_ => this
		};
	}
}
