using CommunityToolkit.Mvvm.ComponentModel;

namespace Latiprimere.Demo.ViewModels.Printing;

/// <summary>
/// A choice ticked or not, as for finishings and vendor options that take several values.
/// </summary>
internal sealed partial class CheckChoiceViewModel : ObservableObject
{
	/// <summary>
	/// Initialises a new instance of the <see cref="CheckChoiceViewModel"/> class, not ticked.
	/// </summary>
	/// <param name="label">What it shows.</param>
	/// <param name="value">What it stands for.</param>
	public CheckChoiceViewModel(string label, object value)
	{
		this.Label = label;
		this.Value = value;
	}

	/// <summary>Gets what it shows.</summary>
	public string Label { get; }

	/// <summary>Gets what it stands for.</summary>
	public object Value { get; }

	/// <summary>Gets or sets a value indicating whether it is ticked.</summary>
	[ObservableProperty]
	public partial bool IsChecked { get; set; }
}
