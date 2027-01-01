namespace Latiprimere.Rendering;

/// <summary>
/// Makes a new PDF whose pages have pages of another PDF placed on them, such as two side by side, as text and shapes
/// rather than as pictures (ADR 0098).
/// </summary>
/// <remarks>
/// <para>
/// Implemented by <c>Latiprimere.Rendering.Pdfium</c>'s <c>PdfiumRasterizer</c>. The print dialog finds it on the
/// <see cref="IPdfRasterizer"/> of its preview; without one, it can't save a PDF with the print settings chosen.
/// </para>
/// <para>
/// Safe to use from several threads at once.
/// </para>
/// </remarks>
public interface IPdfComposer
{
	/// <summary>
	/// Writes a PDF with a page for each sheet. Annotations and filled-in form fields become part of the page. Links,
	/// bookmarks, the title, the form itself, tags for accessibility and the password aren't kept.
	/// </summary>
	/// <param name="document">The PDF whose pages are placed, with its password if it has one. One that opens without a
	/// password but is protected against changes or copying is refused, as the new one wouldn't be. It is read from its
	/// stream's current position to its end.</param>
	/// <param name="sheets">The new PDF's pages, in order. A page of the document can be on any number of them.</param>
	/// <param name="destination">Where the new PDF is written, once all of it is made.</param>
	/// <param name="options">How to make it, or <see langword="null"/> for <see cref="PdfComposeOptions.Default"/>.</param>
	/// <param name="cancellationToken">Cancels it, before anything is written.</param>
	/// <exception cref="ArgumentNullException"><paramref name="document"/>, <paramref name="sheets"/> or
	/// <paramref name="destination"/> is <see langword="null"/>.</exception>
	/// <exception cref="ArgumentException"><paramref name="document"/> isn't a PDF; <paramref name="sheets"/> is empty,
	/// holds <see langword="null"/>, a size that isn't more than zero or a page the document hasn't got; or
	/// <paramref name="destination"/> can't be written.</exception>
	/// <exception cref="PrintException">The PDF couldn't be read, or the new one couldn't be made; or the PDF is protected
	/// and its password isn't given, or has a hidden layer that would show in the new one.</exception>
	/// <exception cref="OperationCanceledException">The token was cancelled.</exception>
	void Compose
	(
		PrintContent            document,
		IReadOnlyList<PdfSheet> sheets,
		Stream                  destination,
		PdfComposeOptions?      options = null,
		CancellationToken       cancellationToken = default
	);
}
