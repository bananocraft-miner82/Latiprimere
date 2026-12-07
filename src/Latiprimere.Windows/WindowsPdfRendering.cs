namespace Latiprimere.Windows;

/// <summary>
/// Enumerates the ways PDFs, images and text are drawn through a Windows printer's driver
/// (<see cref="WindowsOptions.PdfRendering"/>).
/// </summary>
public enum WindowsPdfRendering
{
	/// <summary>
	/// Each page is rendered to pixels at the printer's resolution and drawn as a picture. Every driver prints it
	/// the same way, and <see cref="ColorMode.BiLevel"/> makes every dot black or white. The default.
	/// </summary>
	Raster = 0,

	/// <summary>
	/// Each page is drawn as text, shapes and images, for the driver to turn into what its printer takes. Jobs are
	/// drawn faster, with less memory, and are smaller for pages of shapes; text is drawn as outlines, so text-heavy
	/// jobs are larger. How a page looks depends on the driver. Needs a PDF rasteriser that can draw onto a device
	/// context, as <c>Latiprimere.Rendering.Pdfium</c>'s can; with one that can't, pages are drawn as
	/// <see cref="Raster"/>.
	/// </summary>
	Vector = 1,
}
