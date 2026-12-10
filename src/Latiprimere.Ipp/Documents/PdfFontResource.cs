namespace Latiprimere.Ipp.Documents;

/// <summary>
/// A font a <see cref="PdfDocumentWriter"/>'s pages use: its resource name, and its object once a page has ended
/// with it.
/// </summary>
internal sealed class PdfFontResource
{
	/// <summary>
	/// Initialises a new instance of the <see cref="PdfFontResource"/> class.
	/// </summary>
	/// <param name="font">The font.</param>
	/// <param name="name">Its resource name, such as <c>F1</c>.</param>
	public PdfFontResource(PdfStandardFont font, string name)
	{
		this.Font = font;
		this.Name = name;
	}

	/// <summary>Gets the font.</summary>
	public PdfStandardFont Font { get; }

	/// <summary>Gets its resource name.</summary>
	public string Name { get; }

	/// <summary>Gets or sets its object's number, reserved when the first page using it ends.</summary>
	public int? Number { get; set; }
}
