using CommunityToolkit.Mvvm.ComponentModel;
using Latiprimere.Documents.Designer.Editing;
using Latiprimere.Documents.Designer.Resources;

namespace Latiprimere.Documents.Designer.ViewModels;

/// <summary>
/// A margin, a padding or a border: a number box for each side, or one for all of them.
/// </summary>
internal sealed partial class EdgesPropertyEditorViewModel : TextPropertyEditorViewModel
{
	/// <summary>Whether the document's value has been shown, so a choice of one box or four is kept.</summary>
	private bool hasShown;

	/// <summary>
	/// Initialises a new instance of the <see cref="EdgesPropertyEditorViewModel"/> class.
	/// </summary>
	/// <param name="property">The property, whose <see cref="TextDesignProperty.Input"/> is an
	/// <see cref="EdgesInput"/>.</param>
	/// <param name="change">Makes a change to the document, giving why it was refused.</param>
	public EdgesPropertyEditorViewModel(TextDesignProperty property, Func<Func<DesignDocument, DesignDocument>, string?> change)
		: base(property, change)
	{
		NumberInput side = ((EdgesInput)property.Input!).Side;

		this.All = new EdgeSideViewModel(this, DesignerStrings.SideAll, side);

		this.Sides =
		[
			new EdgeSideViewModel(this, DesignerStrings.SideLeft, side),
			new EdgeSideViewModel(this, DesignerStrings.SideTop, side),
			new EdgeSideViewModel(this, DesignerStrings.SideRight, side),
			new EdgeSideViewModel(this, DesignerStrings.SideBottom, side),
		];
	}

	/// <summary>Gets the box for all the sides, used while they're the same.</summary>
	public EdgeSideViewModel All { get; }

	/// <summary>Gets the sides: left, top, right and bottom.</summary>
	public IReadOnlyList<EdgeSideViewModel> Sides { get; }

	/// <summary>Gets or sets a value indicating whether the sides are kept the same, in one box.</summary>
	[ObservableProperty]
	public partial bool IsSame { get; set; }

	/// <summary>Gets how to give a side, with its limits.</summary>
	public string? SideHelp
	{
		get
		{
			return string.Join("; ", DesignerStrings.HintLength, this.TextProperty.Input!.Limits);
		}
	}

	/// <summary>
	/// Changes the document to a side's new length, the others as the document has them.
	/// </summary>
	/// <param name="side">The side, or the one for all.</param>
	/// <returns>Why the change was refused, or <see langword="null"/> if it was made.</returns>
	public string? CommitSide(EdgeSideViewModel side)
	{
		ArgumentNullException.ThrowIfNull(side);

		string[] lengths = ReferenceEquals(side, this.All)
			? [side.Text, side.Text, side.Text, side.Text]
			: this.Sides.Select(other => ReferenceEquals(other, side) ? other.Text : other.Shown).ToArray();

		return this.CommitLengths(lengths);
	}

	/// <summary>
	/// Shows why a side isn't allowed, under all of them.
	/// </summary>
	public void SideChecked()
	{
		EdgeSideViewModel? refused = this.Sides.Append(this.All).FirstOrDefault(side => side.HasError);

		this.Error = refused is null ? null
			: ReferenceEquals(refused, this.All) ? refused.Error
			: DesignerStrings.FormatSideRefused(refused.Name, refused.Error);
	}

	/// <inheritdoc/>
	private protected override void Show(DesignDocument document)
	{
		base.Show(document);

		if (string.IsNullOrWhiteSpace(this.Shown))
		{
			foreach (EdgeSideViewModel side in this.Sides.Append(this.All))
			{
				side.Show(string.Empty);
			}

			this.IsSame = !this.hasShown || this.IsSame;
			this.hasShown = true;

			return;
		}

		Edges edges = PropertyValues.ParseEdges(this.Shown);
		string[] lengths = new[] { edges.Left, edges.Top, edges.Right, edges.Bottom }.Select(PropertyValues.FormatLength).ToArray();
		bool same = lengths.All(length => length == lengths[0]);

		for (int index = 0; index < lengths.Length; index++)
		{
			this.Sides[index].Show(lengths[index]);
		}

		this.All.Show(lengths[0]);

		// Sides that differ need their own boxes; the same ones have one, unless they were given their own to change
		this.IsSame = same && (!this.hasShown || this.IsSame);
		this.hasShown = true;
	}

	/// <summary>
	/// Changes the document to four lengths.
	/// </summary>
	/// <param name="lengths">The lengths, left, top, right and bottom; empty for none.</param>
	/// <returns>Why the change was refused, or <see langword="null"/> if it was made.</returns>
	private string? CommitLengths(string[] lengths)
	{
		// All cleared takes it away, where it may be; one cleared is 0
		this.Text = this.TextProperty.Input!.IsOptional && lengths.All(string.IsNullOrWhiteSpace)
			? string.Empty
			: PropertyValues.FormatEdges(PropertyValues.ParseEdges(string.Join(' ', lengths.Select(length => string.IsNullOrWhiteSpace(length) ? "0" : length.Replace(" ", string.Empty, StringComparison.Ordinal)))));

		if (this.Text == this.Shown)
		{
			// The same length written another way, such as 1 cm for 10
			this.ShowAgain();

			return null;
		}

		this.Commit();
		string? why = this.Error;

		if (why is not null)
		{
			this.Text = this.Shown;
		}

		return why;
	}

	/// <summary>
	/// Shows each side as the document has it, in place of what's typed.
	/// </summary>
	private void ShowAgain()
	{
		foreach (EdgeSideViewModel side in this.Sides.Append(this.All))
		{
			side.Revert();
		}
	}

	/// <summary>
	/// Makes the sides the same, as the left one, when they're put in one box.
	/// </summary>
	/// <param name="value">Whether they're the same.</param>
	partial void OnIsSameChanged(bool value)
	{
		if (this.IsRefreshing)
		{
			return;
		}

		this.ShowAgain();

		if (value && this.Sides.Any(side => side.Shown != this.Sides[0].Shown))
		{
			string left = this.Sides[0].Shown;

			if (this.CommitLengths([left, left, left, left]) is string why)
			{
				this.Error = why;
				this.IsSame = false;
			}
		}
	}
}
