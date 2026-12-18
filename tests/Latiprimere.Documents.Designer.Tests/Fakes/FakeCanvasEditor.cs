using Latiprimere.Documents.Designer.Editing;
using Latiprimere.Documents.Designer.ViewModels;

namespace Latiprimere.Documents.Designer.Tests.Fakes;

/// <summary>
/// A canvas editor that records what the canvas asked of it.
/// </summary>
internal sealed class FakeCanvasEditor : ICanvasEditor
{
	/// <summary>Gets the element last chosen.</summary>
	public ElementPath? Chosen { get; private set; }

	/// <summary>Gets or sets what every element can have dragged.</summary>
	public CanvasHandles Handles { get; set; }

	/// <summary>Gets the edits asked for, in order.</summary>
	public List<string> Calls { get; } = new List<string>();

	/// <inheritdoc/>
	public void Choose(ElementPath path)
	{
		this.Chosen = path;
	}

	/// <inheritdoc/>
	public CanvasHandles HandlesOf(ElementPath path)
	{
		return this.Handles;
	}

	/// <inheritdoc/>
	public void Move(ElementPath path, double across, double down, bool snap)
	{
		this.Calls.Add(FormattableString.Invariant($"Move {path} {across:0.##} {down:0.##} {snap}"));
	}

	/// <inheritdoc/>
	public void Size(ElementPath path, double? width, double? height, bool snap)
	{
		this.Calls.Add(FormattableString.Invariant($"Size {path} {width:0.##} {height:0.##} {snap}"));
	}

	/// <inheritdoc/>
	public void MoveColumnEdge(ElementPath table, IReadOnlyList<double> widths, int edge, double by)
	{
		this.Calls.Add(FormattableString.Invariant($"Edge {table} {edge} {by:0.##}"));
	}

	/// <inheritdoc/>
	public void Reorder(ElementPath path, ElementPath into, int index, bool copy)
	{
		this.Calls.Add(FormattableString.Invariant($"Reorder {path} {into} {index} {copy}"));
	}
}
