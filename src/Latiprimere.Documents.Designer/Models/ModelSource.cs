namespace Latiprimere.Documents.Designer.Models;

/// <summary>
/// Where the designer's model came from (ADR 0081, D9).
/// </summary>
internal enum ModelSource
{
	/// <summary>The paths the template's placeholders already use, as nothing else was given.</summary>
	Template = 0,

	/// <summary>A JSON file of sample data, whose shape gives the paths.</summary>
	Sample = 1,

	/// <summary>A model description, an <c>.lpdm</c> file the source generator writes.</summary>
	Description = 2,

	/// <summary>A <c>DocumentModelType</c> from the application the designer is in.</summary>
	Type = 3,
}
