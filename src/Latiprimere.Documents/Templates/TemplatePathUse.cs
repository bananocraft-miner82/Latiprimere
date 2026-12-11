namespace Latiprimere.Documents.Templates;

/// <summary>
/// What a template uses a path for, which says what it must reach in the model (ADR 0079, T4).
/// </summary>
internal enum TemplatePathUse
{
	/// <summary>Text, or a barcode's data: a value.</summary>
	Text = 0,

	/// <summary>An image: an image's bytes.</summary>
	Image = 1,

	/// <summary>Repetition: a collection.</summary>
	Repeat = 2,

	/// <summary>A condition: anything.</summary>
	Condition = 3,
}
