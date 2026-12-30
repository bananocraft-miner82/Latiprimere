using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;

namespace Latiprimere.Dialogs.Avalonia.Choices;

/// <summary>
/// One of the printer's own settings: a list, ticks where it takes several, a whole number, or text. Left alone, it
/// isn't set, and the printer's default applies.
/// </summary>
internal sealed partial class VendorSetting : ObservableObject
{
	/// <summary>Between several values, as <see cref="PrintOptions.VendorOptions"/> takes them.</summary>
	private const char ValueSeparator = ',';

	/// <summary>
	/// Initialises a new instance of the <see cref="VendorSetting"/> class.
	/// </summary>
	/// <param name="option">The setting, as the printer lists it.</param>
	/// <param name="value">The value it starts at, which <see cref="Takes"/> has allowed, or <see langword="null"/> for
	/// the printer's default.</param>
	public VendorSetting(VendorOption option, string? value)
	{
		ArgumentNullException.ThrowIfNull(option);

		string[] values = value?.Split(VendorSetting.ValueSeparator, StringSplitOptions.TrimEntries) ?? [];
		string? defaultName = option.Choices.FirstOrDefault(choice => choice.Value == option.DefaultValue)?.DisplayName ?? option.DefaultValue;

		this.Option = option;

		this.Choices =
		[
			new Choice(OptionNames.NamePrinterDefault(defaultName), null),
			.. option.Choices.Select(choice => new Choice(choice.DisplayName, choice.Value))
		];

		this.Ticks = [.. option.Choices.Select(choice => new TickChoice(choice.DisplayName, choice.Value, values.Contains(choice.Value)))];
		this.Selected = this.Choices.FirstOrDefault(choice => value is not null && Equals(choice.Value, value)) ?? this.Choices[0];
		this.Number = this.IsNumber && value is not null ? WholeNumbers.Read<long>(value) : null;
		this.Text = this.IsText ? value ?? string.Empty : string.Empty;

		foreach (TickChoice tick in this.Ticks)
		{
			tick.PropertyChanged += (sender, e) => this.OnPropertyChanged(nameof(this.Ticks));
		}
	}

	/// <summary>Gets the setting, as the printer lists it.</summary>
	public VendorOption Option { get; }

	/// <summary>Gets a value indicating whether it is one choice from a list.</summary>
	public bool IsList
	{
		get
		{
			return this.Option.Kind == VendorOptionKind.Choice && !this.Option.AllowsSeveralValues;
		}
	}

	/// <summary>Gets a value indicating whether it is choices that can be ticked together.</summary>
	public bool IsTicks
	{
		get
		{
			return this.Option.Kind == VendorOptionKind.Choice && this.Option.AllowsSeveralValues;
		}
	}

	/// <summary>Gets a value indicating whether it is a whole number.</summary>
	public bool IsNumber
	{
		get
		{
			return this.Option.Kind == VendorOptionKind.Number;
		}
	}

	/// <summary>Gets a value indicating whether it is text, as is a kind added later.</summary>
	public bool IsText
	{
		get
		{
			return !this.IsList && !this.IsTicks && !this.IsNumber;
		}
	}

	/// <summary>Gets a list's choices, the printer's default first.</summary>
	public IReadOnlyList<Choice> Choices { get; }

	/// <summary>Gets the choices that can be ticked.</summary>
	public IReadOnlyList<TickChoice> Ticks { get; }

	/// <summary>Gets or sets the one chosen from a list.</summary>
	[ObservableProperty]
	public partial Choice? Selected { get; set; }

	/// <summary>Gets or sets the number, or <see langword="null"/> for the printer's default.</summary>
	[ObservableProperty]
	public partial decimal? Number { get; set; }

	/// <summary>Gets or sets the text, or empty for the printer's default.</summary>
	[ObservableProperty]
	public partial string Text { get; set; }

	/// <summary>
	/// Says whether a printer's setting takes a value, as far as the printer says.
	/// </summary>
	/// <param name="option">The setting.</param>
	/// <param name="value">The value.</param>
	/// <returns>Whether it does.</returns>
	public static bool Takes(VendorOption option, string value)
	{
		ArgumentNullException.ThrowIfNull(option);
		ArgumentNullException.ThrowIfNull(value);

		if (option.Kind == VendorOptionKind.Number)
		{
			return WholeNumbers.Read<long>(value) is long number && WholeNumbers.IsWithin(number, option.MinValue, option.MaxValue);
		}

		if (option.Kind != VendorOptionKind.Choice)
		{
			return true;
		}

		string[] values = option.AllowsSeveralValues ? value.Split(VendorSetting.ValueSeparator, StringSplitOptions.TrimEntries) : [value];

		return values.All(each => option.Choices.Any(choice => choice.Value == each));
	}

	/// <summary>
	/// Gives the value, as <see cref="PrintOptions.VendorOptions"/> takes it.
	/// </summary>
	/// <returns>The value, several separated by commas, or <see langword="null"/> for the printer's default.</returns>
	public string? GetValue()
	{
		if (this.IsList)
		{
			return this.Selected?.Value as string;
		}

		if (this.IsTicks)
		{
			string[] ticked = [.. this.Ticks.Where(tick => tick.IsTicked).Select(tick => (string)tick.Value)];

			return ticked.Length > 0 ? string.Join(VendorSetting.ValueSeparator, ticked) : null;
		}

		if (this.IsNumber)
		{
			return this.Number is decimal number && WholeNumbers.IsWithin(number, this.Option.MinValue, this.Option.MaxValue)
				? decimal.ToInt64(number).ToString(CultureInfo.InvariantCulture)
				: null;
		}

		return string.IsNullOrEmpty(this.Text) ? null : this.Text;
	}

	/// <summary>
	/// Finds what is wrong with the value: only a number can be.
	/// </summary>
	/// <returns>What is wrong, in words for the user, or <see langword="null"/>.</returns>
	public string? FindProblem()
	{
		return this.IsNumber && this.Number is decimal number && !WholeNumbers.IsWithin(number, this.Option.MinValue, this.Option.MaxValue)
			? OptionNames.DescribeLimits(this.Option.DisplayName, this.Option.MinValue, this.Option.MaxValue)
			: null;
	}
}
