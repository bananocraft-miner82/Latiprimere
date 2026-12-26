using System.Globalization;
using Latiprimere.Documents.Designer.Resources;
using Latiprimere.Documents.Elements;

namespace Latiprimere.Documents.Designer.Editing;

/// <summary>
/// Every place in a design an element can be put, in the document's order, and the words that say where each is, for
/// placing from the keyboard and for the status line (ADR 0081, D7 as amended on 2026-12-18, and D12). Nothing here
/// needs the UI.
/// </summary>
internal static class DropPlaces
{
	/// <summary>The parts, in the order they're stepped through.</summary>
	private static readonly DesignPart[] Parts = [DesignPart.Header, DesignPart.Content, DesignPart.Footer];

	/// <summary>
	/// Lists the places, in the order they read: a container's first place, then the places inside its first element,
	/// its second place, and so on. A new element goes into columns, rows, layers and placed items; so does a
	/// moved one, never into itself, and not to where it already is, or to another place in its own placed items.
	/// </summary>
	/// <param name="design">The design.</param>
	/// <param name="moving">The elements moved, with their decorations; none for a new one.</param>
	/// <returns>The places: each a container and an index in its list.</returns>
	public static IReadOnlyList<(ElementPath Into, int Index)> All(DesignDocument design, IReadOnlyList<ElementPath> moving)
	{
		ArgumentNullException.ThrowIfNull(design);
		ArgumentNullException.ThrowIfNull(moving);

		List<(ElementPath Into, int Index)> places = new List<(ElementPath Into, int Index)>();

		foreach (DesignPart part in DropPlaces.Parts)
		{
			if (design.Root(part) is DocumentElement root)
			{
				DropPlaces.Walk(root, ElementPath.Root(part), moving, places);
			}
		}

		return places;
	}

	/// <summary>
	/// Finds where among the places a placing should start: where inserting would put a new element, or the first place
	/// after the one a moved element is in.
	/// </summary>
	/// <param name="design">The design.</param>
	/// <param name="places">The places, from <see cref="All"/>.</param>
	/// <param name="chosen">What's chosen, or the element moved.</param>
	/// <param name="moving">Whether the chosen element is the one moved.</param>
	/// <returns>The index in <paramref name="places"/>, 0 when there's nothing better.</returns>
	public static int Start(DesignDocument design, IReadOnlyList<(ElementPath Into, int Index)> places, ElementPath? chosen, bool moving)
	{
		ArgumentNullException.ThrowIfNull(design);
		ArgumentNullException.ThrowIfNull(places);

		if (chosen is null || places.Count == 0)
		{
			return 0;
		}

		// The element's place is its decorations' place, in the list that holds them
		ElementPath run = EditCommands.Wrapped(design, chosen);

		if (moving)
		{
			// The places that would leave it where it is aren't listed: start at the first one that comes after it
			IReadOnlyList<(ElementPath Into, int Index)> every = DropPlaces.All(design, []);
			int after = run.IsRoot ? 0 : Panels.HoldsPlaced(design, run) ? ElementTree.Children(design.Get(run.Parent())).Count : run.Indexes[^1] + 1;
			int own = run.IsRoot ? -1 : DropPlaces.IndexOf(every, run.Parent(), after);

			for (int index = own + 1; own >= 0 && index < every.Count; index++)
			{
				int found = DropPlaces.IndexOf(places, every[index].Into, every[index].Index);

				if (found >= 0)
				{
					return found;
				}
			}

			return places.Count - 1;
		}

		DocumentElement element = design.Get(chosen);
		int at = EditCommands.IsList(element)
			? DropPlaces.IndexOf(places, chosen, ElementTree.Children(element).Count)
			: run.IsRoot ? -1
			: design.Get(run.Parent()) is TableElement ? DropPlaces.IndexOf(places, run.Parent(), run.Indexes[^1])
			: DropPlaces.IndexOf(places, run.Parent(), run.Indexes[^1] + 1);

		return Math.Max(0, at);
	}

