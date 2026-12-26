using Latiprimere.Documents.Designer.Resources;
using Latiprimere.Documents.Elements;

namespace Latiprimere.Documents.Designer.Editing;

/// <summary>
/// Edits of several elements at once, each one edit of the document (ADR 0081 as amended on 2026-12-26). The elements
/// are never inside each other, so nothing is moved, copied or deleted twice.
/// </summary>
/// <remarks>
/// An edit of one element moves the paths of others, so between edits each is found by its object. They're made new
/// objects first, as a document made in code can use one object in several places.
/// </remarks>
internal static class ManyElements
{
	/// <summary>
	/// Puts elements in the order they're in the document, each once, leaving out those inside another of them.
	/// </summary>
	/// <param name="paths">The elements.</param>
	/// <returns>Those left, in order.</returns>
	public static IReadOnlyList<ElementPath> Independent(IEnumerable<ElementPath> paths)
	{
		ArgumentNullException.ThrowIfNull(paths);

		List<ElementPath> all = paths.Distinct().ToList();
		List<ElementPath> left = all.Where(path => !all.Any(other => !other.Equals(path) && EditCommands.IsWithin(path, other))).ToList();
		left.Sort(ManyElements.Compare);

		return left;
	}

	/// <summary>
	/// Deletes elements, as <see cref="EditCommands.Delete"/> does each.
	/// </summary>
	/// <param name="document">The document.</param>
	/// <param name="paths">The elements, in order.</param>
	/// <returns>The document without them; what's nearest the first of them is chosen.</returns>
	public static EditResult Delete(DesignDocument document, IReadOnlyList<ElementPath> paths)
	{
		ArgumentNullException.ThrowIfNull(document);
		ArgumentNullException.ThrowIfNull(paths);

		EditResult result = new EditResult(document, OutlineTarget.Document);

		// From the last back, so the paths of those still to go don't change
		for (int index = paths.Count - 1; index >= 0; index--)
		{
			result = EditCommands.Delete(result.Document, paths[index]);
		}

		return result;
	}

	/// <summary>
	/// Puts copies of elements after them: those in one panel after the last of them there, in the same order.
	/// </summary>
	/// <param name="document">The document.</param>
	/// <param name="paths">The elements, in order.</param>
	/// <param name="shift">How far right and down of theirs the places of placed copies are.</param>
	/// <returns>The document with the copies, chosen.</returns>
	public static EditResult Duplicate(DesignDocument document, IReadOnlyList<ElementPath> paths, Length shift)
	{
		ArgumentNullException.ThrowIfNull(document);
		ArgumentNullException.ThrowIfNull(paths);

		List<DocumentElement> made = new List<DocumentElement>();
		(document, IReadOnlyList<Unit> units) = ManyElements.Units(document, paths);

		foreach (IGrouping<ElementPath?, Unit> group in units.GroupBy(unit => unit.Panel))
		{
			DocumentElement last = group.Last().Element;

			foreach (Unit unit in group)
			{
				// What's alone in a cell or a part is stacked with its copy, and has no place in a panel
				int? after = group.Key is null ? null : ManyElements.Find(document, last).Indexes[^1];
				EditResult result = EditCommands.Duplicate(document, ManyElements.Find(document, unit.Element), after, shift);
				document = result.Document;
				last = ManyElements.UnitAt(document, result.Selection);
				made.Add(last);
			}
		}

		return ManyElements.Chosen(document, made, made.Count - 1);
	}

