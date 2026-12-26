namespace Latiprimere.Documents.Designer.Editing;

/// <summary>
/// Where a placed item is in its panel, in millimetres from the panel's top left.
/// </summary>
/// <param name="X">Its left.</param>
/// <param name="Y">Its top.</param>
/// <param name="Width">Its width, or 0 where it isn't known.</param>
/// <param name="Height">Its height, or 0 where it isn't known.</param>
internal readonly record struct PlacedBox(double X, double Y, double Width, double Height)
{
	/// <summary>Gets its right.</summary>
	public double Right
	{
		get
		{
			return this.X + this.Width;
		}
	}

	/// <summary>Gets its bottom.</summary>
	public double Bottom
	{
		get
		{
			return this.Y + this.Height;
		}
	}

	/// <summary>
	/// Gets the box around boxes.
	/// </summary>
	/// <param name="boxes">The boxes, one or more.</param>
	/// <returns>The box.</returns>
	public static PlacedBox Around(IReadOnlyCollection<PlacedBox> boxes)
	{
		ArgumentNullException.ThrowIfNull(boxes);

		double left = boxes.Min(box => box.X);
		double top = boxes.Min(box => box.Y);

		return new PlacedBox(left, top, boxes.Max(box => box.Right) - left, boxes.Max(box => box.Bottom) - top);
	}

	/// <summary>
	/// Gets where it starts and how long it is, one way.
	/// </summary>
	/// <param name="across">Whether across, rather than down.</param>
	/// <returns>Its left and width, or its top and height.</returns>
	public (double Start, double Size) Along(bool across)
	{
		return across ? (this.X, this.Width) : (this.Y, this.Height);
	}
}