	/// <summary>
	/// Says where a place is, such as "After Text “Total”, in Column in the content".
	/// </summary>
	/// <param name="design">The design.</param>
	/// <param name="into">The container.</param>
	/// <param name="index">Where in its list.</param>
	/// <param name="atPoint">Whether a new element goes where it was dropped, in placed items, rather than at their
	/// top left.</param>
	/// <returns>The words.</returns>
	public static string Describe(DesignDocument design, ElementPath into, int index, bool atPoint = false)
	{
		ArgumentNullException.ThrowIfNull(design);
		ArgumentNullException.ThrowIfNull(into);

		DocumentElement container = design.Get(into);
		IReadOnlyList<DocumentElement> children = ElementTree.Children(container);
		string where = DropPlaces.Where(design, into, container);

		return container switch
		{
			TableElement when EditCommands.IsEmptyText(children[index]) => DesignerStrings.FormatDropInCell(DropPlaces.CellName((TableElement)container, index), where),
			TableElement                       => DesignerStrings.FormatDropInCellBelow(DropPlaces.Label(children[index]), DropPlaces.CellName((TableElement)container, index), where),
			_ when Panels.IsPlaced(container)  => string.Format(CultureInfo.CurrentCulture, atPoint ? DesignerStrings.DropAtPoint : DesignerStrings.DropAtTopLeft, where),
			_ when children.Count == 0         => DesignerStrings.FormatDropIntoEmpty(where),
			_ when index < children.Count      => DesignerStrings.FormatDropBefore(DropPlaces.Label(children[index]), where),
			_                                  => DesignerStrings.FormatDropAfter(DropPlaces.Label(children[^1]), where),
		};
	}

	/// <summary>
	/// Names a table's cell by its row and its number in it, as the outline does.
	/// </summary>
	/// <param name="table">The table.</param>
	/// <param name="index">The cell's number among the table's children.</param>
	/// <returns>The words, such as "cell 2 of Row 1".</returns>
	public static string CellName(TableElement table, int index)
	{
		TableCellLocation location = ElementTree.Locate(table, index);

		return DesignerStrings.FormatDropCell(location.Cell + 1, ElementDisplay.RowName(location.Section, location.Row));
	}

	/// <summary>
	/// Says where an element goes against another that isn't in a list, as the outline's drop does: the two are put in
	/// a column.
	/// </summary>
	/// <param name="design">The design.</param>
	/// <param name="at">The other element.</param>
	/// <param name="after">Whether it goes after it, rather than before.</param>
	/// <returns>The words.</returns>
	public static string DescribeWrap(DesignDocument design, ElementPath at, bool after)
	{
		ArgumentNullException.ThrowIfNull(design);
		ArgumentNullException.ThrowIfNull(at);

		string label = DropPlaces.Label(design.Get(at));

		return after ? DesignerStrings.FormatDropWrapAfter(label) : DesignerStrings.FormatDropWrapBefore(label);
	}

	/// <summary>
	/// Gets the words for a part, as it reads within a sentence, such as "the header".
	/// </summary>
	/// <param name="part">The part.</param>
	/// <returns>The words.</returns>
	public static string PartName(DesignPart part)
	{
		return part switch
		{
			DesignPart.Header => DesignerStrings.DropPartHeader,
			DesignPart.Footer => DesignerStrings.DropPartFooter,
			_                 => DesignerStrings.DropPartContent,
		};
	}

	/// <summary>
	/// Gets an element's kind, and for text, a barcode or an image what it shows, such as "Text “Total”".
	/// </summary>
	/// <param name="element">The element.</param>
	/// <returns>The words.</returns>
	public static string Label(DocumentElement element)
	{
		ArgumentNullException.ThrowIfNull(element);

		// An element is named for itself, never for the decorations around it
		while (element is DecorationElement decoration)
		{
			element = decoration.Content;
		}

		string name = ElementDisplay.Name(element);
		string summary = element is TextElement or BarcodeElement or ImageElement ? ElementDisplay.Summary(element) : string.Empty;

		return summary.Length == 0 ? name : DesignerStrings.FormatDropLabel(name, summary);
	}

