using Latiprimere.Documents.Designer.Canvas;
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
	public bool Open(ElementPath path, int copy, (int Page, double X, double Y)? at)
	{
		this.Calls.Add("Open " + path + " " + copy);

		return true;
	}

	/// <inheritdoc/>
	public void ChooseCell(ElementPath content)
	{
		this.Calls.Add("ChooseCell " + content);
	}

	/// <inheritdoc/>
	public void Toggle(ElementPath path)
	{
		this.Calls.Add("Toggle " + path);
	}

	/// <inheritdoc/>
	public void ChooseAll(IReadOnlyList<ElementPath> paths, bool add)
	{
		this.Calls.Add(FormattableString.Invariant($"ChooseAll {string.Join(" ", paths)} {add}"));
	}

	/// <inheritdoc/>
	public ElementPath? ToAdd(ElementPath innermost)
	{
		return innermost;
	}

	/// <inheritdoc/>
	public bool IsPart(ElementPath path)
	{
		return path.IsRoot;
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
	public CanvasPreview? PreviewMove(ElementPath path, double across, double down)
	{
		return null;
	}

	/// <inheritdoc/>
	public CanvasPreview? PreviewSize(ElementPath path, double? width, double? height, double left, double top)
	{
		return null;
	}

	/// <inheritdoc/>
	public void Size(ElementPath path, double? width, double? height, bool snap, double left = 0, double top = 0)
	{
		this.Calls.Add(left == 0 && top == 0
			? FormattableString.Invariant($"Size {path} {width:0.##} {height:0.##} {snap}")
			: FormattableString.Invariant($"Size {path} {width:0.##} {height:0.##} {snap} from {left:0.##} {top:0.##}"));
	}

	/// <inheritdoc/>
	public ElementPath SizedBy(ElementPath path)
	{
		return path;
	}

	/// <inheritdoc/>
	public bool Unsize(ElementPath path, bool width, bool height)
	{
		this.Calls.Add(FormattableString.Invariant($"Unsize {path} {width} {height}"));

		return true;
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

	/// <inheritdoc/>
	public (CanvasLanding? Landing, string? Why) LandingAt(ElementPath path, CanvasDropTarget target, (int Page, double X, double Y) from, bool copying, bool snap)
	{
		return (null, this.Refusal);
	}

	/// <inheritdoc/>
	public void Land(CanvasLanding landing)
	{
		this.Calls.Add("Land");
	}

	/// <summary>Gets or sets the kind of the tile picked up.</summary>
	public NewElementSource? Held { get; set; }

	/// <summary>Gets or sets why a new element can't go anywhere, or <see langword="null"/>.</summary>
	public string? Refusal { get; set; }

	/// <inheritdoc/>
	public void PutDown()
	{
		this.Held = null;
		this.Calls.Add("PutDown");
	}

	/// <inheritdoc/>
	public string? WhyNotNew(NewElementSource source, CanvasDropTarget target)
	{
		return this.Refusal;
	}

	/// <inheritdoc/>
	public bool PlaceNew(NewElementSource source, CanvasDropTarget target, bool snap, DocumentImage? picture = null)
	{
		this.Calls.Add(FormattableString.Invariant($"PlaceNew {source.Kind} {target.Into} {target.Index} {target.Kind} {snap}{(picture is null ? string.Empty : " with a picture")}"));

		return true;
	}
}
