using Latiprimere.Documents.Designer.Editing;
using Latiprimere.Documents.Designer.Resources;
using Latiprimere.Documents.Elements;

namespace Latiprimere.Documents.Designer.Canvas;

/// <summary>
/// Finds where a drop on the canvas would put an element in the tree (ADR 0081, D7 as amended on 2026-12-18): before
/// or after an element of a stacked or a flowing panel, or into an empty one, with the line to draw. Only places the
/// layout keeps are offered, so nothing is dropped where the flow would put it back. Over a panel with absolute
/// positioning it goes where it's dropped (ADR 0081 as amended on 2026-12-26, step 4).
/// </summary>
/// <remarks>
/// The point is first taken to be in the innermost column or row there. Near the edge of that column or row, along
/// the one that holds it, the drop goes beside it in the one that holds it instead, and so on outwards, so a row's
/// top edge puts the element above the row, and its middle beside the row's items.
/// </remarks>
internal static class DropFinder
{
	/// <summary>The most of an element's size, along its list, that counts as its edge.</summary>
	private const double EdgeShare = 0.25;

	/// <summary>
	/// How far below a panel that's only as tall as its items one of them can be dragged and stay in it, in points, so
	/// the panel can be made taller: 20 mm.
	/// </summary>
	private static readonly double RoomBelow = Length.FromMillimeters(20).Points;

	/// <summary>
	/// Finds where a new element dropped at a point on a page would go: as <see cref="Find"/> does, except that over
	/// placed items, or one of their items, it goes into them where it's dropped, and over layers on top of them,
	/// unless the point is near their edge, where it goes beside them.
	/// </summary>
	/// <param name="design">The design the pages were laid out from.</param>
	/// <param name="pages">The pages.</param>
	/// <param name="pageIndex">The page the point is on, from 0.</param>
	/// <param name="x">The point's distance from the page's left, in points.</param>
	/// <param name="y">Its distance from the top.</param>
	/// <param name="edge">How near an element's edge counts as beside it, in points.</param>
	/// <returns>Where it would go, or <see langword="null"/> where it can't go.</returns>
	public static CanvasDropTarget? FindNew(DesignDocument design, IReadOnlyList<CanvasPage> pages, int pageIndex, double x, double y, double edge)
	{
		ArgumentNullException.ThrowIfNull(design);
		ArgumentNullException.ThrowIfNull(pages);

		if (pageIndex < 0 || pageIndex >= pages.Count || DropFinder.DeepestAt(pages[pageIndex], x, y) is not ElementPath deepest)
		{
			return null;
		}

		return DropFinder.InPlaced(design, pages[pageIndex], pageIndex, deepest, x, y, [], edge)
			?? DropFinder.Find(design, pages, pageIndex, x, y, [], copying: false, edge);
	}

	/// <summary>
	/// Finds where elements dragged to a point on a page would go: into a panel with absolute positioning there, where
	/// they're dropped, or else as <see cref="Find"/> does.
	/// </summary>
	/// <param name="design">The design the pages were laid out from.</param>
	/// <param name="pages">The pages.</param>
	/// <param name="pageIndex">The page the point is on, from 0.</param>
	/// <param name="x">The point's distance from the page's left, in points.</param>
	/// <param name="y">Its distance from the top.</param>
	/// <param name="dragged">The elements dragged, with their decorations.</param>
	/// <param name="copying">Whether they're copied.</param>
	/// <param name="edge">How near an element's edge counts as beside it, in points.</param>
	/// <returns>Where they would go, or <see langword="null"/> where they can't.</returns>
	public static CanvasDropTarget? FindMoved(DesignDocument design, IReadOnlyList<CanvasPage> pages, int pageIndex, double x, double y, IReadOnlyList<ElementPath> dragged, bool copying, double edge)
	{
		ArgumentNullException.ThrowIfNull(design);
		ArgumentNullException.ThrowIfNull(pages);
		ArgumentNullException.ThrowIfNull(dragged);

		if (pageIndex < 0 || pageIndex >= pages.Count || DropFinder.DeepestAt(pages[pageIndex], x, y) is not ElementPath deepest)
		{
			return null;
		}

		if (DropFinder.InPlaced(design, pages[pageIndex], pageIndex, DropFinder.OutOf(deepest, dragged), x, y, dragged, edge) is CanvasDropTarget placed)
		{
			// What fills the panel it's in has nowhere to go there
			return !copying && dragged.All(element => DropFinder.IsIn(element, placed.Into)) ? null : placed;
		}

		return DropFinder.Find(design, pages, pageIndex, x, y, dragged, copying, edge);
	}

