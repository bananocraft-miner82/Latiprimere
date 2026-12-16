namespace Latiprimere.Documents.Designer.Editing;

/// <summary>
/// Where an element goes against another: dropped on it in the outline or on the canvas, or inserted from the menu.
/// </summary>
internal enum DropPosition
{
	/// <summary>Before it, in its container.</summary>
	Before = 0,

	/// <summary>Into it, last, when it's a container of a list.</summary>
	Into = 1,

	/// <summary>After it, in its container.</summary>
	After = 2,
}
