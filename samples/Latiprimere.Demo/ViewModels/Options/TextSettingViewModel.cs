using CommunityToolkit.Mvvm.ComponentModel;

namespace Latiprimere.Demo.ViewModels.Options;

/// <summary>
/// A setting typed as text, such as the CUPS server; blank means "not set".
/// </summary>
internal sealed partial class TextSettingViewModel : EditableViewModel
{
	/// <summary>
	/// Initialises a new instance of the <see cref="TextSettingViewModel"/> class.
	/// </summary>
	/// <param name="field">The field it is, as the settings' checks name it.</param>
	/// <param name="edited">Tells the page it was edited.</param>
	public TextSettingViewModel(string field, Action edited)
		: base(edited)
	{
		this.Field = field;
	}

	/// <summary>Gets the field it is, as the settings' checks name it.</summary>
	public string Field { get; }

	/// <summary>Gets or sets what was typed.</summary>
	[ObservableProperty]
	public partial string Text { get; set; } = string.Empty;

	/// <summary>Gets what was typed, trimmed, or null when blank.</summary>
	public string? Value
	{
		get
		{
			return string.IsNullOrWhiteSpace(this.Text) ? null : this.Text.Trim();
		}
	}

	/// <summary>
	/// Shows a saved value.
	/// </summary>
	/// <param name="value">The value, or null.</param>
	public void Load(string? value)
	{
		this.Text = value ?? string.Empty;
	}
}
