using CommunityToolkit.Mvvm.ComponentModel;

namespace Latiprimere.Dialogs.Avalonia.Choices;

/// <summary>
/// One of several choices that can be ticked together, such as a staple.
/// </summary>
internal sealed partial class TickChoice : ObservableObject
{
	/// <summary>
	/// Initialises a new instance of the <see cref="TickChoice"/> class.
	/// </summary>
	/// <param name="label">What the user sees.</param>
	/// <param name="value">The value it stands for.</param>
	/// <param name="isTicked">Whether it starts ticked.</param>
	public TickChoice(string label, object value, bool isTicked)
	{
		this.Label = label;
		this.Value = value;
		this.IsTicked = isTicked;
	}

	/// <summary>Gets what the user sees.</summary>
	public string Label { get; }

	/// <summary>Gets the value it stands for.</summary>
	public object Value { get; }

	/// <summary>Gets or sets a value indicating whether it is ticked.</summary>
	[ObservableProperty]
	public partial bool IsTicked { get; set; }
}
