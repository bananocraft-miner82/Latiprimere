namespace Latiprimere.Scanning.Dialogs.Avalonia.Pages;

/// <summary>
/// The edges of the frame around what is kept of a page: one, or the two that meet in a corner.
/// </summary>
[Flags]
internal enum PageEdges
{
	/// <summary>None.</summary>
	None = 0,

	/// <summary>The left one.</summary>
	Left = 1,

	/// <summary>The top one.</summary>
	Top = 2,

	/// <summary>The right one.</summary>
	Right = 4,

	/// <summary>The bottom one.</summary>
	Bottom = 8
}
