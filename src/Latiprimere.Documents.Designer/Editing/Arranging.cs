using Latiprimere.Documents.Designer.Resources;
using Latiprimere.Documents.Elements;

namespace Latiprimere.Documents.Designer.Editing;

/// <summary>
/// Aligns, spaces and sizes elements against each other (ADR 0081 as amended on 2026-12-26, step 3). Placed items take
/// new places in their panel, each panel's among themselves, and one alone in its panel aligns to the panel. Elements
/// that flow have no place of their own, so each one's alignment in its space is set.
/// </summary>
internal static class Arranging
{
	/// <summary>
	/// Gets whether elements can be arranged in a way.
	/// </summary>
	/// <param name="document">The document.</param>
	/// <param name="paths">The elements.</param>
	/// <param name="arrangement">The way.</param>
	/// <returns>Whether they can: spaced when three or more are placed in one panel, made the same size when two are,
	/// and otherwise aligned when all are placed, or none is.</returns>
	public static bool Can(DesignDocument document, IReadOnlyList<ElementPath> paths, Arrangement arrangement)
	{
		ArgumentNullException.ThrowIfNull(document);
		ArgumentNullException.ThrowIfNull(paths);

		if (paths.Count == 0)
		{
			return false;
		}

		if (paths.All(path => Panels.PlacedItem(document, path) is not null))
		{
			int most = Arranging.ByPanel(document, paths).Max(group => group.Count());

			return arrangement switch
			{
				Arrangement.Fill                                    => false,
				Arrangement.SpaceAcross or Arrangement.SpaceDown    => most >= 3,
				Arrangement.SameWidth or Arrangement.SameHeight     => most >= 2,
				_                                                   => true
			};
		}

		return arrangement <= Arrangement.Bottom && paths.All(path => Panels.PlacedItem(document, path) is null && Alignments.CanAlign(document, path));
	}

	/// <summary>
	/// Arranges elements.
	/// </summary>
	/// <param name="document">The document.</param>
	/// <param name="paths">The elements, in order, none inside another.</param>
	/// <param name="primary">The one chosen last, which stays so.</param>
	/// <param name="arrangement">The way.</param>
	/// <param name="read">Reads a panel in the document, with its items' sizes as laid out.</param>
	/// <returns>The document with them arranged, still chosen.</returns>
	/// <exception cref="InvalidOperationException">One alone is to go to the middle or bottom of a panel only as tall
	/// as what's in it.</exception>
	public static EditResult Arrange(DesignDocument document, IReadOnlyList<ElementPath> paths, ElementPath primary, Arrangement arrangement, Func<ElementPath, PlacedPanel> read)
	{
		ArgumentNullException.ThrowIfNull(document);
		ArgumentNullException.ThrowIfNull(paths);
		ArgumentNullException.ThrowIfNull(primary);
		ArgumentNullException.ThrowIfNull(read);

		DesignDocument changed = document;

		if (Panels.PlacedItem(document, primary) is null)
		{
			foreach (ElementPath path in paths)
			{
				changed = Arranging.Aligned(changed, path, arrangement);
			}
		}
		else
		{
			foreach (IGrouping<ElementPath, ElementPath> group in Arranging.ByPanel(document, paths))
			{
				ElementPath[] items = group.ToArray();
				PlacedPanel panel = read(group.Key);
				PlacedBox[] boxes = items.Select(path => panel.Items[EditCommands.Wrapped(document, path).Indexes[^1]]!.Value).ToArray();

				changed = arrangement switch
				{
					Arrangement.SpaceAcross or Arrangement.SpaceDown => Arranging.Spaced(changed, items, boxes, across: arrangement == Arrangement.SpaceAcross),
					Arrangement.SameWidth or Arrangement.SameHeight  => Arranging.Sized(changed, items, boxes, across: arrangement == Arrangement.SameWidth),
					_                                                => Arranging.Placed(changed, items, boxes, arrangement, panel)
				};
			}
		}

		// Only what's around each changed, so each is where it was, inside that
		List<ElementPath> now = paths.Select(path => Decorations.ElementOf(changed, EditCommands.Wrapped(document, path))).ToList();
		ElementPath chosen = Decorations.ElementOf(changed, EditCommands.Wrapped(document, primary));

		return new EditResult(changed, OutlineTarget.Element(chosen)) { Others = now.Where(path => !path.Equals(chosen)).ToList() };
	}

	/// <summary>
	/// Groups placed items by the panel they're in.
	/// </summary>
	/// <param name="document">The document.</param>
	/// <param name="paths">The items' elements.</param>
	/// <returns>The groups, by the panel's path.</returns>
	private static IEnumerable<IGrouping<ElementPath, ElementPath>> ByPanel(DesignDocument document, IReadOnlyList<ElementPath> paths)
	{
		return paths.GroupBy(path => EditCommands.Wrapped(document, path).Parent());
	}

	/// <summary>
	/// Sets the alignment of an element in its space.
	/// </summary>
	/// <param name="document">The document.</param>
	/// <param name="path">The element.</param>
	/// <param name="arrangement">The alignment.</param>
	/// <returns>The document.</returns>
	private static DesignDocument Aligned(DesignDocument document, ElementPath path, Arrangement arrangement)
	{
		return arrangement switch
		{
			Arrangement.Left   => Alignments.SetAcross(document, path, ElementAlignment.Left).Document,
			Arrangement.Centre => Alignments.SetAcross(document, path, ElementAlignment.Centre).Document,
			Arrangement.Right  => Alignments.SetAcross(document, path, ElementAlignment.Right).Document,
			Arrangement.Fill   => Alignments.SetAcross(document, path, ElementAlignment.Fill).Document,
			Arrangement.Top    => Alignments.SetDown(document, path, VerticalAlignment.Top).Document,
			Arrangement.Middle => Alignments.SetDown(document, path, VerticalAlignment.Middle).Document,
			_                  => Alignments.SetDown(document, path, VerticalAlignment.Bottom).Document
		};
	}

