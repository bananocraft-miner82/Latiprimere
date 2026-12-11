using System.Text;

namespace Latiprimere.Ipp.Documents;

/// <summary>
/// What a page of a <see cref="PdfDocumentWriter"/> holds until it ends: its size, its content's operators, the
/// resources they name, and the state its operators must leave balanced.
/// </summary>
internal sealed class PdfPageContent
{
	/// <summary>
	/// Initialises a new instance of the <see cref="PdfPageContent"/> class.
	/// </summary>
	/// <param name="width">The page's width in points.</param>
	/// <param name="height">Its height in points.</param>
	public PdfPageContent(double width, double height)
	{
		this.Width = width;
		this.Height = height;
	}

	/// <summary>Gets the page's width in points.</summary>
	public double Width { get; }

	/// <summary>Gets its height in points.</summary>
	public double Height { get; }

	/// <summary>Gets its content stream's operators so far.</summary>
	public StringBuilder Content { get; } = new StringBuilder();

	/// <summary>Gets the images it draws, by resource name and object number.</summary>
	public List<(string Name, int Number)> Images { get; } = new List<(string Name, int Number)>();

	/// <summary>Gets the fonts it sets text in, in the order it first uses them.</summary>
	public List<PdfFontResource> Fonts { get; } = new List<PdfFontResource>();

	/// <summary>Gets or sets how many graphics states it has saved and not yet restored.</summary>
	public int SavedStates { get; set; }

	/// <summary>Gets or sets a value indicating whether a path is being built, and not yet painted or ended.</summary>
	public bool IsPathOpen { get; set; }
}
