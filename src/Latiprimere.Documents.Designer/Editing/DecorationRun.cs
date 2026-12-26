namespace Latiprimere.Documents.Designer.Editing;

/// <summary>
/// The unbroken run of decorations around an element, read as its properties (ADR 0081, D7 as amended on 2026-12-20,
/// decorations as properties).
/// </summary>
/// <param name="Element">The element, which is never a decoration.</param>
/// <param name="Outermost">The outermost decoration, or the element when there's none: what's moved, copied and
/// deleted with it.</param>
/// <param name="Paths">The decorations, outermost first.</param>
/// <param name="Slots">The decoration in each slot that has one.</param>
/// <param name="InOrder">Whether the run is in the designer's order, one of each kind, padding as a margin and a
/// padding; when not, each slot has the decoration of its kind nearest the element, and others aren't shown.</param>
internal sealed record DecorationRun(ElementPath Element, ElementPath Outermost, IReadOnlyList<ElementPath> Paths, IReadOnlyDictionary<DecorationSlot, ElementPath> Slots, bool InOrder)
{
	/// <summary>
	/// Gets the decoration in a slot.
	/// </summary>
	/// <param name="slot">The slot.</param>
	/// <returns>Its path, or <see langword="null"/> when the slot is empty.</returns>
	public ElementPath? this[DecorationSlot slot]
	{
		get
		{
			return this.Slots.TryGetValue(slot, out ElementPath? path) ? path : null;
		}
	}
}