	/// <summary>
	/// Moves elements one place up or down in their panels. Those next to each other move together, and stop together
	/// at the panel's first or last place.
	/// </summary>
	/// <param name="document">The document.</param>
	/// <param name="paths">The elements, in order.</param>
	/// <param name="primary">The one chosen last, which stays so.</param>
	/// <param name="down">Whether they move down, rather than up.</param>
	/// <returns>The document with them moved, still chosen; the same document when none can move.</returns>
	/// <exception cref="InvalidOperationException">One isn't in a panel.</exception>
	public static EditResult MoveBy(DesignDocument document, IReadOnlyList<ElementPath> paths, ElementPath primary, bool down)
	{
		ArgumentNullException.ThrowIfNull(document);
		ArgumentNullException.ThrowIfNull(paths);
		ArgumentNullException.ThrowIfNull(primary);

		(DesignDocument changed, IReadOnlyList<Unit> units) = ManyElements.Units(document, paths);
		DocumentElement[] elements = units.Select(unit => unit.Element).ToArray();
		bool moved = false;

		if (units.Any(unit => unit.Panel is null))
		{
			throw new InvalidOperationException(DesignerStrings.EditNotInAList);
		}

		foreach (IGrouping<ElementPath?, int> group in Enumerable.Range(0, units.Count).GroupBy(index => units[index].Panel))
		{
			int end = down ? ElementTree.Children(document.Get(group.Key!)).Count - 1 : 0;

			foreach (int index in down ? group.Reverse() : group)
			{
				ElementPath at = ManyElements.Find(changed, elements[index]);

				if (at.Indexes[^1] != end)
				{
					EditResult result = EditCommands.MoveBy(changed, at, down ? 1 : -1);
					changed = result.Document;
					elements[index] = ManyElements.UnitAt(changed, result.Selection);
					moved = true;
				}

				// The next one stops beside this one
				end = ManyElements.Find(changed, elements[index]).Indexes[^1] + (down ? -1 : 1);
			}
		}

		return moved ? ManyElements.Chosen(changed, elements, ManyElements.IndexOf(paths, primary)) : ManyElements.Unchanged(document, paths, primary);
	}

	/// <summary>
	/// Moves or copies elements to one place, one after the other in the order they're in the document.
	/// </summary>
	/// <param name="document">The document.</param>
	/// <param name="paths">The elements, in order.</param>
	/// <param name="primary">The one chosen last, which stays so.</param>
	/// <param name="into">The panel, or the table whose cell they go into.</param>
	/// <param name="index">Where in its list, counted before anything moves, or the cell's number.</param>
	/// <param name="copy">Whether they're copied, and the elements themselves stay.</param>
	/// <param name="room">How wide the place is, or <see langword="null"/> where it isn't known: a placed item as wide
	/// as that fills it.</param>
	/// <returns>The document with them there, chosen.</returns>
	/// <exception cref="InvalidOperationException">The place is inside one of them, or takes no elements.</exception>
	public static EditResult MoveTo(DesignDocument document, IReadOnlyList<ElementPath> paths, ElementPath primary, ElementPath into, int index, bool copy, Length? room = null)
	{
		ArgumentNullException.ThrowIfNull(document);
		ArgumentNullException.ThrowIfNull(paths);
		ArgumentNullException.ThrowIfNull(primary);
		ArgumentNullException.ThrowIfNull(into);

		if (paths.Any(path => EditCommands.IsWithin(into, EditCommands.Wrapped(document, path))))
		{
			throw new InvalidOperationException(DesignerStrings.EditMoveIntoItself);
		}

		List<DocumentElement> put = new List<DocumentElement>();
		(document, IReadOnlyList<Unit> units) = ManyElements.Units(document, paths);

		foreach (Unit unit in units)
		{
			if (put.Count > 0)
			{
				(document, into, index) = ManyElements.After(document, put[^1]);
			}

			ElementPath from = ManyElements.Find(document, unit.Element);
			EditResult result = copy ? EditCommands.CopyTo(document, from, into, index, room) : EditCommands.Move(document, from, into, index, room);
			document = result.Document;
			put.Add(ManyElements.UnitAt(document, result.Selection));
		}

		return ManyElements.Chosen(document, put, ManyElements.IndexOf(paths, primary));
	}