	/// <summary>
	/// Gets a value indicating whether a placed item dragged to a point stays in its panel, moving freely: anywhere over
	/// the panel; a little below one only as tall as its items, where nothing else is, which makes it taller; and off
	/// every element, as in the page's margins.
	/// </summary>
	/// <param name="design">The design the pages were laid out from.</param>
	/// <param name="pages">The pages.</param>
	/// <param name="pageIndex">The page the point is on, from 0.</param>
	/// <param name="x">The point's distance from the page's left, in points.</param>
	/// <param name="y">Its distance from the top.</param>
	/// <param name="item">The item dragged.</param>
	/// <returns>Whether it stays.</returns>
	public static bool Stays(DesignDocument design, IReadOnlyList<CanvasPage> pages, int pageIndex, double x, double y, ElementPath item)
	{
		ArgumentNullException.ThrowIfNull(design);
		ArgumentNullException.ThrowIfNull(pages);
		ArgumentNullException.ThrowIfNull(item);

		if (pageIndex < 0 || pageIndex >= pages.Count || DropFinder.DeepestAt(pages[pageIndex], x, y) is not ElementPath deepest)
		{
			return true;
		}

		ElementPath panel = EditCommands.Wrapped(design, item).Parent();

		return DropFinder.BoxOf(pages[pageIndex], panel, x, y) is ElementBox box
			&& (box.Contains(x, y)
				|| (y > box.Y + box.Height && y <= box.Y + box.Height + DropFinder.RoomBelow && x >= box.X && x <= box.X + box.Width
					&& EditCommands.IsWithin(panel, deepest)
					&& PlacedPanel.Of(design, panel, pages).Height is null));
	}

	/// <summary>
	/// Finds where a drop goes in a panel with absolute positioning, when the point is on one, or on one of its items.
	/// </summary>
	/// <param name="design">The design.</param>
	/// <param name="page">The page.</param>
	/// <param name="pageIndex">Its index.</param>
	/// <param name="deepest">The innermost element at the point, or the dragged one it's in.</param>
	/// <param name="x">The point's distance from the page's left, in points.</param>
	/// <param name="y">Its distance from the top.</param>
	/// <param name="dragged">The elements dragged; none for a new one.</param>
	/// <param name="edge">How near the panel's edge counts as beside it, in points.</param>
	/// <returns>The target, or <see langword="null"/> when there's no such panel, or it goes beside it.</returns>
	private static CanvasDropTarget? InPlaced(DesignDocument design, CanvasPage page, int pageIndex, ElementPath deepest, double x, double y, IReadOnlyList<ElementPath> dragged, double edge)
	{
		if (DropFinder.Get(design, deepest) is not DocumentElement under)
		{
			return null;
		}

		ElementPath? holder = Panels.IsPlaced(under) && !DropFinder.IsWithinAny(deepest, dragged) ? deepest
			: Panels.HoldsPlaced(design, deepest) ? EditCommands.Wrapped(design, deepest).Parent()
			: null;

		if (holder is null || DropFinder.IsWithinAny(holder, dragged) || DropFinder.BoxOf(page, holder, x, y) is not ElementBox box || !box.Contains(x, y))
		{
			return null;
		}

		// Near the panel's edge, in a stacked one, an element from elsewhere goes beside it
		if (!holder.IsRoot && !dragged.Any(element => DropFinder.IsIn(element, holder)) && DropFinder.IsFlow(design, holder.Parent())
			&& DropFinder.NearEdge(design, page, (holder.Parent(), holder), x, y, edge))
		{
			return null;
		}

		return new CanvasDropTarget(pageIndex, holder, ElementTree.Children(design.Get(holder)).Count, box, x, y, x, y, CanvasDropKind.At);
	}

