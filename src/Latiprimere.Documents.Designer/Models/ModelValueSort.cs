namespace Latiprimere.Documents.Designer.Models;

/// <summary>
/// What sort of value a model's property holds, so sample data can be made up for it (ADR 0081, D10).
/// </summary>
internal enum ModelValueSort
{
	/// <summary>Text, or anything else.</summary>
	Text = 0,

	/// <summary>A number.</summary>
	Number = 1,

	/// <summary>A date, with or without a time.</summary>
	Date = 2,

	/// <summary>A time of day or a duration.</summary>
	Time = 3,

	/// <summary>True or false.</summary>
	Boolean = 4,
}