	/// <summary>
	/// Moves or copies elements into a panel with absolute positioning, each to a place of its own there. Those in it
	/// already keep their order; the others come together, in the order they're in the document.
	/// </summary>
	/// <param name="document">The document.</param>
	/// <param name="paths">The elements, in order.</param>
	/// <param name="primary">The one chosen last, which stays so.</param>
	/// <param name="into">The panel.</param>
	/// <param name="index">Where in its drawing order, counted before anything moves.</param>
	/// <param name="arrivals">Each one's place and size, or <see langword="null"/> to leave one in the panel as it is.</param>
	/// <param name="copy">Whether they're copied, and the elements themselves stay.</param>
	/// <returns>The document with them there, chosen, and each one's path in the panel, with its decorations.</returns>
	/// <exception cref="InvalidOperationException">The panel is inside one of them, or has no absolute positioning.</exception>
	public static (EditResult Result, IReadOnlyList<ElementPath> Units) PlaceIn(DesignDocument document, IReadOnlyList<ElementPath> paths, ElementPath primary, ElementPath into, int index, IReadOnlyList<Arrival?> arrivals, bool copy)
	{
		ArgumentNullException.ThrowIfNull(document);
		ArgumentNullException.ThrowIfNull(paths);
		ArgumentNullException.ThrowIfNull(primary);
		ArgumentNullException.ThrowIfNull(into);
		ArgumentNullException.ThrowIfNull(arrivals);

		if (paths.Any(path => EditCommands.IsWithin(into, EditCommands.Wrapped(document, path))))
		{
			throw new InvalidOperationException(DesignerStrings.EditMoveIntoItself);
		}

		if (!Panels.IsPlaced(document.Get(into)))
		{
			throw new InvalidOperationException(DesignerStrings.EditNotAList);
		}

		ElementPath panel = into;
		DocumentElement? arrived = null;
		List<DocumentElement> put = new List<DocumentElement>();
		(document, IReadOnlyList<Unit> units) = ManyElements.Units(document, paths);

		for (int at = 0; at < units.Count; at++)
		{
			ElementPath unit = ManyElements.Find(document, units[at].Element);

			if (copy || !panel.Equals(units[at].Panel))
			{
				if (arrived is not null)
				{
					ElementPath before = ManyElements.Find(document, arrived);
					(into, index) = (before.Parent(), before.Indexes[^1] + 1);
				}

				EditResult result = copy ? EditCommands.CopyTo(document, unit, into, index) : EditCommands.Move(document, unit, into, index);
				document = result.Document;
				unit = EditCommands.Wrapped(document, result.Selection.Path!);

				if (arrivals[at] is { WasPlaced: false })
				{
					// The space it was aligned in stays behind, and the size it comes in is the item's
					document = Decorations.Set(document, unit, DecorationSlot.Align, _ => null).Document;
					document = Panels.WithOneSize(document, unit);
				}
			}

			if (arrivals[at] is Arrival arrival)
			{
				document = ManyElements.WithArrival(document, unit, arrival);
			}

			put.Add(document.Get(unit));
			arrived = copy || !panel.Equals(units[at].Panel) ? put[^1] : arrived;
		}

		return (ManyElements.Chosen(document, put, ManyElements.IndexOf(paths, primary)), put.Select(element => ManyElements.Find(document, element)).ToList());
	}

	/// <summary>
	/// Gives an item its place and size.
	/// </summary>
	/// <param name="document">The document.</param>
	/// <param name="unit">The item's element, with its decorations.</param>
	/// <param name="arrival">Its place and size.</param>
	/// <returns>The document.</returns>
	private static DesignDocument WithArrival(DesignDocument document, ElementPath unit, Arrival arrival)
	{
		PanelElement holder = (PanelElement)document.Get(unit.Parent());
		List<PanelItem> items = holder.Items.ToList();
		PanelItem item = items[unit.Indexes[^1]];

		// A size with a least or a most stays the element's, and the item fits it
		bool keepsSize = !arrival.WasPlaced && Decorations.Read(document, unit)[DecorationSlot.Size] is ElementPath size && document.Get(size) is SizeElement { Width: not null };

		items[unit.Indexes[^1]] = item with
		{
			X      = arrival.X,
			Y      = arrival.Y,
			Fill   = false,
			Width  = keepsSize ? ItemWidth.Auto() : arrival.WasPlaced ? arrival.Width : arrival.Width ?? item.Width,
			Height = arrival.WasPlaced ? arrival.Height : arrival.Height ?? item.Height
		};

		return document.With(unit.Parent(), holder with { Items = items });
	}

