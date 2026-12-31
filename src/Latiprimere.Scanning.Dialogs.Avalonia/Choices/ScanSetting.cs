using CommunityToolkit.Mvvm.ComponentModel;

namespace Latiprimere.Scanning.Dialogs.Avalonia.Choices;

/// <summary>
/// One setting of a scan, such as the resolution: what the scanner gives to choose from, and what is chosen.
/// </summary>
internal sealed class ScanSetting : ObservableObject
{
	/// <summary>The choice made.</summary>
	private Choice? selected;

	/// <summary>Occurs when the user has chosen another.</summary>
	public event EventHandler? Chosen;

	/// <summary>Gets what there is to choose from.</summary>
	public IReadOnlyList<Choice> Choices { get; private set; } = [];

	/// <summary>
	/// Gets or sets the choice made, or <see langword="null"/> when the scanner doesn't say what there is. A list may set
	/// <see langword="null"/> while its choices are replaced, which changes nothing.
	/// </summary>
	public Choice? Selected
	{
		get
		{
			return this.selected;
		}

		set
		{
			if (value is null || value == this.selected || !this.Choices.Contains(value))
			{
				return;
			}

			this.selected = value;
			this.OnPropertyChanged();
			this.Chosen?.Invoke(this, EventArgs.Empty);
		}
	}

	/// <summary>Gets a value indicating whether there is anything to choose.</summary>
	public bool IsOffered
	{
		get
		{
			return this.Choices.Count > 1;
		}
	}

	/// <summary>
	/// Gives what there is to choose from now.
	/// </summary>
	/// <param name="choices">The choices.</param>
	/// <param name="choice">The one chosen, or <see langword="null"/> without choices.</param>
	public void Show(IReadOnlyList<Choice> choices, Choice? choice)
	{
		ArgumentNullException.ThrowIfNull(choices);

		// The same list stays, as replacing it closes it and takes a screen reader back to its start
		if (!this.Choices.SequenceEqual(choices))
		{
			this.Choices = choices;
			this.OnPropertyChanged(nameof(this.Choices));
			this.OnPropertyChanged(nameof(this.IsOffered));
		}

		this.selected = choice;
		this.OnPropertyChanged(nameof(this.Selected));
	}
}
