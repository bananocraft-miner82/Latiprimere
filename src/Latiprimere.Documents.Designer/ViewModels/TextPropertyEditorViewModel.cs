using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Latiprimere.Documents.Designer.Editing;

namespace Latiprimere.Documents.Designer.ViewModels;

/// <summary>
/// A property edited as text, committed when it's done rather than at each key, so a half-typed length isn't an error
/// on the pages. What's typed is checked as it's typed, where the property says what it takes.
/// </summary>
internal partial class TextPropertyEditorViewModel : PropertyEditorViewModel, IValueBox
{
	/// <summary>
	/// Initialises a new instance of the <see cref="TextPropertyEditorViewModel"/> class.
	/// </summary>
	/// <param name="property">The property.</param>
	/// <param name="change">Makes a change to the document, giving why it was refused, or <see langword="null"/> if
	/// it was made.</param>
	public TextPropertyEditorViewModel(TextDesignProperty property, Func<Func<DesignDocument, DesignDocument>, string?> change)
		: base(property, change)
	{
		this.Text = string.Empty;
	}

	/// <inheritdoc/>
	public bool IsMultiline
	{
		get
		{
			return this.TextProperty.IsMultiline;
		}
	}

	/// <summary>Gets or sets the text as typed, which may not be committed yet.</summary>
	[ObservableProperty]
	public partial string Text { get; set; }

	/// <summary>Gets how to give the value, with its limits.</summary>
	public string? Help
	{
		get
		{
			string help = string.Join("; ", new[] { this.Hint, this.TextProperty.Input?.Limits }.Where(part => !string.IsNullOrEmpty(part)));

			return help.Length == 0 ? null : help;
		}
	}

	/// <inheritdoc/>
	public bool CanRevert
	{
		get
		{
			return !this.IsReadOnly && (this.HasError || this.Text != this.Shown);
		}
	}

	/// <summary>Gets the property.</summary>
	private protected TextDesignProperty TextProperty
	{
		get
		{
			return (TextDesignProperty)this.Property;
		}
	}

	/// <summary>Gets the text the document has, which nothing needs changing for.</summary>
	private protected string Shown { get; private set; } = string.Empty;

	/// <inheritdoc/>
	[RelayCommand]
	public void Commit()
	{
		if (this.IsReadOnly || this.Text == this.Shown)
		{
			return;
		}

		string text = this.Text;

		if (this.Check(text) is string why)
		{
			this.Error = why;

			return;
		}

		this.Change(document => this.TextProperty.Write(document, text));
	}

	/// <inheritdoc/>
	public virtual void Revert()
	{
		this.Text = this.Shown;
		this.Error = null;
	}

	/// <summary>
	/// Checks what's been typed.
	/// </summary>
	/// <param name="text">The text.</param>
	/// <returns>Why it isn't allowed, or <see langword="null"/> if it is, or isn't known until it's committed.</returns>
	private protected virtual string? Check(string text)
	{
		return this.TextProperty.Input?.Check(text);
	}

	/// <inheritdoc/>
	private protected override void Show(DesignDocument document)
	{
		this.Shown = this.TextProperty.Read(document);
		this.Text = this.Shown;
	}

	/// <summary>
	/// Does what else follows from the text changing, by typing or from the document.
	/// </summary>
	/// <param name="value">The new text.</param>
	private protected virtual void OnTextShown(string value)
	{
	}

	/// <summary>
	/// Says at once if what's typed isn't allowed.
	/// </summary>
	/// <param name="value">The new text.</param>
	partial void OnTextChanged(string value)
	{
		if (!this.IsRefreshing)
		{
			this.Error = value is null || value == this.Shown ? null : this.Check(value);
		}

		this.OnTextShown(value ?? string.Empty);
	}
}
