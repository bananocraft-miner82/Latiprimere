using System.Globalization;
using Latiprimere.Documents.Resources;

namespace Latiprimere.Documents;

/// <summary>
/// A distance on a page: made from millimetres, centimetres, inches or points, and kept in points, a 1/72 of an inch,
/// as PDF measures (ADR 0078, D2).
/// </summary>
/// <remarks>
/// Lengths can be added, subtracted, scaled and compared. A length may be negative, as a difference can be, but
/// never infinite or not a number.
/// </remarks>
public readonly struct Length : IEquatable<Length>, IComparable<Length>
{
	/// <summary>Points in a millimetre.</summary>
	private const double PointsPerMillimeter = 72 / 25.4;

	/// <summary>
	/// Initialises a new instance of the <see cref="Length"/> struct.
	/// </summary>
	/// <param name="points">The length in points.</param>
	/// <exception cref="ArgumentOutOfRangeException"><paramref name="points"/> isn't finite.</exception>
	private Length(double points)
	{
		this.Points = Length.ThrowIfNotFinite(points);
	}

	/// <summary>
	/// Gets a length of zero.
	/// </summary>
	public static Length Zero
	{
		get
		{
			return default;
		}
	}

	/// <summary>
	/// Gets the length in points, a 1/72 of an inch.
	/// </summary>
	public double Points { get; }

	/// <summary>
	/// Gets the length in millimetres.
	/// </summary>
	public double Millimeters
	{
		get
		{
			return this.Points / Length.PointsPerMillimeter;
		}
	}

	/// <summary>
	/// Gets the length in centimetres.
	/// </summary>
	public double Centimeters
	{
		get
		{
			return this.Millimeters / 10;
		}
	}

	/// <summary>
	/// Gets the length in inches.
	/// </summary>
	public double Inches
	{
		get
		{
			return this.Points / 72;
		}
	}

	/// <summary>
	/// Makes a length from points, a 1/72 of an inch.
	/// </summary>
	/// <param name="points">The length in points.</param>
	/// <returns>The length.</returns>
	/// <exception cref="ArgumentOutOfRangeException"><paramref name="points"/> isn't finite.</exception>
	public static Length FromPoints(double points)
	{
		return new Length(points);
	}

	/// <summary>
	/// Makes a length from millimetres.
	/// </summary>
	/// <param name="millimeters">The length in millimetres.</param>
	/// <returns>The length.</returns>
	/// <exception cref="ArgumentOutOfRangeException"><paramref name="millimeters"/> isn't finite.</exception>
	public static Length FromMillimeters(double millimeters)
	{
		return new Length(Length.ThrowIfNotFinite(millimeters) * Length.PointsPerMillimeter);
	}

	/// <summary>
	/// Makes a length from centimetres.
	/// </summary>
	/// <param name="centimeters">The length in centimetres.</param>
	/// <returns>The length.</returns>
	/// <exception cref="ArgumentOutOfRangeException"><paramref name="centimeters"/> isn't finite.</exception>
	public static Length FromCentimeters(double centimeters)
	{
		return new Length(Length.ThrowIfNotFinite(centimeters) * 10 * Length.PointsPerMillimeter);
	}

	/// <summary>
	/// Makes a length from inches.
	/// </summary>
	/// <param name="inches">The length in inches.</param>
	/// <returns>The length.</returns>
	/// <exception cref="ArgumentOutOfRangeException"><paramref name="inches"/> isn't finite.</exception>
	public static Length FromInches(double inches)
	{
		return new Length(Length.ThrowIfNotFinite(inches) * 72);
	}

	/// <summary>
	/// Gets the longer of two lengths.
	/// </summary>
	/// <param name="first">One length.</param>
	/// <param name="second">The other.</param>
	/// <returns>The longer.</returns>
	public static Length Max(Length first, Length second)
	{
		return first.Points >= second.Points ? first : second;
	}

	/// <summary>
	/// Gets the shorter of two lengths.
	/// </summary>
	/// <param name="first">One length.</param>
	/// <param name="second">The other.</param>
	/// <returns>The shorter.</returns>
	public static Length Min(Length first, Length second)
	{
		return first.Points <= second.Points ? first : second;
	}

	/// <summary>
	/// Adds two lengths.
	/// </summary>
	/// <param name="left">One length.</param>
	/// <param name="right">The other.</param>
	/// <returns>Their sum.</returns>
	/// <exception cref="ArgumentOutOfRangeException">The sum is too large to be finite.</exception>
	public static Length operator +(Length left, Length right)
	{
		return new Length(left.Points + right.Points);
	}

	/// <summary>
	/// Subtracts one length from another.
	/// </summary>
	/// <param name="left">The length.</param>
	/// <param name="right">What to take from it.</param>
	/// <returns>The difference.</returns>
	/// <exception cref="ArgumentOutOfRangeException">The difference is too large to be finite.</exception>
	public static Length operator -(Length left, Length right)
	{
		return new Length(left.Points - right.Points);
	}

	/// <summary>
	/// Negates a length.
	/// </summary>
	/// <param name="length">The length.</param>
	/// <returns>The length, negated.</returns>
	public static Length operator -(Length length)
	{
		return new Length(-length.Points);
	}

	/// <summary>
	/// Scales a length.
	/// </summary>
	/// <param name="length">The length.</param>
	/// <param name="factor">How many times as long.</param>
	/// <returns>The length, scaled.</returns>
	/// <exception cref="ArgumentOutOfRangeException">The factor or the result isn't finite.</exception>
	public static Length operator *(Length length, double factor)
	{
		return new Length(length.Points * Length.ThrowIfNotFinite(factor));
	}

	/// <summary>
	/// Scales a length.
	/// </summary>
	/// <param name="factor">How many times as long.</param>
	/// <param name="length">The length.</param>
	/// <returns>The length, scaled.</returns>
	/// <exception cref="ArgumentOutOfRangeException">The factor or the result isn't finite.</exception>
	public static Length operator *(double factor, Length length)
	{
		return length * factor;
	}

	/// <summary>
	/// Divides a length.
	/// </summary>
	/// <param name="length">The length.</param>
	/// <param name="divisor">What to divide it by.</param>
	/// <returns>The length, divided.</returns>
	/// <exception cref="ArgumentOutOfRangeException">The divisor or the result isn't finite, as when dividing by
	/// zero.</exception>
	public static Length operator /(Length length, double divisor)
	{
		return new Length(length.Points / Length.ThrowIfNotFinite(divisor));
	}

	/// <summary>
	/// Works out how many times one length goes into another.
	/// </summary>
	/// <param name="length">The length.</param>
	/// <param name="divisor">The length to divide it by.</param>
	/// <returns>The ratio.</returns>
	public static double operator /(Length length, Length divisor)
	{
		return length.Points / divisor.Points;
	}

	/// <summary>
	/// Compares two lengths for equality.
	/// </summary>
	/// <param name="left">One length.</param>
	/// <param name="right">The other.</param>
	/// <returns>Whether they are the same, to the point.</returns>
	public static bool operator ==(Length left, Length right)
	{
		return left.Equals(right);
	}

	/// <summary>
	/// Compares two lengths for inequality.
	/// </summary>
	/// <param name="left">One length.</param>
	/// <param name="right">The other.</param>
	/// <returns>Whether they differ.</returns>
	public static bool operator !=(Length left, Length right)
	{
		return !left.Equals(right);
	}

	/// <summary>
	/// Compares two lengths.
	/// </summary>
	/// <param name="left">One length.</param>
	/// <param name="right">The other.</param>
	/// <returns>Whether the first is shorter.</returns>
	public static bool operator <(Length left, Length right)
	{
		return left.Points < right.Points;
	}

	/// <summary>
	/// Compares two lengths.
	/// </summary>
	/// <param name="left">One length.</param>
	/// <param name="right">The other.</param>
	/// <returns>Whether the first is longer.</returns>
	public static bool operator >(Length left, Length right)
	{
		return left.Points > right.Points;
	}

	/// <summary>
	/// Compares two lengths.
	/// </summary>
	/// <param name="left">One length.</param>
	/// <param name="right">The other.</param>
	/// <returns>Whether the first is no longer.</returns>
	public static bool operator <=(Length left, Length right)
	{
		return left.Points <= right.Points;
	}

	/// <summary>
	/// Compares two lengths.
	/// </summary>
	/// <param name="left">One length.</param>
	/// <param name="right">The other.</param>
	/// <returns>Whether the first is no shorter.</returns>
	public static bool operator >=(Length left, Length right)
	{
		return left.Points >= right.Points;
	}

	/// <inheritdoc/>
	public bool Equals(Length other)
	{
		return this.Points.Equals(other.Points);
	}

	/// <inheritdoc/>
	public override bool Equals(object? obj)
	{
		return obj is Length other && this.Equals(other);
	}

	/// <inheritdoc/>
	public override int GetHashCode()
	{
		return this.Points.GetHashCode();
	}

	/// <inheritdoc/>
	public int CompareTo(Length other)
	{
		return this.Points.CompareTo(other.Points);
	}

	/// <summary>
	/// Describes the length, in points and millimetres.
	/// </summary>
	/// <returns>Such as <c>28.35 pt (10 mm)</c>.</returns>
	public override string ToString()
	{
		return string.Format(CultureInfo.InvariantCulture, "{0:0.##} pt ({1:0.##} mm)", this.Points, this.Millimeters);
	}

	/// <summary>
	/// Refuses a number that isn't finite.
	/// </summary>
	/// <param name="value">The number.</param>
	/// <returns>The number.</returns>
	/// <exception cref="ArgumentOutOfRangeException">It isn't.</exception>
	private static double ThrowIfNotFinite(double value)
	{
		return double.IsFinite(value)
			? value
			: throw new ArgumentOutOfRangeException(nameof(value), value, ExceptionMessages.FormatLengthNotFinite(value));
	}
}
