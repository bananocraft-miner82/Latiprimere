using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Latiprimere.Documents.Designer.Editing;

namespace Latiprimere.Documents.Designer.ViewModels;

/// <summary>
/// A property edited as text, changed when the text is committed: on Enter, or when the box loses focus.
/// </summary>
internal sealed partial class TextPropertyEditorViewModel : PropertyEditorViewModel
{
	/// <summary>The text last shown from the document, so committing it unchanged changes nothing.</summary>
	private string shown = string.Empty;

	/// <summary>
	/// Initialises a new instance of the <see cref="TextPropertyEditorViewModel"/> class.
	/// </summary>
	/// <param name="property">The property.</param>
	/// <param name="change">Makes a change to the document, giving why it was refused, or <see langword="null"/> if
	/// it was made.</param>
	public TextPropertyEditorViewModel(TextDesignProperty property, Func<Func<DesignDocument, DesignDocument>, string?> change)
		: base(property, change)
	{
		this.TextProperty = property;
		this.Text = string.Empty;
	}

	/// <summary>Gets a value indicating whether the value may run over several lines.</summary>
	public bool IsMultiline
	{
		get
		{
			return this.TextProperty.IsMultiline;
		}
	}

	/// <summary>Gets or sets the text in the box.</summary>
	[ObservableProperty]
	public partial string Text { get; set; }

	/// <summary>Gets the property.</summary>
	private TextDesignProperty TextProperty { get; }

	/// <inheritdoc/>
	private protected override void Show(DesignDocument document)
	{
		this.shown = this.TextProperty.Read(document);
		this.Text = this.shown;
	}

	/// <summary>
	/// Changes the document to the text in the box, if it differs from what was shown.
	/// </summary>
	[RelayCommand]
	private void Commit()
	{
		if (this.IsReadOnly || this.Text == this.shown)
		{
			return;
		}

		string text = this.Text;
		this.Change(document => this.TextProperty.Write(document, text));
	}
}
