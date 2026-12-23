using Latiprimere.Documents.Elements;

namespace Latiprimere.Documents;

/// <summary>
/// Adds elements to a panel stacked vertically, one under another, in the order added (ADR 0078, D1 as amended on
/// 2026-12-20, one Panel, with modes).
/// </summary>
public sealed class VerticalStackBuilder : ContainerBuilder
{
	/// <summary>The elements.</summary>
	private readonly List<DocumentElement> children = new List<DocumentElement>();

	/// <summary>The space between them.</summary>
	private readonly Length spacing;

	/// <summary>
	/// Initialises a new instance of the <see cref="VerticalStackBuilder"/> class.
	/// </summary>
	/// <param name="spacing">The space between its elements.</param>
	internal VerticalStackBuilder(Length spacing = default)
	{
		this.spacing = spacing;
	}

	/// <summary>
	/// Gets a value indicating whether nothing was added.
	/// </summary>
	internal bool IsEmpty
	{
		get
		{
			return this.children.Count == 0;
		}
	}

	/// <summary>
	/// Adds empty space, which isn't carried to the next page at a page's end.
	/// </summary>
	/// <param name="height">Its height.</param>
	public void Spacing(Length height)
	{
		this.Spacer(height);
	}

	/// <summary>
	/// Ends the page: what follows starts on the next.
	/// </summary>
	public void PageBreak()
	{
		this.children.Add(new PageBreakElement());
	}

	/// <summary>
	/// Makes the panel.
	/// </summary>
	/// <returns>The panel.</returns>
	internal PanelElement Build()
	{
		return PanelElement.Stacked(this.children, this.spacing);
	}

	/// <inheritdoc/>
	private protected override void Add(DocumentElement element)
	{
		this.children.Add(element);
	}
}