	/// <summary>
	/// Gets a value indicating whether an element is directly in a panel.
	/// </summary>
	/// <param name="element">The element, with its decorations.</param>
	/// <param name="panel">The panel.</param>
	/// <returns>Whether it is.</returns>
	private static bool IsIn(ElementPath element, ElementPath panel)
	{
		return !element.IsRoot && element.Parent().Equals(panel);
	}

	/// <summary>
	/// Finds where to draw a place in the tree, as placing from the keyboard steps through them: on the first page
	/// that shows an element either side of it, or else its container.
	/// </summary>
	/// <param name="design">The design the pages were laid out from.</param>
	/// <param name="pages">The pages.</param>
	/// <param name="into">The container.</param>
	/// <param name="index">Where in its list.</param>
	/// <returns>The target, or <see langword="null"/> when no page shows the container, as a header on no page, or it
	/// holds no list.</returns>
	public static CanvasDropTarget? Show(DesignDocument design, IReadOnlyList<CanvasPage> pages, ElementPath into, int index)
	{
		ArgumentNullException.ThrowIfNull(design);
		ArgumentNullException.ThrowIfNull(pages);
		ArgumentNullException.ThrowIfNull(into);

		DocumentElement? element = DropFinder.Get(design, into);

		if (element is TableElement)
		{
			for (int pageIndex = 0; pageIndex < pages.Count; pageIndex++)
			{
				if (pages[pageIndex].Cells.FirstOrDefault(cell => cell.Path.Equals(into.Child(index))) is ElementBox cell)
				{
					return DropFinder.OfCell(pageIndex, into, index, cell);
				}
			}

			return null;
		}

		if (element is null || !EditCommands.IsList(element))
		{
			return null;
		}

		int fallback = -1;

		for (int pageIndex = 0; pageIndex < pages.Count; pageIndex++)
		{
			CanvasPage page = pages[pageIndex];

			if (DropFinder.BoxOf(page, into, double.NaN, double.NaN) is not ElementBox container)
			{
				continue;
			}

			bool neighbour = DropFinder.BoxOf(page, into.Child(index), double.NaN, double.NaN) is not null
				|| (index > 0 && DropFinder.BoxOf(page, into.Child(index - 1), double.NaN, double.NaN) is not null);

			if (neighbour || ElementTree.Children(element).Count == 0)
			{
				return DropFinder.Shown(design, page, pageIndex, into, index, container);
			}

			if (fallback < 0)
			{
				fallback = pageIndex;
			}
		}

		return fallback < 0 ? null : DropFinder.Shown(design, pages[fallback], fallback, into, index, DropFinder.BoxOf(pages[fallback], into, double.NaN, double.NaN)!);
	}

	/// <summary>
	/// Says why nothing can be dropped at a point where <see cref="Find"/> or <see cref="FindNew"/> found nowhere.
	/// </summary>
	/// <param name="design">The design the pages were laid out from.</param>
	/// <param name="pages">The pages.</param>
	/// <param name="pageIndex">The page the point is on, from 0.</param>
	/// <param name="x">The point's distance from the page's left, in points.</param>
	/// <param name="y">Its distance from the top.</param>
	/// <param name="dragged">The elements dragged, with their decorations; none for a new one.</param>
	/// <returns>Why, or <see langword="null"/> off every element, where there's nothing to say.</returns>
	public static string? Refusal(DesignDocument design, IReadOnlyList<CanvasPage> pages, int pageIndex, double x, double y, IReadOnlyList<ElementPath> dragged)
	{
		ArgumentNullException.ThrowIfNull(design);
		ArgumentNullException.ThrowIfNull(pages);
		ArgumentNullException.ThrowIfNull(dragged);

		if (pageIndex < 0 || pageIndex >= pages.Count || DropFinder.DeepestAt(pages[pageIndex], x, y) is not ElementPath deepest)
		{
			return null;
		}

		deepest = DropFinder.InCell(pages[pageIndex], DropFinder.OutOf(deepest, dragged), x, y);

		if (DropFinder.Levels(design, deepest, dragged).Count > 0 || dragged.Any(element => Panels.HoldsPlaced(design, element) && EditCommands.IsWithin(deepest, element.Parent())))
		{
			return dragged.Count switch
			{
				0 => DesignerStrings.DropNotHere,
				1 => DesignerStrings.DropAlreadyThere,
				_ => DesignerStrings.DropAlreadyThereSeveral
			};
		}

		return DesignerStrings.FormatDropOneElement(DropPlaces.PartName(deepest.Part));
	}

