namespace Latiprimere.Rendering;

/// <summary>
/// An opened document that can also draw its pages straight onto a Windows device context, as text, shapes and
/// images rather than one picture of the page.
/// </summary>
/// <remarks>
/// <para>
/// An <see cref="IRasterDocument"/> may implement this as well. The Windows print system uses it when
/// <c>WindowsOptions.PdfRendering</c> is <c>WindowsPdfRendering.Vector</c>, so a driver is given the page's drawing
/// rather than bands of pixels; with a document that doesn't implement it, pages are drawn as pixels.
/// </para>
/// <para>
/// What the driver makes of the drawing is its own: text may be drawn as outlines, content it can't draw, such as
/// transparency, as images, and a printer that prints dots, such as a label printer, still receives dots.
/// </para>
/// <para>
/// A page can't be stopped part way, so a page that takes long to draw holds up the job, however long it takes.
/// Use drawing for PDFs from sources you trust.
/// </para>
/// </remarks>
public interface IPdfPageDrawer
{
	/// <summary>
	/// Draws a page into a rectangle of a device context, between the device context's <c>StartPage</c> and
	/// <c>EndPage</c>.
	/// </summary>
	/// <param name="pageIndex">The zero-based page index.</param>
	/// <param name="deviceContext">The Windows device context (an <c>HDC</c>) to draw on.</param>
	/// <param name="x">The left of the rectangle, in device units.</param>
	/// <param name="y">The top of the rectangle, in device units.</param>
	/// <param name="width">The rectangle's width, in device units: the page's width once turned.</param>
	/// <param name="height">The rectangle's height, in device units: the page's height once turned.</param>
	/// <param name="rotation">How far to turn the page, clockwise, as it is drawn.</param>
	/// <param name="grayscale">Whether to draw in shades of grey, for a page printed in black and white on a driver
	/// that may ignore its own monochrome setting.</param>
	/// <exception cref="ArgumentOutOfRangeException"><paramref name="pageIndex"/>, the rectangle or
	/// <paramref name="rotation"/> is invalid.</exception>
	/// <exception cref="ArgumentException"><paramref name="deviceContext"/> is zero.</exception>
	/// <exception cref="ObjectDisposedException">The document has been disposed.</exception>
	/// <exception cref="PlatformNotSupportedException">Not on Windows.</exception>
	/// <exception cref="PrintException">The page can't be loaded.</exception>
	/// <remarks>
	/// Content the document can't draw is left out rather than failing the page, as drawing reports no errors once
	/// the page is loaded.
	/// </remarks>
	void DrawPage(int pageIndex, nint deviceContext, int x, int y, int width, int height, RasterRotation rotation, bool grayscale);
}
