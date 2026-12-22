using System.Globalization;
using Latiprimere.Documents.Designer.Resources;

namespace Latiprimere.Documents.Designer.Editing;

/// <summary>
/// A number, entered in a box with up and down: a length in millimetres, which can be typed in another unit, a whole
/// number, or any other, such as a font's size in points.
/// </summary>
internal sealed class NumberInput : PropertyInput
{
	/// <summary>How many decimals a number keeps when it's stepped.</summary>
	private const int Decimals = 3;

	/// <summary>Gets the unit shown in the box, or <see langword="null"/>.</summary>
	public string? Unit { get; init; }

	/// <summary>Gets a value indicating whether it's a length, which <c>cm</c>, <c>in</c> or <c>pt</c> can follow.</summary>
	public bool IsLength { get; init; }

	/// <summary>Gets a value indicating whether it's a whole number.</summary>
	public bool IsWhole { get; init; }

	/// <summary>Gets the least it may be, or <see langword="null"/>.</summary>
	public double? Least { get; init; }

	/// <summary>Gets a value indicating whether it must be more than <see cref="Least"/>.</summary>
	public bool IsLeastExcluded { get; init; }

	/// <summary>Gets the most it may be, or <see langword="null"/>.</summary>
	public double? Most { get; init; }

	/// <summary>Gets how much up and down change it by.</summary>
	public double Step { get; init; } = 1;

	/// <summary>Gets how much they change it by with Shift.</summary>
	public double FineStep { get; init; } = 1;

	/// <summary>Gets what up and down start from when it's left out, such as the size an element has on the page, or
	/// <see langword="null"/> to start from the least.</summary>
	public Func<double?>? Start { get; init; }

	/// <inheritdoc/>
	public override string? Limits
	{
		get
		{
			return (this.Least, this.Most) switch
			{
				(double least, double most) when this.IsLeastExcluded => DesignerStrings.FormatLimitsMoreThanTo(PropertyValues.FormatNumber(least), PropertyValues.FormatNumber(most)),
				(double least, double most)                           => DesignerStrings.FormatLimitsRange(PropertyValues.FormatNumber(least), PropertyValues.FormatNumber(most)),
				(double least, null) when this.IsLeastExcluded        => DesignerStrings.FormatLimitsMoreThan(PropertyValues.FormatNumber(least)),
				(double least, null)                                  => DesignerStrings.FormatLimitsAtLeast(PropertyValues.FormatNumber(least)),
				_                                                     => null,
			};
		}
	}

	/// <summary>
	/// Makes the input for a length of 0 or more: 0.5 mm a step, 0.1 mm with Shift.
	/// </summary>
	/// <param name="isOptional">Whether it may be left out.</param>
	/// <param name="start">What up and down start from when it's left out, or <see langword="null"/>.</param>
	/// <returns>The input.</returns>
	public static NumberInput Length(bool isOptional = false, Func<double?>? start = null)
	{
		return new NumberInput { Unit = DesignerStrings.UnitMillimetres, IsLength = true, IsOptional = isOptional, Least = 0, Step = 0.5, FineStep = 0.1, Start = start };
	}

	/// <summary>
	/// Makes the input for a whole number.
	/// </summary>
	/// <param name="least">The least it may be.</param>
	/// <param name="most">The most it may be, or <see langword="null"/>.</param>
	/// <param name="isOptional">Whether it may be left out.</param>
	/// <returns>The input.</returns>
	public static NumberInput Whole(int least, int? most = null, bool isOptional = false)
	{
		return new NumberInput { IsWhole = true, IsOptional = isOptional, Least = least, Most = most };
	}

	/// <inheritdoc/>
	public override string? Check(string text)
	{
		ArgumentNullException.ThrowIfNull(text);

		if (string.IsNullOrWhiteSpace(text))
		{
			return this.IsOptional ? null : DesignerStrings.ValueMissing;
		}

		double value;

		try
		{
			value = this.Parse(text);
		}
		catch (FormatException exception)
		{
			return exception.Message;
		}

		return this.IsAllowed(value) ? null : DesignerStrings.FormatValueOutOfRange(this.Limits);
	}

	/// <summary>
	/// Steps a number up or down, stopping at the least and the most.
	/// </summary>
	/// <param name="text">The number now, as text.</param>
	/// <param name="up">Whether up, or down.</param>
	/// <param name="fine">Whether by the smaller step, as with Shift.</param>
	/// <returns>The number stepped, as text, or <see langword="null"/> if it can't be.</returns>
	public string? Stepped(string text, bool up, bool fine)
	{
		ArgumentNullException.ThrowIfNull(text);

		double step = fine ? this.FineStep : this.Step;
		double value;

		if (string.IsNullOrWhiteSpace(text))
		{
			if (this.Start?.Invoke() is not double start)
			{
				// With nothing to start from, up gives the least that says something, and down nothing
				return up ? this.Format(this.Least is double least and > 0 ? least : step) : null;
			}

			value = start;
		}
		else if (this.Check(text) is not null)
		{
			return null;
		}
		else
		{
			value = this.Parse(text);
		}

		double stepped = Math.Round(value + (up ? step : -step), NumberInput.Decimals);
		stepped = Math.Clamp(stepped, this.IsLeastExcluded ? double.MinValue : this.Least ?? double.MinValue, this.Most ?? double.MaxValue);

		return !this.IsAllowed(stepped) || stepped == value ? null : this.Format(stepped);
	}

	/// <summary>
	/// Gets whether a number is within the limits.
	/// </summary>
	/// <param name="value">The number.</param>
	/// <returns>Whether it is.</returns>
	private bool IsAllowed(double value)
	{
		return !(value < this.Least) && !(value > this.Most) && !(this.IsLeastExcluded && value == this.Least);
	}

	/// <summary>
	/// Reads a number.
	/// </summary>
	/// <param name="text">The text.</param>
	/// <returns>The number, a length in millimetres.</returns>
	/// <exception cref="FormatException">The text isn't a number, or a length.</exception>
	private double Parse(string text)
	{
		return this.IsLength ? PropertyValues.ParseLength(text).Millimeters
			: this.IsWhole ? PropertyValues.ParseInteger(text)
			: PropertyValues.ParseNumber(text);
	}

	/// <summary>
	/// Writes a number as the property reads it.
	/// </summary>
	/// <param name="value">The number, a length in millimetres.</param>
	/// <returns>The text.</returns>
	private string Format(double value)
	{
		return this.IsLength ? PropertyValues.FormatLength(Documents.Length.FromMillimeters(value))
			: this.IsWhole ? ((int)value).ToString(CultureInfo.CurrentCulture)
			: PropertyValues.FormatNumber(value);
	}
}