	/// <summary>
	/// Makes the target of a drop in a table's cell.
	/// </summary>
	/// <param name="pageIndex">The page.</param>
	/// <param name="table">The table.</param>
	/// <param name="index">The cell's number among the table's children.</param>
	/// <param name="cell">Where the cell is.</param>
	/// <returns>The target.</returns>
	private static CanvasDropTarget OfCell(int pageIndex, ElementPath table, int index, ElementBox cell)
	{
		return new CanvasDropTarget(pageIndex, table, index, cell, cell.X, cell.Y, cell.X + cell.Width, cell.Y, CanvasDropKind.InCell);
	}

	/// <summary>
	/// Takes a point in a cell's padding, where the innermost element is the table, as being on what's in the cell.
	/// </summary>
	/// <param name="page">The page.</param>
	/// <param name="deepest">The innermost element at the point.</param>
	/// <param name="x">The point, from the page's left.</param>
	/// <param name="y">The point, from its top.</param>
	/// <returns>The element to start from.</returns>
	private static ElementPath InCell(CanvasPage page, ElementPath deepest, double x, double y)
	{
		return page.CellAt(x, y) is ElementBox cell && cell.Path.Parent().Equals(deepest) ? cell.Path : deepest;
	}

	/// <summary>
	/// Makes the target for a place, drawn on a page.
	/// </summary>
	/// <param name="design">The design.</param>
	/// <param name="page">The page.</param>
	/// <param name="pageIndex">Its index.</param>
	/// <param name="into">The container.</param>
	/// <param name="index">Where in its list.</param>
	/// <param name="container">The container's box on the page.</param>
	/// <returns>The target.</returns>
	private static CanvasDropTarget Shown(DesignDocument design, CanvasPage page, int pageIndex, ElementPath into, int index, ElementBox container)
	{
		DocumentElement? shown = DropFinder.Get(design, into);

		if (Panels.IsPlaced(shown))
		{
			// The keyboard puts a new element at the top left, as inserting does
			return new CanvasDropTarget(pageIndex, into, index, container, container.X, container.Y, container.X, container.Y, CanvasDropKind.At);
		}

		int count = ElementTree.Children(design.Get(into)).Count;
		List<(int Index, ElementBox Box)> children = new List<(int Index, ElementBox Box)>();

		for (int child = 0; child < count; child++)
		{
			if (DropFinder.BoxOf(page, into.Child(child), double.NaN, double.NaN) is ElementBox box)
			{
				children.Add((child, box));
			}
		}

		return Panels.IsFlowing(shown)
			? DropFinder.BetweenFlowing(pageIndex, into, index, container, children, Panels.IsAcross(shown), double.NaN)
			: DropFinder.Between(pageIndex, into, index, container, children, DropFinder.IsColumn(design, into));
	}

	/// <summary>
	/// Finds the deepest element under a point, the smallest where two are as deep.
	/// </summary>
	/// <param name="page">The page.</param>
	/// <param name="x">The point's distance from the page's left, in points.</param>
	/// <param name="y">Its distance from the top.</param>
	/// <returns>Its path, or <see langword="null"/> off every element.</returns>
	private static ElementPath? DeepestAt(CanvasPage page, double x, double y)
	{
		return page.Boxes
			.Where(box => box.Contains(x, y))
			.OrderByDescending(box => box.Path.Indexes.Length)
			.ThenBy(box => box.Width * box.Height)
			.Select(box => box.Path)
			.FirstOrDefault();
	}

