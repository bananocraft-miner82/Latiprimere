namespace Latiprimere.Documents.Designer.Editing;

/// <summary>
/// How a property's value is edited.
/// </summary>
internal enum DesignPropertyKind
{
	/// <summary>As text, read back by the property, such as a length or a colour.</summary>
	Text = 0,

	/// <summary>As on or off.</summary>
	Boolean = 1,

	/// <summary>As one of a list of choices.</summary>
	Choice = 2,

	/// <summary>A button, which does something to the element.</summary>
	Action = 3,
}
