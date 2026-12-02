using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using Latiprimere.Demo.Presentation;
using Latiprimere.Demo.Resources;

namespace Latiprimere.Demo.ViewModels.Printing;

/// <summary>
/// Edits one vendor option, as its kind says: a list, ticked choices where it takes several, a number within its
/// limits, or text. Left alone, it isn't set, and the printer's default applies.
/// </summary>
internal sealed partial class VendorOptionEditorViewModel : ObservableObject
{
	private const string ValueSeparator = ","; // Between several values, as PrintOptions.VendorOptions reads them

	/// <summary>
	/// Initialises a new instance of the <see cref="VendorOptionEditorViewModel"/> class.
	/// </summary>
	/// <param name="option">The option.</param>
	public VendorOptionEditorViewModel(VendorOption option)
	{
		ArgumentNullException.ThrowIfNull(option);

		this.Option = option;
		this.Choices =
		[
			new OptionChoice(DemoStrings.PrinterDefault, null),
			.. option.Choices.Select(choice => new OptionChoice(choice.DisplayName, choice.Value)),
		];
		this.SeveralChoices = [.. option.Choices.Select(choice => new CheckChoiceViewModel(choice.DisplayName, choice.Value))];
		this.SelectedChoice = this.Choices[0];
		this.Text = string.Empty;
	}

	/// <summary>Gets the option.</summary>
	public VendorOption Option { get; }

	/// <summary>Gets the option's name, with its key.</summary>
	public string Title
	{
		get
		{
			return DemoStrings.FormatNamedId(this.Option.DisplayName, this.Option.Key);
		}
	}

	/// <summary>Gets a value indicating whether it is edited as one choice from a list.</summary>
	public bool IsSingleChoice
	{
		get
		{
			return this.Option.Kind == VendorOptionKind.Choice && !this.Option.AllowsSeveralValues;
		}
	}

	/// <summary>Gets a value indicating whether it is edited as choices ticked.</summary>
	public bool IsSeveralChoices
	{
		get
		{
			return this.Option.Kind == VendorOptionKind.Choice && this.Option.AllowsSeveralValues;
		}
	}

	/// <summary>Gets a value indicating whether it is edited as a number.</summary>
	public bool IsNumber
	{
		get
		{
			return this.Option.Kind == VendorOptionKind.Number;
		}
	}

	/// <summary>Gets a value indicating whether it is edited as text, as are kinds the demo doesn't know.</summary>
	public bool IsText
	{
		get
		{
			return !this.IsSingleChoice && !this.IsSeveralChoices && !this.IsNumber;
		}
	}

	/// <summary>Gets the choices of a single-choice option, the printer's default first.</summary>
	public IReadOnlyList<OptionChoice> Choices { get; }

	/// <summary>Gets the choices of an option that takes several.</summary>
	public IReadOnlyList<CheckChoiceViewModel> SeveralChoices { get; }

	/// <summary>Gets the smallest number allowed.</summary>
	public decimal Minimum
	{
		get
		{
			return this.Option.MinValue ?? long.MinValue;
		}
	}

	/// <summary>Gets the largest number allowed.</summary>
	public decimal Maximum
	{
		get
		{
			return this.Option.MaxValue ?? long.MaxValue;
		}
	}

	/// <summary>Gets the option's default, for the editor's placeholder.</summary>
	public string DefaultText
	{
		get
		{
			return DisplayNames.OrNotReported(this.Option.DefaultValue);
		}
	}

	/// <summary>Gets or sets the choice of a single-choice option.</summary>
	[ObservableProperty]
	public partial OptionChoice SelectedChoice { get; set; }

	/// <summary>Gets or sets a number option's value, or null to leave it unset.</summary>
	[ObservableProperty]
	public partial decimal? Number { get; set; }

	/// <summary>Gets or sets a text option's value, or empty to leave it unset.</summary>
	[ObservableProperty]
	public partial string Text { get; set; }

	/// <summary>
	/// Gives the value to set, as <see cref="PrintOptions.VendorOptions"/> takes it.
	/// </summary>
	/// <returns>The value, several separated by commas, or null to leave the option unset.</returns>
	public string? GetValue()
	{
		if (this.IsSingleChoice)
		{
			return this.SelectedChoice.Value as string;
		}

		if (this.IsSeveralChoices)
		{
			List<string> ticked = [.. this.SeveralChoices.Where(choice => choice.IsChecked).Select(choice => (string)choice.Value)];

			return ticked.Count > 0 ? string.Join(VendorOptionEditorViewModel.ValueSeparator, ticked) : null;
		}

		if (this.IsNumber)
		{
			return this.Number is decimal number
				? decimal.ToInt64(Math.Round(number)).ToString(CultureInfo.InvariantCulture)
				: null;
		}

		return this.Text.Length > 0 ? this.Text : null;
	}
}
