using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Latiprimere.Demo.ViewModels.Options;

/// <summary>
/// One row of a list on the Settings page: a fingerprint; a printer's URI and its fingerprint or user name, with a
/// password for this session; or a Windows queue's name and its URI.
/// </summary>
internal sealed partial class RowViewModel : EditableViewModel
{
	private readonly Action<RowViewModel> remove; // Takes the row out of its list

	/// <summary>
	/// Initialises a new instance of the <see cref="RowViewModel"/> class.
	/// </summary>
	/// <param name="edited">Tells the page it was edited.</param>
	/// <param name="remove">Takes the row out of its list.</param>
	public RowViewModel(Action edited, Action<RowViewModel> remove)
		: base(edited)
	{
		ArgumentNullException.ThrowIfNull(remove);

		this.remove = remove;
	}

	/// <summary>Gets or sets the row's first value: the fingerprint, the printer's URI, or the queue's name.</summary>
	[ObservableProperty]
	public partial string First { get; set; } = string.Empty;

	/// <summary>Gets or sets the row's second value: the fingerprint, the user name, or the queue's URI.</summary>
	[ObservableProperty]
	public partial string Second { get; set; } = string.Empty;

	/// <summary>Gets or sets a new password for this session, for a row with a user name; empty to keep the one given.</summary>
	[ObservableProperty]
	public partial string Password { get; set; } = string.Empty;

	/// <summary>Gets or sets a value indicating whether a password was given this session for the row's printer.</summary>
	[ObservableProperty]
	public partial bool PasswordGiven { get; set; }

	/// <inheritdoc/>
	protected override bool IsEdit(string? propertyName)
	{
		return base.IsEdit(propertyName) && propertyName != nameof(this.PasswordGiven);
	}

	/// <summary>
	/// Takes the row out of its list.
	/// </summary>
	[RelayCommand]
	private void Remove()
	{
		this.remove(this);
	}
}
