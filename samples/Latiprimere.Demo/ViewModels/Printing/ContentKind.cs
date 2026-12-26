namespace Latiprimere.Demo.ViewModels.Printing;

/// <summary>
/// What kind of document is printed, one for each of <see cref="PrintContent"/>'s factories.
/// </summary>
internal enum ContentKind
{
	/// <summary>A PDF, with <see cref="PrintContent.FromPdf(Stream)"/> or with its password.</summary>
	Pdf = 0,

	/// <summary>A JPEG image, with <see cref="PrintContent.FromJpeg"/>.</summary>
	Jpeg = 1,

	/// <summary>A PNG image, with <see cref="PrintContent.FromPng"/>.</summary>
	Png = 2,

	/// <summary>Plain text, from a file or typed, with <see cref="PrintContent.FromText(string)"/> or its stream form.</summary>
	Text = 3,

	/// <summary>Raw printer language, with <see cref="PrintContent.FromRaw"/>.</summary>
	Raw = 4,

	/// <summary>A document laid out with Latiprimere.Documents, a sample or a template filled from JSON, printed as PDF,
	/// or as ZPL or ESC/POS.</summary>
	Document = 5,
}
