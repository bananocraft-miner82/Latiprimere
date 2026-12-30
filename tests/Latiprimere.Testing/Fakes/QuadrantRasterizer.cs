using Latiprimere.Rendering;

namespace Latiprimere.Testing.Fakes;

/// <summary>
/// A rasteriser that opens every PDF as a <see cref="QuadrantDocument"/> of the pages given, reading and keeping the
/// stream's bytes.
/// </summary>
public sealed class QuadrantRasterizer : IPdfRasterizer
{
	private readonly PageSize[] pages; // The pages each document opened has

	/// <summary>
	/// Initialises a new instance of the <see cref="QuadrantRasterizer"/> class.
	/// </summary>
	/// <param name="pages">The pages each document opened has.</param>
	public QuadrantRasterizer(params PageSize[] pages)
	{
		this.pages = pages;
	}

	/// <summary>Gets the last document opened.</summary>
	public QuadrantDocument? Opened { get; private set; }

	/// <summary>Gets the options the last document was opened with.</summary>
	public PdfOpenOptions? OpenOptions { get; private set; }

	/// <summary>Gets or sets a value indicating whether the documents opened refuse to render without smoothing.</summary>
	public bool RefusesSharpEdges { get; set; }

	/// <summary>Gets or sets what the documents opened tell each time a page's size is read, or
	/// <see langword="null"/>.</summary>
	public Action<int>? PageSizeRead { get; set; }

	/// <summary>Gets or sets what the documents opened tell before a band is rendered, or <see langword="null"/>.</summary>
	public Action<int>? Rendering { get; set; }

	/// <summary>Gets every document opened, in order.</summary>
	public List<QuadrantDocument> Documents { get; } = [];

	/// <inheritdoc/>
	public IRasterDocument Open(Stream content, PdfOpenOptions? options = null)
	{
		ArgumentNullException.ThrowIfNull(content);

		content.CopyTo(Stream.Null);
		this.OpenOptions = options;

		this.Opened = new QuadrantDocument(this.pages)
		{
			RefusesSharpEdges = this.RefusesSharpEdges,
			PageSizeRead = this.PageSizeRead,
			Rendering = this.Rendering
		};

		this.Documents.Add(this.Opened);

		return this.Opened;
	}
}
