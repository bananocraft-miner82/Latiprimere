namespace Latiprimere.Documents.Designer.Editing;

/// <summary>
/// Snaps a dragged item's edges to other items' edges and its centre to their centres, near enough, or else to a
/// millimetre grid (ADR 0081, D7, and as amended on 2026-12-26).
/// </summary>
internal static class Snapping
{
	/// <summary>How near an edge must be to snap to it, in millimetres.</summary>
	public const double Reach = 1.5;

	/// <summary>The grid, in millimetres.</summary>
	public const double Grid = 1;

	/// <summary>
	/// Snaps an item's start, so its start or its end meets an edge, its centre meets a centre, or its start is on the
	/// grid.
	/// </summary>
	/// <param name="start">Where it starts, in millimetres.</param>
	/// <param name="size">Its size, in millimetres, or 0 for none known.</param>
	/// <param name="edges">The edges to snap to, in millimetres.</param>
	/// <param name="centres">The centres to snap to, or <see langword="null"/> for none. An edge as near goes first.</param>
	/// <returns>The snapped start.</returns>
	public static double Start(double start, double size, IEnumerable<double> edges, IEnumerable<double>? centres = null)
	{
		ArgumentNullException.ThrowIfNull(edges);

		double best = Snapping.Reach;
		double? snapped = null;

		foreach (double edge in edges)
		{
			foreach (double candidate in size > 0 ? new[] { edge, edge - size } : new[] { edge })
			{
				double distance = Math.Abs(candidate - start);

				if (distance <= best)
				{
					best = distance;
					snapped = candidate;
				}
			}
		}

		foreach (double candidate in size > 0 && centres is not null ? centres.Select(centre => centre - (size / 2)) : [])
		{
			double distance = Math.Abs(candidate - start);

			if (distance < best)
			{
				best = distance;
				snapped = candidate;
			}
		}

		return snapped ?? (Math.Round(start / Snapping.Grid) * Snapping.Grid);
	}
}
