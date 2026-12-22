using CommunityToolkit.Mvvm.ComponentModel;
using Latiprimere.Documents.Designer.Editing;
using Latiprimere.Documents.Designer.Resources;

namespace Latiprimere.Documents.Designer.ViewModels;

/// <summary>
/// One side of a margin, a padding or a border, or all of them, in a number box of its own.
/// </summary>
internal sealed partial class EdgeSideViewModel : ObservableObject, INumberBox
{
	/// <summary>The property's editor, which makes the change.</summary>
	private readonly EdgesPropertyEditorViewModel owner;

	/// <summary>What a side may be.</summary>
	private readonly NumberInput input;

	/// <summary>Whether the document's value is being shown, rather than one typed.</summary>
	private bool isShowing;

	/// <summary>
	/// Initialises a new instance of the <see cref="EdgeSideViewModel"/> class.
	/// </summary>
	/// <param name="owner">The property's editor.</param>
	/// <param name="name">The side's name.</param>
	/// <param name="input">What a side may be.</param>
	public EdgeSideViewModel(EdgesPropertyEditorViewModel owner, string name, NumberInput input)
	{
		ArgumentNullException.ThrowIfNull(owner);
		ArgumentNullException.ThrowIfNull(input);

		this.owner = owner;
		this.input = input;
		this.Name = name;
		this.isShowing = true;
		this.Text = string.Empty;
		this.isShowing = false;
	}

	/// <summary>Gets the side's name, such as "Left".</summary>
	public string Name { get; }

	/// <inheritdoc/>
	[ObservableProperty]
	public partial string Text { get; set; }

	/// <summary>Gets why what's typed isn't allowed, or <see langword="null"/>.</summary>
	[ObservableProperty]
	[NotifyPropertyChangedFor(nameof(HasError))]
	public partial string? Error { get; private set; }

	/// <inheritdoc/>
	public bool HasError
	{
		get
		{
			return this.Error is not null;
		}
	}

	/// <summary>Gets the text the document has.</summary>
	public string Shown { get; private set; } = string.Empty;

	/// <inheritdoc/>
	public string? Unit
	{
		get
		{
			return this.input.Unit;
		}
	}

	/// <inheritdoc/>
	public string AccessibleName
	{
		get
		{
			return DesignerStrings.FormatSideOf(this.owner.Name, this.Name);
		}
	}

	/// <inheritdoc/>
	public string? Help
	{
		get
		{
			return this.owner.SideHelp;
		}
	}

	/// <inheritdoc/>
	public bool IsMultiline
	{
		get
		{
			return false;
		}
	}

	/// <inheritdoc/>
	public bool CanRevert
	{
		get
		{
			return this.HasError || this.Text != this.Shown;
		}
	}

	/// <summary>
	/// Shows the side as the document has it.
	/// </summary>
	/// <param name="text">Its length, or empty for none.</param>
	public void Show(string text)
	{
		this.isShowing = true;
		this.Shown = text;
		this.Text = text;
		this.Error = null;
		this.isShowing = false;
	}

	/// <inheritdoc/>
	public void Commit()
	{
		if (this.Text == this.Shown || this.HasError)
		{
			return;
		}

		this.Refused(this.owner.CommitSide(this));
	}

	/// <inheritdoc/>
	public void Revert()
	{
		this.Show(this.Shown);
		this.owner.SideChecked();
	}

	/// <inheritdoc/>
	public void Step(bool up, bool fine)
	{
		if (this.input.Stepped(this.Text, up, fine) is not string next)
		{
			return;
		}

		this.Text = next;

		if (!this.HasError && this.owner.CommitSide(this) is string why)
		{
			this.Show(this.Shown);
			this.Refused(why);
		}
	}

	/// <summary>
	/// Records why a change was refused.
	/// </summary>
	/// <param name="why">Why, or <see langword="null"/> if it was made.</param>
	private void Refused(string? why)
	{
		if (why is not null)
		{
			this.Error = why;
			this.owner.SideChecked();
		}
	}

	/// <summary>
	/// Says at once if what's typed isn't allowed.
	/// </summary>
	/// <param name="value">The new text.</param>
	partial void OnTextChanged(string value)
	{
		if (!this.isShowing)
		{
			this.Error = value == this.Shown ? null : this.input.Check(value ?? string.Empty);
			this.owner.SideChecked();
		}
	}
}