	/// <summary>
	/// Finds where a drop at a point on a page would go.
	/// </summary>
	/// <param name="design">The design the pages were laid out from.</param>
	/// <param name="pages">The pages.</param>
	/// <param name="pageIndex">The page the point is on, from 0.</param>
	/// <param name="x">The point's distance from the page's left, in points.</param>
	/// <param name="y">Its distance from the top.</param>
	/// <param name="dragged">The elements dragged, with their decorations, which can't go into themselves; none for a
	/// new one.</param>
	/// <param name="copying">Whether they're copied, so their own place counts; otherwise a move to where they are now
	/// is no drop.</param>
	/// <param name="edge">How near an element's edge the point must be, in points, to go beside it in the list that
	/// holds it rather than inside it.</param>
	/// <returns>Where it would go, or <see langword="null"/> where it can't go.</returns>
	public static CanvasDropTarget? Find(DesignDocument design, IReadOnlyList<CanvasPage> pages, int pageIndex, double x, double y, IReadOnlyList<ElementPath> dragged, bool copying, double edge)
	{
		ArgumentNullException.ThrowIfNull(design);
		ArgumentNullException.ThrowIfNull(pages);
		ArgumentNullException.ThrowIfNull(dragged);

		if (pageIndex < 0 || pageIndex >= pages.Count)
		{
			return null;
		}

		CanvasPage page = pages[pageIndex];
		ElementPath? deepest = DropFinder.DeepestAt(page, x, y);

		if (deepest is null)
		{
			return null;
		}

		// Over a dragged element itself, it can only go beside it
		deepest = DropFinder.InCell(page, DropFinder.OutOf(deepest, dragged), x, y);
		List<(ElementPath List, ElementPath? Child)> levels = DropFinder.Levels(design, deepest, dragged);

		if (levels.Count == 0)
		{
			return null;
		}

		int chosen = 0;

		while (chosen + 1 < levels.Count && DropFinder.NearEdge(design, page, levels[chosen + 1], x, y, edge))
		{
			chosen++;
		}

		return DropFinder.At(design, page, pageIndex, levels[chosen], x, y, dragged, copying);
	}

	/// <summary>
	/// Takes a point in a dragged element as being on the element.
	/// </summary>
	/// <param name="deepest">The innermost element at the point.</param>
	/// <param name="dragged">The elements dragged.</param>
	/// <returns>The dragged element it's in, or the innermost one.</returns>
	private static ElementPath OutOf(ElementPath deepest, IReadOnlyList<ElementPath> dragged)
	{
		return dragged.FirstOrDefault(element => EditCommands.IsWithin(deepest, element)) ?? deepest;
	}

	/// <summary>
	/// Gets a value indicating whether an element is one of those dragged, or inside one.
	/// </summary>
	/// <param name="path">The element.</param>
	/// <param name="dragged">The elements dragged.</param>
	/// <returns>Whether it is.</returns>
	private static bool IsWithinAny(ElementPath path, IReadOnlyList<ElementPath> dragged)
	{
		return dragged.Any(element => EditCommands.IsWithin(path, element));
	}

	/// <summary>
	/// Gets the columns and rows a point could drop into, innermost first, each with its element the point is in.
	/// </summary>
	/// <param name="design">The design.</param>
	/// <param name="deepest">The innermost element at the point.</param>
	/// <param name="dragged">The elements dragged, whose own lists are left out.</param>
	/// <returns>Each column or row, and its element on the way to the innermost; <see langword="null"/> when the
	/// point is on the column or row itself, between its elements or in an empty one.</returns>
	private static List<(ElementPath List, ElementPath? Child)> Levels(DesignDocument design, ElementPath deepest, IReadOnlyList<ElementPath> dragged)
	{
		List<(ElementPath List, ElementPath? Child)> levels = new List<(ElementPath List, ElementPath? Child)>();

		if (DropFinder.IsFlow(design, deepest) && !DropFinder.IsWithinAny(deepest, dragged))
		{
			levels.Add((deepest, null));
		}

		for (ElementPath node = deepest; !node.IsRoot; node = node.Parent())
		{
			ElementPath parent = node.Parent();

			// A table's cell takes it, unless something in the cell does; not the cell it's alone in, nor one of its own
			if (DropFinder.Get(design, parent) is TableElement
				&& (levels.Count == 0 || DropFinder.Get(design, levels[^1].List) is TableElement)
				&& !dragged.Contains(node)
				&& !DropFinder.IsWithinAny(parent, dragged))
			{
				levels.Add((parent, node));
			}

			if (DropFinder.IsFlow(design, parent) && !DropFinder.IsWithinAny(parent, dragged))
			{
				levels.Add((parent, node));
			}
		}

		return levels;
	}

