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

	/// <summary>Gets the property in each element it's shared by, or only itself.</summary>
	private IEnumerable<TextDesignProperty> Parts
	{
		get
		{
			return this.Property.Parts.DefaultIfEmpty(this.Property).Cast<TextDesignProperty>();
		}
	}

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

		return this.StepSide(side, _ => side.Text);
	}

	/// <summary>
	/// Changes a side in each element the property is shared by, from the length it has there.
	/// </summary>
	/// <param name="side">The side, or the one for all.</param>
	/// <param name="change">Gives the new length, from the old, or empty for none.</param>
	/// <returns>Why the change was refused, or <see langword="null"/> if it was made.</returns>
	public string? StepSide(EdgeSideViewModel side, Func<string, string> change)
	{
		ArgumentNullException.ThrowIfNull(side);
		ArgumentNullException.ThrowIfNull(change);

		return this.CommitLengths(lengths => ReferenceEquals(side, this.All)
			? Enumerable.Repeat(change(lengths[0]), lengths.Length).ToArray()
			: lengths.Select((length, index) => ReferenceEquals(side, this.Sides[index]) ? change(length) : length).ToArray());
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

		string[][] each = this.Parts.Select(part => EdgesPropertyEditorViewModel.Lengths(part.Read(document))).ToArray();

		for (int index = 0; index < this.Sides.Count; index++)
		{
			EdgesPropertyEditorViewModel.ShowSide(this.Sides[index], each.Select(lengths => lengths[index]));
		}

		EdgesPropertyEditorViewModel.ShowSide(this.All, each.Select(lengths => lengths[0]));

		// Sides that differ need their own boxes; the same ones have one, unless they were given their own to change
		this.IsSame = each.All(lengths => lengths.All(length => length == lengths[0])) && (!this.hasShown || this.IsSame);
		this.hasShown = true;
	}

	/// <summary>
	/// Shows the length a side has, or that there are several.
	/// </summary>
	/// <param name="side">The side.</param>
	/// <param name="lengths">Its length in each element.</param>
	private static void ShowSide(EdgeSideViewModel side, IEnumerable<string> lengths)
	{
		string[] different = lengths.Distinct().ToArray();
		side.Show(different.Length == 1 ? different[0] : string.Empty, different.Length > 1);
	}

	/// <summary>
	/// Reads the property's text as its sides' lengths.
	/// </summary>
	/// <param name="text">The text.</param>
	/// <returns>The lengths, left, top, right and bottom; all empty for none.</returns>
	private static string[] Lengths(string text)
	{
		if (string.IsNullOrWhiteSpace(text))
		{
			return [string.Empty, string.Empty, string.Empty, string.Empty];
		}

		Edges edges = PropertyValues.ParseEdges(text);

		return new[] { edges.Left, edges.Top, edges.Right, edges.Bottom }.Select(PropertyValues.FormatLength).ToArray();
	}

	/// <summary>
	/// Writes four lengths as the property's text.
	/// </summary>
	/// <param name="lengths">The lengths, left, top, right and bottom; empty for none.</param>
	/// <returns>The text.</returns>
	private string Written(string[] lengths)
	{
		// All cleared takes it away, where it may be; one cleared is 0
		return this.TextProperty.Input!.IsOptional && lengths.All(string.IsNullOrWhiteSpace)
			? string.Empty
			: PropertyValues.FormatEdges(PropertyValues.ParseEdges(string.Join(' ', lengths.Select(length => string.IsNullOrWhiteSpace(length) ? "0" : length.Replace(" ", string.Empty, StringComparison.Ordinal)))));
	}

	/// <summary>
	/// Changes the lengths in each element the property is shared by.
	/// </summary>
	/// <param name="change">Gives the four new lengths, from the four it has.</param>
	/// <returns>Why the change was refused, or <see langword="null"/> if it was made.</returns>
	private string? CommitLengths(Func<string[], string[]> change)
	{
		this.Change(document => this.Parts.Aggregate(document, (changed, part) =>
		{
			string now = part.Read(changed);
			string text = this.Written(change(EdgesPropertyEditorViewModel.Lengths(now)));

			// The same length may be written another way, such as 1 cm for 10
			return text == now ? changed : part.Write(changed, text);
		}));

		return this.Error;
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

		// Each element's as its own left one
		if (value && this.CommitLengths(lengths => [lengths[0], lengths[0], lengths[0], lengths[0]]) is string why)
		{
			this.Error = why;
			this.IsSame = false;
		}
	}
}
