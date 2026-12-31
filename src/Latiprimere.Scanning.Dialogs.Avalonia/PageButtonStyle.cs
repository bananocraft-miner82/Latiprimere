namespace Latiprimere.Scanning.Dialogs.Avalonia;

/// <summary>
/// What is on the buttons under a page in the scan dialog, which turn, adjust, move and delete it.
/// </summary>
public enum PageButtonStyle
{
	/// <summary>Icons, which leave more room for the page. What each does is in its tooltip, and a screen reader says it.</summary>
	Icons = 0,

	/// <summary>Words. Their keys are in the tooltips.</summary>
	Text = 1
}