	/// <summary>
	/// Gets a value indicating whether the point is near the edge of a level's element, along its list.
	/// </summary>
	/// <param name="design">The design.</param>
	/// <param name="page">The page.</param>
	/// <param name="level">The column or row, and its element the point is in.</param>
	/// <param name="x">The point's distance from the page's left, in points.</param>
	/// <param name="y">Its distance from the top.</param>
	/// <param name="edge">How near counts, in points, at most a quarter of the element's size.</param>
	/// <returns>Whether it is.</returns>
	private static bool NearEdge(DesignDocument design, CanvasPage page, (ElementPath List, ElementPath? Child) level, double x, double y, double edge)
	{
		if (level.Child is not ElementPath child || DropFinder.BoxOf(page, child, x, y) is not ElementBox box)
		{
			return false;
		}

		// Out of a table nested in a cell is over its top or bottom edge, as in a column
		bool down = !Panels.IsAcross(DropFinder.Get(design, level.List));
		double start = down ? box.Y : box.X;
		double size = down ? box.Height : box.Width;
		double at = down ? y : x;
		double band = Math.Min(edge, size * DropFinder.EdgeShare);

		return at - start <= band || start + size - at <= band;
	}

	/// <summary>
	/// Finds the place in a column or row nearest a point, and the line between its elements there.
	/// </summary>
	/// <param name="design">The design.</param>
	/// <param name="page">The page.</param>
	/// <param name="pageIndex">The page, from 0.</param>
	/// <param name="level">The column or row, and its element the point is in, if any.</param>
	/// <param name="x">The point's distance from the page's left, in points.</param>
	/// <param name="y">Its distance from the top.</param>
	/// <param name="dragged">The elements dragged.</param>
	/// <param name="copying">Whether they're copied.</param>
	/// <returns>The place, or <see langword="null"/> when it's where the moved elements already are, or the column or
	/// row isn't on the page.</returns>
	private static CanvasDropTarget? At(DesignDocument design, CanvasPage page, int pageIndex, (ElementPath List, ElementPath? Child) level, double x, double y, IReadOnlyList<ElementPath> dragged, bool copying)
	{
		if (DropFinder.BoxOf(page, level.List, x, y) is not ElementBox container)
		{
			return null;
		}

		if (level.Child is ElementPath content && DropFinder.Get(design, level.List) is TableElement)
		{
			ElementBox? cell = page.Cells.FirstOrDefault(box => box.Path.Equals(content) && box.Contains(x, y));

			return cell is null ? null : DropFinder.OfCell(pageIndex, level.List, content.Indexes[^1], cell);
		}

		bool down = DropFinder.IsColumn(design, level.List);
		int count = ElementTree.Children(design.Get(level.List)).Count;
		List<(int Index, ElementBox Box)> children = new List<(int Index, ElementBox Box)>();

		for (int index = 0; index < count; index++)
		{
			if (DropFinder.BoxOf(page, level.List.Child(index), x, y) is ElementBox box)
			{
				children.Add((index, box));
			}
		}

		double at = down ? y : x;
		int place;

		DocumentElement? list = DropFinder.Get(design, level.List);
		bool flows = Panels.IsFlowing(list) && children.Count > 0;

		if (flows)
		{
			place = DropFinder.InFlow(children, Panels.IsAcross(list), x, y);
		}
		else if (level.Child is ElementPath child && children.FindIndex(found => found.Index == child.Indexes[^1]) is int found and >= 0)
		{
			place = children[found].Index + (at < DropFinder.Middle(children[found].Box, down) ? 0 : 1);
		}
		else if (children.Count == 0)
		{
			// A column or row whose elements are all on other pages takes none here
			if (count > 0)
			{
				return null;
			}

			place = 0;
		}
		else
		{
			int next = children.FindIndex(item => at < DropFinder.Middle(item.Box, down));
			place = next >= 0 ? children[next].Index : children[^1].Index + 1;
		}

		// Moving an element to just before or after itself leaves it where it is
		if (!copying && DropPlaces.IsOwn(dragged, level.List, place))
		{
			return null;
		}

		return flows
			? DropFinder.BetweenFlowing(pageIndex, level.List, place, container, children, Panels.IsAcross(list), Panels.IsAcross(list) ? y : x)
			: DropFinder.Between(pageIndex, level.List, place, container, children, down);
	}