	/// <summary>
	/// Aligns placed items to the box around them all, or one alone to its panel.
	/// </summary>
	/// <param name="document">The document.</param>
	/// <param name="items">The items' elements, in one panel.</param>
	/// <param name="boxes">Where they are.</param>
	/// <param name="arrangement">The alignment.</param>
	/// <param name="panel">The panel.</param>
	/// <returns>The document.</returns>
	private static DesignDocument Placed(DesignDocument document, ElementPath[] items, PlacedBox[] boxes, Arrangement arrangement, PlacedPanel panel)
	{
		if (items.Length == 1 && panel.Height is null && (arrangement is Arrangement.Middle or Arrangement.Bottom))
		{
			throw new InvalidOperationException(DesignerStrings.EditNoPanelHeight);
		}

		PlacedBox whole = items.Length > 1 ? PlacedBox.Around(boxes) : new PlacedBox(0, 0, panel.Width ?? boxes[0].Right, panel.Height ?? boxes[0].Bottom);

		for (int index = 0; index < items.Length; index++)
		{
			PlacedBox box = boxes[index];

			(double x, double y) = arrangement switch
			{
				Arrangement.Left   => (whole.X, box.Y),
				Arrangement.Centre => (whole.X + ((whole.Width - box.Width) / 2), box.Y),
				Arrangement.Right  => (whole.Right - box.Width, box.Y),
				Arrangement.Top    => (box.X, whole.Y),
				Arrangement.Middle => (box.X, whole.Y + ((whole.Height - box.Height) / 2)),
				_                  => (box.X, whole.Bottom - box.Height)
			};

			document = Arranging.At(document, items[index], box, x, y);
		}

		return document;
	}

	/// <summary>
	/// Gives placed items the same space between each and the next. The outside of them all stays where it is; items
	/// that don't fit in it side by side overlap by as much as each other.
	/// </summary>
	/// <param name="document">The document.</param>
	/// <param name="items">The items' elements, in one panel; fewer than three are left as they are.</param>
	/// <param name="boxes">Where they are.</param>
	/// <param name="across">Whether across, or down.</param>
	/// <returns>The document.</returns>
	private static DesignDocument Spaced(DesignDocument document, ElementPath[] items, PlacedBox[] boxes, bool across)
	{
		if (items.Length < 3)
		{
			return document;
		}

		(double next, double length) = PlacedBox.Around(boxes).Along(across);
		double space = (length - boxes.Sum(box => box.Along(across).Size)) / (items.Length - 1);

		foreach (int index in Enumerable.Range(0, items.Length).OrderBy(index => boxes[index].Along(across).Start).ThenBy(index => boxes[index].Along(across).Size))
		{
			PlacedBox box = boxes[index];
			document = Arranging.At(document, items[index], box, across ? next : box.X, across ? box.Y : next);
			next += box.Along(across).Size + space;
		}

		return document;
	}

	/// <summary>
	/// Makes placed items as wide as the widest, or as tall as the tallest. A fit-inside image keeps its proportions, so
	/// its other side follows.
	/// </summary>
	/// <param name="document">The document.</param>
	/// <param name="items">The items' elements, in one panel; one alone is left as it is.</param>
	/// <param name="boxes">Where they are.</param>
	/// <param name="across">Whether as wide, or as tall.</param>
	/// <returns>The document.</returns>
	private static DesignDocument Sized(DesignDocument document, ElementPath[] items, PlacedBox[] boxes, bool across)
	{
		double size = Math.Round(boxes.Max(box => box.Along(across).Size), 1);

		for (int index = 0; index < items.Length && items.Length > 1; index++)
		{
			ElementPath path = items[index];
			PlacedBox box = boxes[index];
			(PanelElement panel, int at) = Panels.PlacedItem(document, path)!.Value;

			if (Math.Abs(box.Along(across).Size - size) < 0.05)
			{
				continue;
			}

			double width = across ? size : box.Width;

			// What sizes the item inside it goes, so a height it has from there is kept as its own
			Length? height = !across ? Length.FromMillimeters(size)
				: panel.Items[at].Height ?? (EditCommands.SizedBy(document, path) is not null && box.Height > 0 ? Length.FromMillimeters(Math.Round(box.Height, 1)) : null);

			if (Panels.ProportionsOf(document.Get(path)) is double proportions)
			{
				width = across ? size : Math.Round(box.Width + ((size - box.Height) / proportions), 1);
				height = null;
			}

			document = EditCommands.SizeItem(document, path, Length.FromMillimeters(width), height).Document;
		}

		return document;
	}

	/// <summary>
	/// Puts a placed item at a place, to a tenth of a millimetre, as dragging and the arrow keys do.
	/// </summary>
	/// <param name="document">The document.</param>
	/// <param name="path">The item's element.</param>
	/// <param name="box">Where it is.</param>
	/// <param name="x">How far right it goes, in millimetres.</param>
	/// <param name="y">How far down.</param>
	/// <returns>The document; the same one where it's there already.</returns>
	private static DesignDocument At(DesignDocument document, ElementPath path, PlacedBox box, double x, double y)
	{
		x = x == box.X ? x : Math.Round(x, 1);
		y = y == box.Y ? y : Math.Round(y, 1);

		return x == box.X && y == box.Y ? document : EditCommands.PlaceItem(document, path, Length.FromMillimeters(x), Length.FromMillimeters(y)).Document;
	}
}
