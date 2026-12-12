using CommunityToolkit.Mvvm.ComponentModel;
using Latiprimere.Documents.Designer.Editing;

namespace Latiprimere.Documents.Designer.ViewModels;

/// <summary>
/// A property with one of a list of values, changed as soon as one is chosen.
/// </summary>
internal sealed partial class ChoicePropertyEditorViewModel : PropertyEditorViewModel
{
	/// <summary>
	/// Initialises a new instance of the <see cref="ChoicePropertyEditorViewModel"/> class.
	/// </summary>
	/// <param name="property">The property.</param>
	/// <param name="change">Makes a change to the document, giving why it was refused, or <see langword="null"/> if
	/// it was made.</param>
	public ChoicePropertyEditorViewModel(ChoiceDesignProperty property, Func<Func<DesignDocument, DesignDocument>, string?> change)
		: base(property, change)
	{
		this.ChoiceProperty = property;
		this.SelectedIndex = -1;
	}

	/// <summary>Gets the choices.</summary>
	public IReadOnlyList<string> Choices
	{
		get
		{
			return this.ChoiceProperty.Choices;
		}
	}

	/// <summary>Gets or sets the index of the choice made, or -1 for none.</summary>
	[ObservableProperty]
	public partial int SelectedIndex { get; set; }

	/// <summary>Gets the property.</summary>
	private ChoiceDesignProperty ChoiceProperty { get; }

	/// <inheritdoc/>
	private protected override void Show(DesignDocument document)
	{
		this.SelectedIndex = this.ChoiceProperty.Read(document);
	}

	/// <summary>
	/// Changes the document when a choice is made in the panel.
	/// </summary>
	/// <param name="value">The new choice's index.</param>
	partial void OnSelectedIndexChanged(int value)
	{
		if (!this.IsRefreshing && value >= 0)
		{
			this.Change(document => this.ChoiceProperty.Write(document, value));
		}
	}
}