	/// <summary>
	/// Moves placed items by as much as each other. None goes past its panel's left or top, so they keep their places
	/// among each other there.
	/// </summary>
	/// <param name="document">The document.</param>
	/// <param name="paths">The items' elements, in order.</param>
	/// <param name="primary">The one chosen last, which stays so.</param>
	/// <param name="across">How far right, in millimetres.</param>
	/// <param name="down">How far down.</param>
	/// <returns>The document with them moved, still chosen.</returns>
	/// <exception cref="InvalidOperationException">One isn't placed.</exception>
	public static EditResult Place(DesignDocument document, IReadOnlyList<ElementPath> paths, ElementPath primary, double across, double down)
	{
		ArgumentNullException.ThrowIfNull(document);
		ArgumentNullException.ThrowIfNull(paths);
		ArgumentNullException.ThrowIfNull(primary);

		List<(double X, double Y)> places = paths.Select(path => ManyElements.PlaceOf(document, path)).ToList();
		across = Math.Max(across, -places.Min(place => place.X));
		down = Math.Max(down, -places.Min(place => place.Y));

		DesignDocument changed = document;

		for (int index = 0; index < paths.Count; index++)
		{
			Length x = Length.FromMillimeters(Math.Round(places[index].X + across, 1));
			Length y = Length.FromMillimeters(Math.Round(places[index].Y + down, 1));
			changed = EditCommands.PlaceItem(changed, paths[index], x, y).Document;
		}

		return ManyElements.Unchanged(changed, paths, primary);
	}

	/// <summary>
	/// Keeps elements to paste, with the places of those that are placed.
	/// </summary>
	/// <param name="document">The document.</param>
	/// <param name="paths">The elements, in order.</param>
	/// <returns>Them, as they are now.</returns>
	public static IReadOnlyList<KeptElement> Keep(DesignDocument document, IReadOnlyList<ElementPath> paths)
	{
		ArgumentNullException.ThrowIfNull(document);
		ArgumentNullException.ThrowIfNull(paths);

		return paths
			.Select(path => EditCommands.Wrapped(document, path))
			.Select(path => new KeptElement(document.Get(path), Panels.HoldsPlaced(document, path) ? ((PanelElement)document.Get(path.Parent())).Items[path.Indexes[^1]] : null))
			.ToList();
	}

	/// <summary>
	/// Puts new copies of kept elements in the document, where inserting puts an element, one after the other. In a
	/// panel with absolute positioning, those that were placed take the places they had, moved a little while
	/// something is there already.
	/// </summary>
	/// <param name="document">The document.</param>
	/// <param name="at">What's chosen, where they go.</param>
	/// <param name="beside">Whether they go after the chosen element, even when it's a panel they could go into.</param>
	/// <param name="kept">The elements.</param>
	/// <param name="shift">How far right and down they move each time their place is taken.</param>
	/// <returns>The document with the copies, chosen.</returns>
	public static EditResult Paste(DesignDocument document, OutlineTarget at, bool beside, IReadOnlyList<KeptElement> kept, Length shift)
	{
		ArgumentNullException.ThrowIfNull(document);
		ArgumentNullException.ThrowIfNull(at);
		ArgumentNullException.ThrowIfNull(kept);

		List<DocumentElement> put = new List<DocumentElement>();
		Length moved = Length.Zero;

		foreach (KeptElement one in kept)
		{
			DocumentElement copy = ElementTree.Copy(one.Element);
			EditResult result = put.Count > 0 ? EditCommands.InsertAt(document, ManyElements.Find(document, put[^1]), DropPosition.After, copy)
				: beside && at.Path is ElementPath chosen ? EditCommands.InsertAt(document, chosen, DropPosition.After, copy)
				: EditCommands.Insert(document, at, copy);

			ElementPath path = EditCommands.Wrapped(result.Document, result.Selection.Path!);
			document = result.Document;

			if (one.Item is PanelItem like && Panels.HoldsPlaced(document, path))
			{
				if (put.Count == 0)
				{
					moved = ManyElements.FreeShift(document, path, like, shift);
				}

				document = EditCommands.PlaceLike(document, path, like, moved).Document;
			}

			put.Add(document.Get(path));
		}

		return ManyElements.Chosen(document, put, put.Count - 1);
	}

