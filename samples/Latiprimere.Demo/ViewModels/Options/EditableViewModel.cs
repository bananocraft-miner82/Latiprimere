using System.ComponentModel;
using CommunityToolkit.Mvvm.ComponentModel;

namespace Latiprimere.Demo.ViewModels.Options;

/// <summary>
/// Something on the Settings page that can be edited, and refused: it tells the page whenever it is edited, so the page
/// knows whether there is anything to apply, and shows why the library refused it.
/// </summary>
internal abstract partial class EditableViewModel : ObservableObject
{
	/// <summary>
	/// Initialises a new instance of the <see cref="EditableViewModel"/> class.
	/// </summary>
	/// <param name="edited">Tells the page it was edited.</param>
	protected EditableViewModel(Action edited)
	{
		ArgumentNullException.ThrowIfNull(edited);

		this.Edited = edited;
	}

	/// <summary>Gets or sets why it was refused, or null.</summary>
	[ObservableProperty]
	public partial string? Error { get; set; }

	/// <summary>Gets what tells the page something was edited, for the parts it holds.</summary>
	protected Action Edited { get; }

	/// <summary>
	/// Says whether a property that changed is an edit, rather than something shown about it, such as its error.
	/// </summary>
	/// <param name="propertyName">The property.</param>
	/// <returns>Whether it is an edit.</returns>
	protected virtual bool IsEdit(string? propertyName)
	{
		return propertyName != nameof(this.Error);
	}

	/// <inheritdoc/>
	protected override void OnPropertyChanged(PropertyChangedEventArgs e)
	{
		ArgumentNullException.ThrowIfNull(e);

		base.OnPropertyChanged(e);

		if (this.IsEdit(e.PropertyName))
		{
			this.Edited();
		}
	}
}
