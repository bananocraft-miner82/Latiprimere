using CommunityToolkit.Mvvm.ComponentModel;

namespace Latiprimere.Dialogs.Avalonia.Choices;

/// <summary>
/// A setting chosen from a list, the printer's default first.
/// </summary>
internal partial class ListOption : FormOption
{
	/// <summary>
	/// Initialises a new instance of the <see cref="ListOption"/> class.
	/// </summary>
	/// <param name="kind">The setting.</param>
	/// <param name="placement">What becomes of it on this printer.</param>
	/// <param name="choices">The choices, the printer's default first.</param>
	/// <param name="selected">The one it starts at.</param>
	public ListOption(PrintOptionKinds kind, OptionPlacement placement, IReadOnlyList<Choice> choices, Choice selected)
		: base(kind, placement)
	{
		ArgumentNullException.ThrowIfNull(choices);
		ArgumentNullException.ThrowIfNull(selected);

		this.Choices = choices;
		this.Selected = selected;
	}

	/// <summary>Gets the choices, the printer's default first.</summary>
	public IReadOnlyList<Choice> Choices { get; }

	/// <summary>
	/// Gets or sets the one chosen; <see langword="null"/>, which a list may set while it is taken away, is the
	/// printer's default.
	/// </summary>
	[ObservableProperty]
	public partial Choice? Selected { get; set; }

	/// <summary>Gets the value chosen, or <see langword="null"/> for the printer's default.</summary>
	public object? Value
	{
		get
		{
			return this.IsUsed ? this.Selected?.Value : null;
		}
	}

	/// <inheritdoc/>
	public override bool IsSet
	{
		get
		{
			return this.Value is not null;
		}
	}
}
