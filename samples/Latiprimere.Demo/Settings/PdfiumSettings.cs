using Latiprimere.Rendering.Pdfium;

namespace Latiprimere.Demo.Settings;

/// <summary>
/// The demo's settings for PDFium: every property of <see cref="PdfiumOptions"/>.
/// </summary>
/// <remarks>
/// The properties have setters for the JSON reader, as <see cref="PrintSystemSettings"/> explains.
/// </remarks>
internal sealed record PdfiumSettings
{
	/// <summary>Gets or sets the longest PDF opened, in bytes.</summary>
	public int MaxDocumentBytes { get; set; } = PdfiumOptions.DefaultMaxDocumentBytes;

	/// <summary>Gets or sets the most memory the PDFs open at once may hold together, in bytes, or null for no limit.</summary>
	public long? MaxOpenDocumentBytes { get; set; }

	/// <summary>Gets or sets the longest a band of a page may take to render.</summary>
	public TimeSpan RenderTimeout { get; set; } = PdfiumOptions.DefaultRenderTimeout;
}