	/// <summary>
	/// Puts paths in the order of the document: the header, the content and the footer, and in each as they're read.
	/// </summary>
	/// <param name="one">A path.</param>
	/// <param name="other">Another.</param>
	/// <returns>Less than 0 when the first comes first, and more than 0 when the other does.</returns>
	private static int Compare(ElementPath one, ElementPath other)
	{
		static int part(ElementPath path)
		{
			return path.Part switch
			{
				DesignPart.Header => 0,
				DesignPart.Footer => 2,
				_                 => 1
			};
		}

		return part(one) != part(other) ? part(one).CompareTo(part(other)) : one.Indexes.AsSpan().SequenceCompareTo(other.Indexes.AsSpan());
	}

	/// <summary>
	/// Makes each element, with its decorations, a new object, to be found by.
	/// </summary>
	/// <param name="document">The document.</param>
	/// <param name="paths">The elements, in order.</param>
	/// <returns>The document with them, and each with the panel it's in.</returns>
	private static (DesignDocument Document, IReadOnlyList<Unit> Units) Units(DesignDocument document, IReadOnlyList<ElementPath> paths)
	{
		List<Unit> units = new List<Unit>();

		foreach (ElementPath path in paths)
		{
			ElementPath wrapped = EditCommands.Wrapped(document, path);
			DocumentElement element = document.Get(wrapped) with { };
			document = document.With(wrapped, element);
			units.Add(new Unit(element, !wrapped.IsRoot && EditCommands.IsList(document.Get(wrapped.Parent())) ? wrapped.Parent() : null));
		}

		return (document, units);
	}

	/// <summary>
	/// Finds the place after an element just put somewhere. One alone in a cell is put in a stack first, as a cell
	/// holds one element, and what's next mustn't go inside it.
	/// </summary>
	/// <param name="document">The document.</param>
	/// <param name="element">The element, with its decorations.</param>
	/// <returns>The document, the panel and where in it.</returns>
	private static (DesignDocument Document, ElementPath Into, int Index) After(DesignDocument document, DocumentElement element)
	{
		ElementPath path = ManyElements.Find(document, element);

		return !path.IsRoot && EditCommands.IsList(document.Get(path.Parent()))
			? (document, path.Parent(), path.Indexes[^1] + 1)
			: (document.With(path, PanelElement.Stacked([element])), path, 1);
	}

	/// <summary>
	/// Finds how far placed items must move for the first not to be exactly on another.
	/// </summary>
	/// <param name="document">The document.</param>
	/// <param name="path">The first, just inserted.</param>
	/// <param name="like">The item whose place it takes.</param>
	/// <param name="shift">How far it moves each time.</param>
	/// <returns>How far.</returns>
	private static Length FreeShift(DesignDocument document, ElementPath path, PanelItem like, Length shift)
	{
		PanelElement panel = (PanelElement)document.Get(path.Parent());
		List<PanelItem> others = panel.Items.Where((_, index) => index != path.Indexes[^1]).Where(item => !item.Fill).ToList();
		Length moved = Length.Zero;

		// There can be no more taken places in a row than there are items
		for (int tries = 0; tries < others.Count && others.Any(item => isAt(item, moved)); tries++)
		{
			moved += shift;
		}

		return moved;

		bool isAt(PanelItem item, Length by)
		{
			return Math.Abs(((item.X ?? Length.Zero) - (like.X ?? Length.Zero) - by).Millimeters) < 0.05
				&& Math.Abs(((item.Y ?? Length.Zero) - (like.Y ?? Length.Zero) - by).Millimeters) < 0.05;
		}
	}

