using Latiprimere.Documents.Designer.Canvas;
using Latiprimere.Documents.Elements;

namespace Latiprimere.Documents.Designer.Editing;

/// <summary>
/// A panel with absolute positioning, with where its items are and how big, for them to line up with each other and
/// with it.
/// </summary>
/// <param name="Items">Each item's box, or <see langword="null"/> for one that fills the panel.</param>
/// <param name="Width">The panel's width in millimetres, or <see langword="null"/> where it isn't known.</param>
/// <param name="Height">Its height, or <see langword="null"/> where it isn't known, or is only that of what's in it,
/// so it has no bottom of its own.</param>
internal sealed record PlacedPanel(IReadOnlyList<PlacedBox?> Items, double? Width, double? Height)
{
	/// <summary>How near two edges are the same, in millimetres: places are kept to a tenth.</summary>
	private const double Same = 0.051;

	/// <summary>
	/// Reads a panel, its items' places from the design, and the sizes they have none of there from the pages.
	/// </summary>
	/// <param name="document">The document.</param>
	/// <param name="path">The panel.</param>
	/// <param name="pages">The document's pages as laid out, or none where they aren't known.</param>
	/// <returns>The panel.</returns>
	public static PlacedPanel Of(DesignDocument document, ElementPath path, IReadOnlyList<CanvasPage> pages)
	{
		ArgumentNullException.ThrowIfNull(document);
		ArgumentNullException.ThrowIfNull(path);
		ArgumentNullException.ThrowIfNull(pages);

		PanelElement panel = (PanelElement)document.Get(path);
		ElementBox? whole = null;
		ElementBox?[] found = new ElementBox?[panel.Items.Count];

		foreach (ElementBox box in pages.SelectMany(page => page.Boxes))
		{
			if (box.Path.Equals(path))
			{
				whole ??= box;
			}
			else if (!box.Path.IsRoot && box.Path.Parent().Equals(path))
			{
				found[box.Path.Indexes[^1]] ??= box;
			}
		}

		PlacedBox?[] items = panel.Items
			.Select((item, index) => item.Fill
				? (PlacedBox?)null
				: new PlacedBox(
					(item.X ?? Length.Zero).Millimeters,
					(item.Y ?? Length.Zero).Millimeters,
					Panels.PlacedWidthOf(item)?.Millimeters ?? PlacedPanel.Millimetres(found[index]?.Width) ?? 0,
					item.Height?.Millimeters ?? PlacedPanel.Millimetres(found[index]?.Height) ?? 0))
			.ToArray();

		double? height = PlacedPanel.Millimetres(whole?.Height);
		bool isOwn = EditCommands.SizedBy(document, path) is ElementPath sized && document.Get(sized) is SizeElement { Height: not null };
		double lowest = items.Max(item => item?.Bottom) ?? 0;

		return new PlacedPanel(items, PlacedPanel.Millimetres(whole?.Width), isOwn || height > lowest + PlacedPanel.Same ? height : null);
	}

	/// <summary>
	/// Gets the edges an item snaps to: the panel's, and the other items'.
	/// </summary>
	/// <param name="moving">The items moved, which aren't their own edges.</param>
	/// <param name="across">Whether the lefts and rights, or the tops and bottoms.</param>
	/// <returns>The edges, in millimetres.</returns>
	public IEnumerable<double> Edges(IReadOnlyCollection<int> moving, bool across)
	{
		return this.LinesUp(moving).SelectMany(box => PlacedPanel.EdgesOf(box, across));
	}

	/// <summary>
	/// Gets the centres an item snaps to: the panel's, and the other items'.
	/// </summary>
	/// <param name="moving">The items moved.</param>
	/// <param name="across">Whether across, or down.</param>
	/// <returns>The centres, in millimetres.</returns>
	public IEnumerable<double> Centres(IReadOnlyCollection<int> moving, bool across)
	{
		return this.LinesUp(moving).Select(box => box.Along(across)).Where(along => along.Size > 0).Select(along => along.Start + (along.Size / 2));
	}

	/// <summary>
	/// Gets the lines that show what a box lines up with, each as long as what's on it.
	/// </summary>
	/// <param name="box">The box.</param>
	/// <param name="moving">The items in it.</param>
	/// <param name="across">Whether the upright lines, for what lines up across, or the others.</param>
	/// <param name="start">Whether its left or top counts.</param>
	/// <param name="end">Whether its right or bottom does.</param>
	/// <returns>The lines, one at each place. Its centre is shown only against something neither of its edges lines up
	/// with, and only when both count.</returns>
	public IReadOnlyList<SnapGuide> Guides(PlacedBox box, IReadOnlyCollection<int> moving, bool across, bool start = true, bool end = true)
	{
		List<SnapGuide> guides = new List<SnapGuide>();
		(double from, double size) = box.Along(across);
		(double side, double length) = box.Along(!across);

		foreach (PlacedBox other in this.LinesUp(moving))
		{
			(double otherFrom, double otherSize) = other.Along(across);
			List<double> at = PlacedPanel.EdgesOf(other, across).Where(edge => (start && isAt(edge, from)) || (end && size > 0 && isAt(edge, from + size))).ToList();

			if (at.Count == 0 && start && end && size > 0 && otherSize > 0 && isAt(otherFrom + (otherSize / 2), from + (size / 2)))
			{
				at.Add(otherFrom + (otherSize / 2));
			}

			(double otherSide, double otherLength) = other.Along(!across);

			foreach (double line in at)
			{
				SnapGuide guide = new SnapGuide(across, line, Math.Min(side, otherSide), Math.Max(side + length, otherSide + otherLength));
				int same = guides.FindIndex(shown => isAt(shown.At, line));

				if (same < 0)
				{
					guides.Add(guide);
				}
				else
				{
					guides[same] = guides[same] with { From = Math.Min(guides[same].From, guide.From), To = Math.Max(guides[same].To, guide.To) };
				}
			}
		}

		return guides;

		static bool isAt(double one, double other)
		{
			return Math.Abs(one - other) < PlacedPanel.Same;
		}
	}

	/// <summary>
	/// Gets a box's edges one way.
	/// </summary>
	/// <param name="box">The box.</param>
	/// <param name="across">Whether across, or down.</param>
	/// <returns>Where it starts, and where it ends if its size is known.</returns>
	private static double[] EdgesOf(PlacedBox box, bool across)
	{
		(double start, double size) = box.Along(across);

		return size > 0 ? [start, start + size] : [start];
	}

	/// <summary>
	/// Reads a length laid out.
	/// </summary>
	/// <param name="points">The length, in points.</param>
	/// <returns>It in millimetres.</returns>
	private static double? Millimetres(double? points)
	{
		return points is double value ? Length.FromPoints(value).Millimeters : null;
	}

	/// <summary>
	/// Gets what an item can line up with: the panel, and the items that stay.
	/// </summary>
	/// <param name="moving">The items moved.</param>
	/// <returns>Their boxes.</returns>
	private IEnumerable<PlacedBox> LinesUp(IReadOnlyCollection<int> moving)
	{
		return this.Items
			.Where((_, index) => !moving.Contains(index))
			.OfType<PlacedBox>()
			.Prepend(new PlacedBox(0, 0, this.Width ?? 0, this.Height ?? 0));
	}
}
