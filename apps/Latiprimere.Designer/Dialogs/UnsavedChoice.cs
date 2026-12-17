namespace Latiprimere.Designer.Dialogs;

/// <summary>
/// What to do with changes that aren't saved, before the document is closed.
/// </summary>
internal enum UnsavedChoice
{
	/// <summary>Stay, and keep the document open. First, so a dialog closed without a choice gives it.</summary>
	Cancel = 0,

	/// <summary>Save them, then go on.</summary>
	Save = 1,

	/// <summary>Lose them, and go on.</summary>
	Discard = 2,
}
