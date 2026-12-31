using CommunityToolkit.Mvvm.ComponentModel;

namespace Latiprimere.Scanning.Dialogs.Avalonia.Pages;

/// <summary>
/// A number the user types, or drags a slider for, while a page is adjusted: how far to straighten it, or how much to
/// brighten it or change its contrast. It goes as far one way as the other, and 0 changes nothing.
/// </summary>
internal sealed class AdjusterValue : ObservableObject
{
	/// <summary>How many decimals it has.</summary>
	private readonly int decimals;

	/// <summary>The number, or <see langword="null"/> for an empty field.</summary>
	private decimal? typed;

	/// <summary>
	/// Initialises a new instance of the <see cref="AdjusterValue"/> class.
	/// </summary>
	/// <param name="title">What it is called on the screen.</param>
	/// <param name="name">What a screen reader calls it, with its unit.</param>
	/// <param name="limit">The furthest it goes, either way.</param>
	/// <param name="increment">How far one press of an arrow key goes.</param>
	/// <param name="decimals">How many decimals it has.</param>
	/// <param name="value">What it is now.</param>
	public AdjusterValue(string title, string name, double limit, decimal increment, int decimals, double value)
	{
		this.Title = title;
		this.Name = name;
		this.Max = (decimal)limit;
		this.Increment = increment;
		this.decimals = decimals;
		this.typed = this.Limit((decimal)value);
	}

	/// <summary>Gets what it is called on the screen.</summary>
	public string Title { get; }

	/// <summary>Gets what a screen reader calls it.</summary>
	public string Name { get; }

	/// <summary>Gets the least it can be.</summary>
	public decimal Min
	{
		get
		{
			return -this.Max;
		}
	}

	/// <summary>Gets the most it can be.</summary>
	public decimal Max { get; }

	/// <summary>Gets how far one press of an arrow key goes.</summary>
	public decimal Increment { get; }

	/// <summary>Gets or sets the number as typed; an empty field is 0.</summary>
	public decimal? Typed
	{
		get
		{
			return this.typed;
		}
		set
		{
			decimal? limited = value is decimal number ? this.Limit(number) : null;

			if (limited != this.typed)
			{
				this.typed = limited;
				this.OnPropertyChanged();
				this.OnPropertyChanged(nameof(this.Value));
			}
			else if (value != limited)
			{
				// The field has something else, and goes back
				this.OnPropertyChanged();
			}
		}
	}

	/// <summary>Gets or sets the number as a slider has it.</summary>
	public double Value
	{
		get
		{
			return (double)(this.typed ?? 0);
		}
		set
		{
			// A slider says 0 as well when the field is emptied, which then stays empty
			if (value != this.Value)
			{
				this.Typed = (decimal)value;
			}
		}
	}

	/// <summary>
	/// Keeps a number within what is possible.
	/// </summary>
	/// <param name="number">The number.</param>
	/// <returns>The number, in whole steps.</returns>
	private decimal Limit(decimal number)
	{
		return Math.Round(Math.Clamp(number, this.Min, this.Max), this.decimals, MidpointRounding.AwayFromZero);
	}
}
