namespace Latiprimere.Documents.Designer.Editing;

/// <summary>
/// Where an element dropped on another in the outline goes.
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
