using Latiprimere.Documents.Elements;
using Latiprimere.Documents.Resources;

namespace Latiprimere.Documents;

/// <summary>
/// A place for one element: a panel's item, a table's cell, or what a decoration wraps. Add one element, or decorate it
/// further first; for several, add a <see cref="ContainerBuilder.StackVertically"/>.
/// </summary>
public sealed class ElementSlot : ContainerBuilder
{
	/// <summary>Where the element goes.</summary>
	private readonly Action<DocumentElement> place;

	/// <summary>Whether the place holds an element.</summary>
	private bool isUsed;

	/// <summary>
	/// Initialises a new instance of the <see cref="ElementSlot"/> class.
	/// </summary>
	/// <param name="place">Where the element goes.</param>
	internal ElementSlot(Action<DocumentElement> place)
	{
		this.place = place;
	}

	/// <inheritdoc/>
	/// <exception cref="InvalidOperationException">The place already holds an element.</exception>
	private protected override void Add(DocumentElement element)
	{
		if (this.isUsed)
		{
			throw new InvalidOperationException(ExceptionMessages.ElementSlotUsed);
		}

		this.isUsed = true;
		this.place(element);
	}
}
