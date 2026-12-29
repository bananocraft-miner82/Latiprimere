using CommunityToolkit.Mvvm.ComponentModel;

namespace Latiprimere.Dialogs.Avalonia.Choices;

/// <summary>
/// A setting that is on or off, such as a booklet.
/// </summary>
internal sealed partial class FlagOption : FormOption
{
	/// <summary>
	/// Initialises a new instance of the <see cref="FlagOption"/> class.
	/// </summary>
	/// <param name="kind">The setting.</param>
	/// <param name="placement">What becomes of it on this printer.</param>
	/// <param name="isTicked">Whether it starts on.</param>
	public FlagOption(PrintOptionKinds kind, OptionPlacement placement, bool isTicked)
		: base(kind, placement)
	{
		this.IsTicked = isTicked;
	}

	/// <summary>Gets or sets a value indicating whether it is ticked.</summary>
	[ObservableProperty]
	public partial bool IsTicked { get; set; }

	/// <inheritdoc/>
	public override bool IsSet
	{
		get
		{
			return this.IsTicked && this.IsUsed;
		}
	}
}
