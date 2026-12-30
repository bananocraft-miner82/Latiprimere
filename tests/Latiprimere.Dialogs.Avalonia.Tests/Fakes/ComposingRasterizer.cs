using Latiprimere.Rendering;
using Latiprimere.Testing.Fakes;

namespace Latiprimere.Dialogs.Avalonia.Tests.Fakes;

/// <summary>
/// A rasteriser that can also place pages on others, and notes what it was asked for.
/// </summary>
/// <param name="pages">The size of each page of any document.</param>
internal sealed class ComposingRasterizer(params PageSize[] pages) : IPdfRasterizer, IPdfComposer
{
	/// <summary>What it writes.</summary>
	public static readonly byte[] Composed = [7, 7, 7];

	/// <summary>The pages.</summary>
	private readonly QuadrantRasterizer rasterizer = new QuadrantRasterizer(pages);

	/// <summary>Gets what each new PDF was to have on its pages.</summary>
	public List<IReadOnlyList<PdfSheet>> Sheets { get; } = [];

	/// <summary>Gets the PDFs whose pages were to be placed.</summary>
	public List<byte[]> Documents { get; } = [];

	/// <summary>Gets how each was to be made.</summary>
	public List<PdfComposeOptions?> Options { get; } = [];

	/// <summary>Gets or sets what it fails with, or <see langword="null"/>.</summary>
	public Exception? Failure { get; set; }

	/// <inheritdoc/>
	public IRasterDocument Open(Stream content, PdfOpenOptions? options = null)
	{
		return this.rasterizer.Open(content, options);
	}

	/// <inheritdoc/>
	public void Compose(PrintContent document, IReadOnlyList<PdfSheet> sheets, Stream destination, PdfComposeOptions? options = null, CancellationToken cancellationToken = default)
	{
		if (this.Failure is not null)
		{
			throw this.Failure;
		}

		using MemoryStream copy = new MemoryStream();
		document.Content.CopyTo(copy);
		this.Documents.Add(copy.ToArray());
		this.Sheets.Add(sheets);
		this.Options.Add(options);
		destination.Write(ComposingRasterizer.Composed);
	}
}
