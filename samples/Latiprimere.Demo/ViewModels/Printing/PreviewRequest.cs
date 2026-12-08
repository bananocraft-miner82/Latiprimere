using System.Text;

namespace Latiprimere.Demo.ViewModels.Printing;

/// <summary>
/// What the preview shows: the document, and the options that change how it looks on paper.
/// </summary>
internal sealed record PreviewRequest
{
	/// <summary>Gets the kind of document.</summary>
	public required ContentKind Kind { get; init; }

	/// <summary>Gets a way to open the document's bytes, or null for typed text.</summary>
	public Func<Stream>? Open { get; init; }

	/// <summary>Gets the typed text, or null.</summary>
	public string? Text { get; init; }

	/// <summary>Gets the encoding a text file is read in.</summary>
	public Encoding Encoding { get; init; } = Encoding.UTF8;

	/// <summary>Gets a PDF's password, or null.</summary>
	public string? Password { get; init; }

	/// <summary>Gets the paper, or null when the printer's default isn't known.</summary>
	public MediaSize? Paper { get; init; }

	/// <summary>Gets the printer's capabilities, which give the paper's margins, or null.</summary>
	public PrinterCapabilities? Capabilities { get; init; }

	/// <summary>Gets the orientation chosen.</summary>
	public PageOrientation Orientation { get; init; }

	/// <summary>Gets the colour mode the job prints in.</summary>
	public ColorMode ColorMode { get; init; }

	/// <summary>Gets how an image or a PDF's pages are sized.</summary>
	public ScalingMode Scaling { get; init; }

	/// <summary>Gets a value indicating whether the job prints to the edge.</summary>
	public bool Borderless { get; init; }

	/// <summary>Gets the pages printed; empty for all.</summary>
	public IReadOnlyList<PageRange> PageRanges { get; init; } = [];
}
