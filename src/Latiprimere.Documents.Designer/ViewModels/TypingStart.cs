namespace Latiprimere.Documents.Designer.ViewModels;

/// <summary>
/// Where typing in a text on the pages starts.
/// </summary>
internal enum TypingStart
{
	/// <summary>At its end.</summary>
	End,

	/// <summary>With all its words selected, so what's typed takes their place.</summary>
	All,

	/// <summary>Where it was clicked.</summary>
	Point
}
