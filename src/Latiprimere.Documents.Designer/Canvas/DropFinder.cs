using Latiprimere.Documents.Designer.Editing;
using Latiprimere.Documents.Elements;

namespace Latiprimere.Documents.Designer.Canvas;

/// <summary>
/// Finds where a drop on the canvas would put an element in the tree (ADR 0081, D7 as amended on 2026-12-18): before
/// or after an element of a column or a row, or into an empty one, with the line to draw. Only places the layout keeps
/// are offered, so nothing is dropped where the flow would put it back; placed items and layers aren't offered, as
/// moving an element into or out of them is left for later.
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
	/// Finds where a drop at a point on a page would go.
	/// </summary>
	/// <param name="design">The design the pages were laid out from.</param>
	/// <param name="pages">The pages.</param>
	/// <param name="pageIndex">The page the point is on, from 0.</param>
	/// <param name="x">The point's distance from the page's left, in points.</param>
	/// <param name="y">Its distance from the top.</param>
	/// <param name="dragged">The element dragged, which can't go into itself; <see langword="null"/> for a new one.</param>
	/// <param name="copying">Whether it's copied, so its own place counts; otherwise a move to where it is now is no
	/// drop.</param>
	/// <param name="edge">How near an element's edge the point must be, in points, to go beside it in the list that
	/// holds it rather than inside it.</param>
	/// <returns>Where it would go, or <see langword="null"/> where it can't go.</returns>
	public static CanvasDropTarget? Find(DesignDocument design, IReadOnlyList<CanvasPage> pages, int pageIndex, double x, double y, ElementPath? dragged, bool copying, double edge)
	{
		ArgumentNullException.ThrowIfNull(design);
		ArgumentNullException.ThrowIfNull(pages);

		if (pageIndex < 0 || pageIndex >= pages.Count)
		{
			return null;
		}

		CanvasPage page = pages[pageIndex];
		ElementPath? deepest = page.Boxes
			.Where(box => box.Contains(x, y))
			.OrderByDescending(box => box.Path.Indexes.Length)
			.ThenBy(box => box.Width * box.Height)
			.Select(box => box.Path)
			.FirstOrDefault();

		if (deepest is null)
		{
			return null;
		}

		// Over the dragged element itself, it can only go beside it
		if (dragged is not null && EditCommands.IsWithin(deepest, dragged))
		{
			deepest = dragged;
		}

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
	/// Gets the columns and rows a point could drop into, innermost first, each with its element the point is in.
	/// </summary>
	/// <param name="design">The design.</param>
	/// <param name="deepest">The innermost element at the point.</param>
	/// <param name="dragged">The element dragged, whose own lists are left out, or <see langword="null"/>.</param>
	/// <returns>Each column or row, and its element on the way to the innermost; <see langword="null"/> when the
	/// point is on the column or row itself, between its elements or in an empty one.</returns>
	private static List<(ElementPath List, ElementPath? Child)> Levels(DesignDocument design, ElementPath deepest, ElementPath? dragged)
	{
		List<(ElementPath List, ElementPath? Child)> levels = new List<(ElementPath List, ElementPath? Child)>();

		if (DropFinder.IsFlow(design, deepest) && (dragged is null || !EditCommands.IsWithin(deepest, dragged)))
		{
			levels.Add((deepest, null));
		}

		for (ElementPath node = deepest; !node.IsRoot; node = node.Parent())
		{
			ElementPath parent = node.Parent();

			if (DropFinder.IsFlow(design, parent) && (dragged is null || !EditCommands.IsWithin(parent, dragged)))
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

		bool down = DropFinder.IsColumn(design, level.List);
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
	/// <param name="dragged">The element dragged, or <see langword="null"/>.</param>
	/// <param name="copying">Whether it's copied.</param>
	/// <returns>The place, or <see langword="null"/> when it's where a moved element already is, or the column or
	/// row isn't on the page.</returns>
	private static CanvasDropTarget? At(DesignDocument design, CanvasPage page, int pageIndex, (ElementPath List, ElementPath? Child) level, double x, double y, ElementPath? dragged, bool copying)
	{
		if (DropFinder.BoxOf(page, level.List, x, y) is not ElementBox container)
		{
			return null;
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

		if (level.Child is ElementPath child && children.FindIndex(found => found.Index == child.Indexes[^1]) is int found and >= 0)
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
		if (!copying && dragged is { IsRoot: false } && dragged.Parent().Equals(level.List) && (place == dragged.Indexes[^1] || place == dragged.Indexes[^1] + 1))
		{
			return null;
		}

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

			return new CanvasDropTarget(pageIndex, level.List, place, container, container.X, line, container.X + container.Width, line);
		}

		double across = (before, after) switch
		{
			(ElementBox left, ElementBox right) => (left.X + left.Width + right.X) / 2,
			(null, ElementBox right)            => right.X,
			(ElementBox left, null)             => left.X + left.Width,
			_                                   => container.X,
		};

		across = Math.Clamp(across, container.X, container.X + container.Width);

		return new CanvasDropTarget(pageIndex, level.List, place, container, across, container.Y, across, container.Y + container.Height);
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
	/// Gets a value indicating whether an element is a column or a row, whose elements flow.
	/// </summary>
	/// <param name="design">The design.</param>
	/// <param name="path">The element.</param>
	/// <returns>Whether it is; <see langword="false"/> when the path is no longer in the design.</returns>
	private static bool IsFlow(DesignDocument design, ElementPath path)
	{
		return DropFinder.Get(design, path) is ColumnElement or RowElement;
	}

	/// <summary>
	/// Gets a value indicating whether an element is a column.
	/// </summary>
	/// <param name="design">The design.</param>
	/// <param name="path">The element.</param>
	/// <returns>Whether it is.</returns>
	private static bool IsColumn(DesignDocument design, ElementPath path)
	{
		return DropFinder.Get(design, path) is ColumnElement;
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
