namespace Latiprimere.Rendering;

/// <summary>
/// Combines several PDFs into one, so several documents can print as one job (ADR 0087).
/// </summary>
/// <remarks>
/// <para>
/// Implemented by <c>Latiprimere.Rendering.Pdfium</c>'s <c>PdfiumRasterizer</c>. A print system finds it on the
/// <see cref="IPdfRasterizer"/> it is given; without one, a job of several documents other than raw data is refused.
/// </para>
/// <para>
/// Safe to use from several threads at once.
/// </para>
/// </remarks>
public interface IPdfCombiner
{
	/// <summary>
	/// Writes every page of each PDF, in order, into one PDF.
	/// </summary>
	/// <param name="documents">The PDFs, each with its password if it has one. Each is read from its stream's current
	/// position to its end.</param>
	/// <param name="destination">Where the combined PDF is written.</param>
	/// <param name="options">How to combine them, or <see langword="null"/> for <see cref="PdfCombineOptions.Default"/>.</param>
	/// <returns>The number of pages written, blank ones included.</returns>
	/// <exception cref="ArgumentNullException"><paramref name="documents"/> or <paramref name="destination"/> is
	/// <see langword="null"/>.</exception>
	/// <exception cref="ArgumentException"><paramref name="documents"/> is empty, holds <see langword="null"/>, or holds a
	/// document that isn't a PDF; or <paramref name="destination"/> can't be written.</exception>
	/// <exception cref="PrintException">A PDF couldn't be read, or has a hidden layer that would show in the combined one,
	/// or the combined one couldn't be written.</exception>
	int Combine(IReadOnlyList<PrintContent> documents, Stream destination, PdfCombineOptions? options = null);
}
