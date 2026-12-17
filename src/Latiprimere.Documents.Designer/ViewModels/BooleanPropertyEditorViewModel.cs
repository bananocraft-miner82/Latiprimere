using CommunityToolkit.Mvvm.ComponentModel;
using Latiprimere.Documents.Designer.Editing;

namespace Latiprimere.Documents.Designer.ViewModels;

/// <summary>
/// A property that is on or off, changed as soon as it's ticked.
/// </summary>
internal sealed partial class BooleanPropertyEditorViewModel : PropertyEditorViewModel
{
	/// <summary>
	/// Initialises a new instance of the <see cref="BooleanPropertyEditorViewModel"/> class.
	/// </summary>
	/// <param name="property">The property.</param>
	/// <param name="change">Makes a change to the document, giving why it was refused, or <see langword="null"/> if
	/// it was made.</param>
	public BooleanPropertyEditorViewModel(BooleanDesignProperty property, Func<Func<DesignDocument, DesignDocument>, string?> change)
		: base(property, change)
	{
		this.BooleanProperty = property;
	}

	/// <summary>Gets or sets the value.</summary>
	[ObservableProperty]
	public partial bool Value { get; set; }

	/// <summary>Gets the property.</summary>
	private BooleanDesignProperty BooleanProperty { get; }

	/// <inheritdoc/>
	private protected override void Show(DesignDocument document)
	{
		this.Value = this.BooleanProperty.Read(document);
	}

	/// <summary>
	/// Changes the document when the value is changed in the panel.
	/// </summary>
	/// <param name="value">The new value.</param>
	partial void OnValueChanged(bool value)
	{
		if (!this.IsRefreshing)
		{
			this.Change(document => this.BooleanProperty.Write(document, value));
		}
	}
}
