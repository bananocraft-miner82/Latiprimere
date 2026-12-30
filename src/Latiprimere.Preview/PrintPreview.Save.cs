using Latiprimere.Rendering;

namespace Latiprimere.Preview;

/// <summary>
/// Making the PDF a print dialog's Save with selected print settings saves: the pages that print, each as the preview
/// shows it (ADR 0098, D2).
/// </summary>
/// <remarks>
/// Internal, for Latiprimere's own dialogs, as <see cref="StandardPdf"/> is.
/// </remarks>
public sealed partial class PrintPreview
{
	/// <summary>
	/// Gets a value indicating whether the rasteriser can place pages on others, which <see cref="MakePdfAsync"/> needs.
	/// </summary>
	internal bool CanMakePdf
	{
		get
		{
			return this.rasterizer is IPdfComposer;
		}
	}

	/// <summary>
	/// Makes the PDF in memory, off the caller's thread. Text stays text, and what a page hasn't got on paper, such as
	/// links and bookmarks, is left out. A sheet whose pages lie on their side is turned so they are upright.
	/// </summary>
	/// <param name="content">The document. Its stream is read from its position to its end.</param>
	/// <param name="options">How it is to be printed. What only a printer can do, such as copies, has no effect.</param>
	/// <param name="capabilities">The printer's capabilities, as for a preview.</param>
	/// <param name="cancellationToken">Cancels it.</param>
	/// <returns>The PDF, from its start. The caller disposes the stream.</returns>
	/// <exception cref="ArgumentException">Neither the options nor the capabilities give the paper, or the page ranges
	/// select no page.</exception>
	/// <exception cref="InvalidOperationException"><see cref="CanMakePdf"/> is false.</exception>
	/// <exception cref="NotSupportedException">The content is raw data, or text with a character that can't be shown
	/// without an embedded font.</exception>
	/// <exception cref="PrintException">The content can't be read, or the PDF can't be made of it.</exception>
	/// <exception cref="OperationCanceledException">The token was cancelled.</exception>
	internal Task<MemoryStream> MakePdfAsync(PrintContent content, PrintOptions options, PrinterCapabilities? capabilities, CancellationToken cancellationToken)
	{
		ArgumentNullException.ThrowIfNull(content);
		ArgumentNullException.ThrowIfNull(options);

		if (this.rasterizer is not IPdfComposer composer)
		{
			throw new InvalidOperationException();
		}

		PrintPreview.CheckFormat(content.Format);
		MediaSize paper = PrintPreview.FindPaper(options, capabilities);

		return Task.Run(() => this.MakePdf(composer, content, options, capabilities, paper, cancellationToken), cancellationToken);
	}

	/// <summary>
	/// Makes the PDF.
	/// </summary>
	/// <param name="composer">Places the pages.</param>
	/// <param name="content">The document.</param>
	/// <param name="options">The job's options.</param>
	/// <param name="capabilities">The printer's capabilities, or <see langword="null"/>.</param>
	/// <param name="paper">The paper.</param>
	/// <param name="cancellationToken">Cancels it.</param>
	/// <returns>The PDF, from its start.</returns>
	private MemoryStream MakePdf(IPdfComposer composer, PrintContent content, PrintOptions options, PrinterCapabilities? capabilities, MediaSize paper, CancellationToken cancellationToken)
	{
		cancellationToken.ThrowIfCancellationRequested();

		// Read twice, once for the layout and once for the pages, and a document's stream may only be read once
		using MemoryStream pdf = content.Format == DocumentFormat.Pdf
			? PrintPreview.Copy(content.Content)
			: PrintPreview.LayOut(content, options, capabilities, paper);

		List<PdfSheet> sheets;
		PdfComposeOptions composeOptions;

		using (PreviewDocument preview = this.Open(pdf, content.Format, content.Password, options, capabilities, paper, cancellationToken))
		{
			sheets = [.. Enumerable.Range(0, preview.PageCount).Where(preview.IsPrinted).Select(preview.GetSheet).Select(UprightSheet.Turn)];
			composeOptions = new PdfComposeOptions { IsGrayscale = preview.PixelFormat == RasterPixelFormat.Gray8 };
		}

		pdf.Position = 0;
		MemoryStream made = new MemoryStream();

		try
		{
			PrintContent pages = content.Password is string password ? PrintContent.FromPdf(pdf, password) : PrintContent.FromPdf(pdf);
			composer.Compose(pages, sheets, made, composeOptions, cancellationToken);
			made.Position = 0;

			return made;
		}
		catch
		{
			made.Dispose();

			throw;
		}
	}

	/// <summary>
	/// Reads a stream into memory.
	/// </summary>
	/// <param name="stream">The stream.</param>
	/// <returns>What was in it, from its start.</returns>
	private static MemoryStream Copy(Stream stream)
	{
		MemoryStream copy = new MemoryStream();

		try
		{
			stream.CopyTo(copy);
			copy.Position = 0;

			return copy;
		}
		catch
		{
			copy.Dispose();

			throw;
		}
	}
}
