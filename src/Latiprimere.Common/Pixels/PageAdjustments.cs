namespace Latiprimere;

/// <summary>
/// What a user does to a scanned page besides turning it by quarters: straighten it, crop it, and make it brighter or give
/// it more contrast, in that order (ADR 0103).
/// </summary>
internal sealed record PageAdjustments
{
	/// <summary>The furthest a page can be straightened, either way, in degrees.</summary>
	public const double MaxAngle = 10;

	/// <summary>The most brightness or contrast can be changed, either way.</summary>
	public const int MaxTone = 100;

	/// <summary>Gets a page left as it is.</summary>
	public static PageAdjustments None { get; } = new PageAdjustments();

	/// <summary>Gets how far it is turned to straighten it, in degrees clockwise.</summary>
	/// <exception cref="ArgumentOutOfRangeException">It is further than <see cref="MaxAngle"/>, or isn't a number.</exception>
	public double Angle
	{
		get;
		init
		{
			PageAdjustments.Check(value, PageAdjustments.MaxAngle, nameof(this.Angle));
			field = value;
		}
	}

	/// <summary>Gets what is cut off it, once it is straight.</summary>
	/// <exception cref="ArgumentOutOfRangeException">A side is less than 0, or isn't a number.</exception>
	public PageCrop Crop
	{
		get;
		init
		{
			foreach (double side in new[] { value.Left, value.Top, value.Right, value.Bottom })
			{
				if (!double.IsFinite(side) || side < 0)
				{
					throw new ArgumentOutOfRangeException(nameof(this.Crop), value, null);
				}
			}

			field = value;
		}
	}

	/// <summary>Gets how much brighter it is made, or darker if less than 0.</summary>
	/// <exception cref="ArgumentOutOfRangeException">It is further than <see cref="MaxTone"/>.</exception>
	public int Brightness
	{
		get;
		init
		{
			PageAdjustments.Check(value, PageAdjustments.MaxTone, nameof(this.Brightness));
			field = value;
		}
	}

	/// <summary>Gets how much more contrast it is given, or less if less than 0.</summary>
	/// <exception cref="ArgumentOutOfRangeException">It is further than <see cref="MaxTone"/>.</exception>
	public int Contrast
	{
		get;
		init
		{
			PageAdjustments.Check(value, PageAdjustments.MaxTone, nameof(this.Contrast));
			field = value;
		}
	}

	/// <summary>
	/// Refuses a value that goes too far.
	/// </summary>
	/// <param name="value">The value.</param>
	/// <param name="limit">The furthest it can go, either way.</param>
	/// <param name="name">What it is.</param>
	/// <exception cref="ArgumentOutOfRangeException">It goes further, or isn't a number.</exception>
	private static void Check(double value, double limit, string name)
	{
		if (!(Math.Abs(value) <= limit))
		{
			throw new ArgumentOutOfRangeException(name, value, null);
		}
	}
}