	/// <summary>
	/// Gets a placed item's place.
	/// </summary>
	/// <param name="document">The document.</param>
	/// <param name="path">Its element.</param>
	/// <returns>Its distance from the panel's left and top, in millimetres.</returns>
	private static (double X, double Y) PlaceOf(DesignDocument document, ElementPath path)
	{
		ElementPath wrapped = EditCommands.Wrapped(document, path);

		if (!Panels.HoldsPlaced(document, path))
		{
			throw new InvalidOperationException(DesignerStrings.EditNotPlaced);
		}

		PanelItem item = ((PanelElement)document.Get(wrapped.Parent())).Items[wrapped.Indexes[^1]];

		return ((item.X ?? Length.Zero).Millimeters, (item.Y ?? Length.Zero).Millimeters);
	}

	/// <summary>
	/// Gets the element an edit left chosen, with its decorations.
	/// </summary>
	/// <param name="document">The document.</param>
	/// <param name="chosen">What's chosen.</param>
	/// <returns>The element.</returns>
	private static DocumentElement UnitAt(DesignDocument document, OutlineTarget chosen)
	{
		return document.Get(EditCommands.Wrapped(document, chosen.Path!));
	}

	/// <summary>
	/// Finds an element by its object.
	/// </summary>
	/// <param name="document">The document.</param>
	/// <param name="element">The element.</param>
	/// <returns>Where it is.</returns>
	private static ElementPath Find(DesignDocument document, DocumentElement element)
	{
		return document.Find(element) ?? throw new InvalidOperationException("An element put in the document can't be found in it.");
	}

	/// <summary>
	/// Finds the element chosen last among those edited.
	/// </summary>
	/// <param name="paths">The elements.</param>
	/// <param name="primary">The one chosen last.</param>
	/// <returns>Its index, or the last one's.</returns>
	private static int IndexOf(IReadOnlyList<ElementPath> paths, ElementPath primary)
	{
		for (int index = 0; index < paths.Count; index++)
		{
			if (paths[index].Equals(primary))
			{
				return index;
			}
		}

		return paths.Count - 1;
	}

	/// <summary>
	/// Makes the result of an edit that leaves elements chosen.
	/// </summary>
	/// <param name="document">The document.</param>
	/// <param name="units">The elements, with their decorations.</param>
	/// <param name="primary">Which was chosen last.</param>
	/// <returns>The result.</returns>
	private static EditResult Chosen(DesignDocument document, IReadOnlyList<DocumentElement> units, int primary)
	{
		List<ElementPath> paths = units.Select(unit => Decorations.ElementOf(document, ManyElements.Find(document, unit))).ToList();

		return ManyElements.Unchanged(document, paths, paths[primary]);
	}

	/// <summary>
	/// Makes the result of an edit that leaves elements chosen where they were.
	/// </summary>
	/// <param name="document">The document.</param>
	/// <param name="paths">The elements.</param>
	/// <param name="primary">The one chosen last.</param>
	/// <returns>The result.</returns>
	private static EditResult Unchanged(DesignDocument document, IReadOnlyList<ElementPath> paths, ElementPath primary)
	{
		return new EditResult(document, OutlineTarget.Element(primary)) { Others = paths.Where(path => !path.Equals(primary)).ToList() };
	}

	/// <summary>
	/// An element to edit with others.
	/// </summary>
	/// <param name="Element">The element, with its decorations.</param>
	/// <param name="Panel">The panel it was in to start with, or <see langword="null"/> when it was a part's top element
	/// or alone in a cell.</param>
	private sealed record Unit(DocumentElement Element, ElementPath? Panel);
}