	/// <summary>
	/// Finds the place in a flowing panel's list nearest a point: before the first item, in the order they flow, that
	/// comes after it, on its line or a later one.
	/// </summary>
	/// <param name="children">The boxes of its elements on the page, with their indexes.</param>
	/// <param name="across">Whether they go along lines, rather than down columns.</param>
	/// <param name="x">The point's distance from the page's left, in points.</param>
	/// <param name="y">Its distance from the top.</param>
	/// <returns>Where in the list.</returns>
	private static int InFlow(List<(int Index, ElementBox Box)> children, bool across, double x, double y)
	{
		double along = across ? x : y;
		double beside = across ? y : x;

		foreach ((int index, ElementBox box) in children)
		{
			(double start, double end) = DropFinder.LineOf(children, box, across);

			if (beside < start || (beside <= end && along < DropFinder.Middle(box, down: !across)))
			{
				return index;
			}
		}

		return children[^1].Index + 1;
	}

	/// <summary>
	/// Gets how far the line, or column, an element flows in reaches: from its top to the bottom of its tallest, or from
	/// its left to the right of its widest.
	/// </summary>
	/// <param name="children">The boxes of the panel's elements on the page, with their indexes.</param>
	/// <param name="box">The element's.</param>
	/// <param name="across">Whether they go along lines, rather than down columns.</param>
	/// <returns>Where it starts and ends, in points.</returns>
	private static (double Start, double End) LineOf(List<(int Index, ElementBox Box)> children, ElementBox box, bool across)
	{
		double start = across ? box.Y : box.X;
		IEnumerable<ElementBox> line = children.Select(child => child.Box).Where(other => Math.Abs((across ? other.Y : other.X) - start) < 0.5);

		return (start, line.Max(other => across ? other.Y + other.Height : other.X + other.Width));
	}

	/// <summary>
	/// Makes the target for a place in a flowing panel's list, with its line drawn between the elements either side, as
	/// long as the line of the flow it's on. Between two lines, it's at the end of the one the point is on, or else at
	/// the start of the next.
	/// </summary>
	/// <param name="pageIndex">The page.</param>
	/// <param name="list">The panel.</param>
	/// <param name="place">Where in its list.</param>
	/// <param name="container">Its box on the page.</param>
	/// <param name="children">The boxes of its elements on the page, with their indexes.</param>
	/// <param name="across">Whether they go along lines, rather than down columns.</param>
	/// <param name="beside">The point's distance down the page, or across it for columns; not a number for none.</param>
	/// <returns>The target.</returns>
	private static CanvasDropTarget BetweenFlowing(int pageIndex, ElementPath list, int place, ElementBox container, List<(int Index, ElementBox Box)> children, bool across, double beside)
	{
		ElementBox? before = children.Where(item => item.Index == place - 1).Select(item => item.Box).FirstOrDefault();
		ElementBox? after = children.Where(item => item.Index == place).Select(item => item.Box).FirstOrDefault();

		if (before is null && after is null)
		{
			return DropFinder.Between(pageIndex, list, place, container, children, down: !across);
		}

		(double Start, double End)? first = before is null ? null : DropFinder.LineOf(children, before, across);
		(double Start, double End)? second = after is null ? null : DropFinder.LineOf(children, after, across);
		bool together = first is not null && second is not null && Math.Abs(first.Value.Start - second.Value.Start) < 0.5;
		bool ends = second is null || (first is not null && !together && beside >= first.Value.Start && beside <= first.Value.End);
		double startOfAfter = after is null ? 0 : across ? after.X : after.Y;
		double endOfBefore = before is null ? 0 : across ? before.X + before.Width : before.Y + before.Height;
		double at = together ? (endOfBefore + startOfAfter) / 2 : ends ? endOfBefore : startOfAfter;
		(double start, double end) = ends ? first!.Value : second!.Value;

		return across
			? new CanvasDropTarget(pageIndex, list, place, container, at, start, at, end)
			: new CanvasDropTarget(pageIndex, list, place, container, start, at, end, at);
	}