	/// <summary>
	/// Gets a value indicating whether moving elements to a place would leave them where they are: beside one of them,
	/// when they're all next to each other there.
	/// </summary>
	/// <param name="moving">The elements moved, with their decorations.</param>
	/// <param name="into">The container of the place.</param>
	/// <param name="index">Where in its list.</param>
	/// <returns>Whether they're there already.</returns>
	public static bool IsOwn(IReadOnlyList<ElementPath> moving, ElementPath into, int index)
	{
		ArgumentNullException.ThrowIfNull(moving);
		ArgumentNullException.ThrowIfNull(into);

		if (moving.Count == 0 || moving.Any(path => path.IsRoot || !path.Parent().Equals(into)))
		{
			return false;
		}

		int first = moving.Min(path => path.Indexes[^1]);
		int last = moving.Max(path => path.Indexes[^1]);

		return last - first == moving.Count - 1 && index >= first && index <= last + 1;
	}

	/// <summary>
	/// Lists an element's places, and its elements', in order.
	/// </summary>
	/// <param name="element">The element.</param>
	/// <param name="path">Its path.</param>
	/// <param name="moving">The elements moved, whose own places aren't listed.</param>
	/// <param name="places">The list to add to.</param>
	private static void Walk(DocumentElement element, ElementPath path, IReadOnlyList<ElementPath> moving, List<(ElementPath Into, int Index)> places)
	{
		if (moving.Any(moved => EditCommands.IsWithin(path, moved)))
		{
			return;
		}

		IReadOnlyList<DocumentElement> children = ElementTree.Children(element);
		bool takes = EditCommands.IsList(element) && !(Panels.IsPlaced(element) && moving.Any(moved => !moved.IsRoot && moved.Parent().Equals(path)));

		for (int index = 0; index <= children.Count; index++)
		{
			bool own = DropPlaces.IsOwn(moving, path, index);

			// A panel placing its items takes an element in one place: at its top left
			bool once = Panels.IsPlaced(element) && index < children.Count;

			if (takes && !own && !once)
			{
				places.Add((path, index));
			}

			// A table's cell takes one, unless what's in it is a panel, which has places of its own
			if (element is TableElement && index < children.Count && children[index] is not PanelElement && !moving.Contains(path.Child(index)))
			{
				places.Add((path, index));
			}

			if (index < children.Count)
			{
				DropPlaces.Walk(children[index], path.Child(index), moving, places);
			}
		}
	}

	/// <summary>
	/// Says which container a place is in, such as "a panel stacked horizontally in the content", or the part alone for
	/// the panel at its top.
	/// </summary>
	/// <param name="design">The design.</param>
	/// <param name="into">The container's path.</param>
	/// <param name="container">The container.</param>
	/// <returns>The words.</returns>
	private static string Where(DesignDocument design, ElementPath into, DocumentElement container)
	{
		string part = DropPlaces.PartName(into.Part);

		return container is not PanelElement panel ? DesignerStrings.FormatDropIn(ElementDisplay.Name(container), part)
			: EditCommands.Wrapped(design, into).IsRoot ? part
			: DesignerStrings.FormatDropIn(
				panel.Mode switch
				{
					PanelMode.StackHorizontally => DesignerStrings.DropPanelHorizontal,
					PanelMode.Absolute          => DesignerStrings.DropPanelAbsolute,
					PanelMode.FlowHorizontally  => DesignerStrings.DropPanelFlowHorizontal,
					PanelMode.FlowVertically    => DesignerStrings.DropPanelFlowVertical,
					_                           => DesignerStrings.DropPanelVertical,
				},
				part);
	}

	/// <summary>
	/// Finds a place in a list of them.
	/// </summary>
	/// <param name="places">The places.</param>
	/// <param name="into">The container.</param>
	/// <param name="index">Where in its list.</param>
	/// <returns>Its index, or -1.</returns>
	private static int IndexOf(IReadOnlyList<(ElementPath Into, int Index)> places, ElementPath into, int index)
	{
		for (int found = 0; found < places.Count; found++)
		{
			if (places[found].Index == index && places[found].Into.Equals(into))
			{
				return found;
			}
		}

		return -1;
	}
}
