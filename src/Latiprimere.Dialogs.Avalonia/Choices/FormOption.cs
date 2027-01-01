using CommunityToolkit.Mvvm.ComponentModel;

namespace Latiprimere.Dialogs.Avalonia.Choices;

/// <summary>
/// One setting in the dialog, with the value chosen for it.
/// </summary>
internal abstract partial class FormOption : ObservableObject
{
	/// <summary>
	/// Initialises a new instance of the <see cref="FormOption"/> class.
	/// </summary>
	/// <param name="kind">The setting.</param>
	/// <param name="placement">What becomes of it on this printer.</param>
	protected FormOption(PrintOptionKinds kind, OptionPlacement placement)
	{
		this.Kind = kind;
		this.Title = OptionNames.GetTitle(kind);
		this.IsFixed = placement == OptionPlacement.Fixed;
		this.IsOffered = placement == OptionPlacement.Offered;
	}

	/// <summary>Gets the setting.</summary>
	public PrintOptionKinds Kind { get; }

	/// <summary>Gets its name.</summary>
	public string Title { get; }

	/// <summary>Gets a value indicating whether it keeps the value the app gave it, and isn't shown.</summary>
	public bool IsFixed { get; }

	/// <summary>Gets or sets a value indicating whether it is shown.</summary>
	[ObservableProperty]
	public partial bool IsOffered { get; set; }

	/// <summary>
	/// Gets or sets a value indicating whether it can be changed now. Another choice may rule it out, as a booklet does
	/// the sides; its own choice is then kept, but not used.
	/// </summary>
	[ObservableProperty]
	public partial bool IsEnabled { get; set; } = true;

	/// <summary>Gets a value indicating whether it is set to anything but the printer's default, and used.</summary>
	public abstract bool IsSet { get; }

	/// <summary>Gets a value indicating whether what is chosen goes into the job.</summary>
	protected bool IsUsed
	{
		get
		{
			return this.IsFixed || this.IsEnabled;
		}
	}

	/// <summary>
	/// Finds what is wrong with the value, for a setting that is shown and can be changed.
	/// </summary>
	/// <returns>What is wrong, in words for the user, or <see langword="null"/>.</returns>
	public virtual string? FindProblem()
	{
		return null;
	}
}
