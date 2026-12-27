using CommunityToolkit.Mvvm.ComponentModel;
using Latiprimere.Documents.Designer.Editing;
using Latiprimere.Documents.Designer.Resources;

namespace Latiprimere.Documents.Designer.ViewModels;

/// <summary>
/// One property in the properties panel, with its value as shown and why a change was refused.
/// </summary>
internal abstract partial class PropertyEditorViewModel : ObservableObject
{
	/// <summary>Makes a change to the document, giving why it was refused, or <see langword="null"/> if it was made.</summary>
	private Func<Func<DesignDocument, DesignDocument>, string?> change;

	/// <summary>
	/// Initialises a new instance of the <see cref="PropertyEditorViewModel"/> class.
	/// </summary>
	/// <param name="property">The property.</param>
	/// <param name="change">Makes a change to the document, giving why it was refused, or <see langword="null"/> if
	/// it was made.</param>
	private protected PropertyEditorViewModel(DesignProperty property, Func<Func<DesignDocument, DesignDocument>, string?> change)
	{
		ArgumentNullException.ThrowIfNull(property);
		ArgumentNullException.ThrowIfNull(change);

		this.Property = property;
		this.change = change;
	}

	/// <summary>Gets the property's name.</summary>
	public string Name
	{
		get
		{
			return this.Property.Name;
		}
	}

	/// <summary>Gets how to give its value, or <see langword="null"/>.</summary>
	public string? Hint
	{
		get
		{
			return this.Property.Hint;
		}
	}

	/// <summary>Gets a value indicating whether focus goes on it first when a new element is placed.</summary>
	public bool IsMain
	{
		get
		{
			return this.Property.IsMain;
		}
	}

	/// <summary>Gets a value indicating whether it can't be changed here.</summary>
	public bool IsReadOnly
	{
		get
		{
			return this.Property.IsReadOnly;
		}
	}

	/// <summary>Gets or sets why the last change was refused, or <see langword="null"/>.</summary>
	[ObservableProperty]
	[NotifyPropertyChangedFor(nameof(HasError))]
	public partial string? Error { get; set; }

	/// <summary>Gets a value indicating whether the last change was refused.</summary>
	public bool HasError
	{
		get
		{
			return this.Error is not null;
		}
	}

	/// <summary>Gets a value indicating whether it's shared by several elements that have different values.</summary>
	[ObservableProperty]
	[NotifyPropertyChangedFor(nameof(Placeholder))]
	public partial bool IsMixed { get; private set; }

	/// <summary>Gets what's shown in place of a value: that there are several, or <see langword="null"/>.</summary>
	public virtual string? Placeholder
	{
		get
		{
			return this.IsMixed ? DesignerStrings.SeveralValues : null;
		}
	}

	/// <summary>Gets the property.</summary>
	internal DesignProperty Property { get; private set; }

	/// <summary>Gets or sets a value indicating whether the value is being shown from the document, not changed.</summary>
	private protected bool IsRefreshing { get; set; }

	/// <summary>
	/// Gets whether this editor can go on editing a property in place of its own, as when the panel is shown again for
	/// the same element: the same heading, name and kind of value.
	/// </summary>
	/// <param name="other">The other property.</param>
	/// <returns>Whether it can.</returns>
	public bool CanEdit(DesignProperty other)
	{
		ArgumentNullException.ThrowIfNull(other);

		return other.GetType() == this.Property.GetType()
			&& other.Group == this.Property.Group
			&& other.Name == this.Property.Name
			&& other.IsReadOnly == this.Property.IsReadOnly
			&& PropertyEditorViewModel.InputOf(other) == PropertyEditorViewModel.InputOf(this.Property);
	}

	/// <summary>
	/// Goes on with a property in place of its own, which reads and writes the element where it is now. The editor
	/// stays, so its control keeps the focus, and a key held in it goes on.
	/// </summary>
	/// <param name="property">The property, which <see cref="CanEdit"/> says it can edit.</param>
	/// <param name="changed">Makes a change to the document, giving why it was refused.</param>
	public virtual void EditInstead(DesignProperty property, Func<Func<DesignDocument, DesignDocument>, string?> changed)
	{
		ArgumentNullException.ThrowIfNull(property);
		ArgumentNullException.ThrowIfNull(changed);

		this.Property = property;
		this.change = changed;
		this.OnPropertyChanged(nameof(this.Hint));
	}

	/// <summary>
	/// Shows the value a document has.
	/// </summary>
	/// <param name="document">The document.</param>
	public void Refresh(DesignDocument document)
	{
		ArgumentNullException.ThrowIfNull(document);

		this.IsRefreshing = true;

		try
		{
			this.IsMixed = this.Property.IsMixed(document);
			this.Show(document);
			this.Error = null;
		}
		finally
		{
			this.IsRefreshing = false;
		}
	}

	/// <summary>
	/// Shows the value a document has, while <see cref="IsRefreshing"/> is set.
	/// </summary>
	/// <param name="document">The document.</param>
	private protected abstract void Show(DesignDocument document);

	/// <summary>
	/// Changes the document, and records why if it was refused.
	/// </summary>
	/// <param name="edit">Makes the new document.</param>
	private protected void Change(Func<DesignDocument, DesignDocument> edit)
	{
		this.Error = this.change(edit);
	}

	/// <summary>
	/// Gets the kind of value a property takes, which its editor is made for.
	/// </summary>
	/// <param name="property">The property.</param>
	/// <returns>The kind, or <see langword="null"/> for any text, or a property that isn't typed.</returns>
	private static Type? InputOf(DesignProperty property)
	{
		return (property as TextDesignProperty)?.Input?.GetType();
	}
}
