using Latiprimere.Documents.Designer.Editing;
using Latiprimere.Documents.Elements;

namespace Latiprimere.Documents.Designer.Canvas;

/// <summary>
/// Where a row's items are on a page, from where their elements landed, so the edges between them can be dragged
/// (ADR 0081, D7 as amended on 2026-12-19).
/// </summary>
internal static class RowItems
{
	/// <summary>
	/// Finds each of a row's items on a page: from where its element starts to where the next one's does, less the
	/// row's spacing, and the last to the row's right.
	/// </summary>
	/// <param name="row">The row.</param>
	/// <param name="path">Its path.</param>
	/// <param name="boxes">Where the page's elements landed.</param>
	/// <returns>Each item's left and width, in points, or <see langword="null"/> when the row or one of its items
	/// isn't on the page.</returns>
	public static IReadOnlyList<(double Left, double Width)>? On(PanelElement row, ElementPath path, IReadOnlyList<ElementBox> boxes)
	{
		ArgumentNullException.ThrowIfNull(row);
		ArgumentNullException.ThrowIfNull(path);
		ArgumentNullException.ThrowIfNull(boxes);

		if (row.Items.Count == 0 || boxes.FirstOrDefault(box => box.Path.Equals(path)) is not ElementBox whole)
		{
			return null;
		}

		double[] lefts = new double[row.Items.Count];

		for (int index = 0; index < lefts.Length; index++)
		{
			ElementPath item = path.Child(index);

			if (boxes.FirstOrDefault(box => box.Path.Equals(item)) is not ElementBox box)
			{
				return null;
			}

			lefts[index] = box.X;
		}

		double spacing = row.Spacing.Points;

		return lefts
			.Select((left, index) => (left, Math.Max(0, (index + 1 < lefts.Length ? lefts[index + 1] - spacing : whole.X + whole.Width) - left)))
			.ToList();
	}
}