	/// <summary>
	/// Makes the target for a place in a column's or a row's list, with its line drawn between the elements either side.
	/// </summary>
	/// <param name="pageIndex">The page.</param>
	/// <param name="list">The column or row.</param>
	/// <param name="place">Where in its list.</param>
	/// <param name="container">Its box on the page.</param>
	/// <param name="children">The boxes of its elements on the page, with their indexes.</param>
	/// <param name="down">Whether it's a column, rather than a row.</param>
	/// <returns>The target.</returns>
	private static CanvasDropTarget Between(int pageIndex, ElementPath list, int place, ElementBox container, List<(int Index, ElementBox Box)> children, bool down)
	{
		ElementBox? before = children.Where(item => item.Index == place - 1).Select(item => item.Box).FirstOrDefault();
		ElementBox? after = children.Where(item => item.Index == place).Select(item => item.Box).FirstOrDefault();

		if (down)
		{
			double line = (before, after) switch
			{
				(ElementBox top, ElementBox bottom) => (top.Y + top.Height + bottom.Y) / 2,
				(null, ElementBox bottom)           => bottom.Y,
				(ElementBox top, null)              => top.Y + top.Height,
				_                                   => container.Y,
			};

			line = Math.Clamp(line, container.Y, container.Y + container.Height);

			return new CanvasDropTarget(pageIndex, list, place, container, container.X, line, container.X + container.Width, line);
		}

		double across = (before, after) switch
		{
			(ElementBox left, ElementBox right) => (left.X + left.Width + right.X) / 2,
			(null, ElementBox right)            => right.X,
			(ElementBox left, null)             => left.X + left.Width,
			_                                   => container.X,
		};

		across = Math.Clamp(across, container.X, container.X + container.Width);

		return new CanvasDropTarget(pageIndex, list, place, container, across, container.Y, across, container.Y + container.Height);
	}

	/// <summary>
	/// Gets an element's box on a page: the one with the point in it, or its first.
	/// </summary>
	/// <param name="page">The page.</param>
	/// <param name="path">The element.</param>
	/// <param name="x">The point's distance from the page's left, in points.</param>
	/// <param name="y">Its distance from the top.</param>
	/// <returns>The box, or <see langword="null"/> when the element isn't on the page.</returns>
	private static ElementBox? BoxOf(CanvasPage page, ElementPath path, double x, double y)
	{
		ElementBox? first = null;

		foreach (ElementBox box in page.Boxes)
		{
			if (!box.Path.Equals(path))
			{
				continue;
			}

			if (box.Contains(x, y))
			{
				return box;
			}

			first ??= box;
		}

		return first;
	}

	/// <summary>
	/// Gets the middle of a box, along a list.
	/// </summary>
	/// <param name="box">The box.</param>
	/// <param name="down">Whether the list runs down, as a column's does.</param>
	/// <returns>Its middle, in points.</returns>
	private static double Middle(ElementBox box, bool down)
	{
		return down ? box.Y + (box.Height / 2) : box.X + (box.Width / 2);
	}

	/// <summary>
	/// Gets a value indicating whether an element is a panel that puts its elements in order, stacked or flowing.
	/// </summary>
	/// <param name="design">The design.</param>
	/// <param name="path">The element.</param>
	/// <returns>Whether it is; <see langword="false"/> when the path is no longer in the design.</returns>
	private static bool IsFlow(DesignDocument design, ElementPath path)
	{
		DocumentElement? element = DropFinder.Get(design, path);

		return Panels.IsStack(element) || Panels.IsRow(element) || Panels.IsFlowing(element);
	}

	/// <summary>
	/// Gets a value indicating whether an element is a column.
	/// </summary>
	/// <param name="design">The design.</param>
	/// <param name="path">The element.</param>
	/// <returns>Whether it is.</returns>
	private static bool IsColumn(DesignDocument design, ElementPath path)
	{
		return Panels.IsStack(DropFinder.Get(design, path));
	}

	/// <summary>
	/// Gets an element, if it's still in the design, as the pages may have been laid out from the one before an edit.
	/// </summary>
	/// <param name="design">The design.</param>
	/// <param name="path">The element.</param>
	/// <returns>The element, or <see langword="null"/>.</returns>
	private static DocumentElement? Get(DesignDocument design, ElementPath path)
	{
		try
		{
			return design.Get(path);
		}
		catch (ArgumentException)
		{
			return null;
		}
	}
}
