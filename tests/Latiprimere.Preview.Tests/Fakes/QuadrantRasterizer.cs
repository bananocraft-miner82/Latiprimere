using Latiprimere.Rendering;

namespace Latiprimere.Preview.Tests.Fakes;

/// <summary>
/// A rasteriser that opens every PDF as a <see cref="QuadrantDocument"/> of the pages given, reading and keeping the
/// stream's bytes.
/// </summary>
internal sealed class QuadrantRasterizer : IPdfRasterizer
{
	private readonly PageSize[] pages; // The pages each document opened has

	/// <summary>
	/// Initialises a new instance of the <see cref="QuadrantRasterizer"/> class.
	/// </summary>
	/// <param name="pages">The pages each document opened has.</param>
	internal QuadrantRasterizer(params PageSize[] pages)
	{
		this.pages = pages;
	}

	/// <summary>Gets the last document opened.</summary>
	internal QuadrantDocument? Opened { get; private set; }

	/// <summary>Gets the options the last document was opened with.</summary>
	internal PdfOpenOptions? OpenOptions { get; private set; }

	/// <summary>Gets or sets a value indicating whether the documents opened refuse to render without smoothing.</summary>
	internal bool RefusesSharpEdges { get; set; }

	/// <summary>Gets or sets what the documents opened tell each time a page's size is read, or
	/// <see langword="null"/>.</summary>
	internal Action<int>? PageSizeRead { get; set; }

	/// <inheritdoc/>
	public IRasterDocument Open(Stream content, PdfOpenOptions? options = null)
	{
		ArgumentNullException.ThrowIfNull(content);

		content.CopyTo(Stream.Null);
		this.OpenOptions = options;
		this.Opened = new QuadrantDocument(this.pages) { RefusesSharpEdges = this.RefusesSharpEdges, PageSizeRead = this.PageSizeRead };

		return this.Opened;
	}
}
