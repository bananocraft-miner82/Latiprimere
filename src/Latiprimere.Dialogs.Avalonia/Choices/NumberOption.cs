using CommunityToolkit.Mvvm.ComponentModel;
using Latiprimere.Dialogs.Avalonia.Resources;

namespace Latiprimere.Dialogs.Avalonia.Choices;

/// <summary>
/// A setting that is a whole number, such as the copies.
/// </summary>
internal partial class NumberOption : FormOption
{
	/// <summary>The number that is the same as not setting it, if there is one.</summary>
	private readonly int? unset;

	/// <summary>
	/// Initialises a new instance of the <see cref="NumberOption"/> class.
	/// </summary>
	/// <param name="kind">The setting.</param>
	/// <param name="placement">What becomes of it on this printer.</param>
	/// <param name="limits">The smallest and largest number.</param>
	/// <param name="number">The number it starts at, or <see langword="null"/> for the printer's default.</param>
	/// <param name="unset">The number that is the same as not setting it, such as one copy, which then has to be typed;
	/// or <see langword="null"/> where it can be left empty for the printer's default.</param>
	public NumberOption(PrintOptionKinds kind, OptionPlacement placement, (int Min, int Max) limits, decimal? number, int? unset = null)
		: base(kind, placement)
	{
		this.Min = limits.Min;
		this.Max = limits.Max;
		this.unset = unset;
		this.Number = number ?? unset;
	}

	/// <summary>Gets the smallest number.</summary>
	public int Min { get; }

	/// <summary>Gets the largest number.</summary>
	public int Max { get; }

	/// <summary>Gets what to show when it is empty: that it is then the printer's default, or nothing where it can't be.</summary>
	public string? Hint
	{
		get
		{
			return this.unset is null ? DialogStrings.PrinterDefault : null;
		}
	}

	/// <summary>Gets or sets the number, or <see langword="null"/> for the printer's default.</summary>
	[ObservableProperty]
	public partial decimal? Number { get; set; }

	/// <summary>Gets the number as it goes into the job, or <see langword="null"/> for the printer's default.</summary>
	public int? Whole
	{
		get
		{
			return this.IsUsed && this.Number is decimal number && WholeNumbers.IsWithin(number, this.Min, this.Max) ? (int)number : null;
		}
	}

	/// <inheritdoc/>
	public override bool IsSet
	{
		get
		{
			return this.IsUsed && this.Number is decimal number && number != this.unset;
		}
	}

	/// <inheritdoc/>
	public override string? FindProblem()
	{
		bool isFine = this.Number is decimal number ? WholeNumbers.IsWithin(number, this.Min, this.Max) : this.unset is null;

		return isFine ? null : OptionNames.DescribeLimits(this.Title, this.Min, this.Max);
	}
}
