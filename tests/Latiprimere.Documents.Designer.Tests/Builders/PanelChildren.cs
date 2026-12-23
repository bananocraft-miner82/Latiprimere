using Latiprimere.Documents.Elements;

namespace Latiprimere.Documents.Designer.Tests.Builders;

/// <summary>
/// Reads a panel's elements, for the tests' assertions, now its items hold them (ADR 0078, D1 as amended on 2026-12-20,
/// one Panel, with modes).
/// </summary>
internal static class PanelChildren
{
	/// <summary>
	/// Gets the elements a panel's items hold, in order.
	/// </summary>
	/// <param name="panel">The panel.</param>
	/// <returns>The elements.</returns>
	public static IReadOnlyList<DocumentElement> Children(this PanelElement panel)
	{
		ArgumentNullException.ThrowIfNull(panel);

		return [.. panel.Items.Select(item => item.Content)];
	}
}
