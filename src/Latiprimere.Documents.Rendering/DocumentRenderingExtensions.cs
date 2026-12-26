using Latiprimere.Documents.Commands;
using Latiprimere.Documents.Rendering.Resources;
using Latiprimere.Rendering;

namespace Latiprimere.Documents.Rendering;

/// <summary>
/// Makes documents into what label and receipt printers print, rendered in the printer's own dots (ADR 0090).
/// </summary>
public static class DocumentRenderingExtensions
{
	/// <summary>
	/// Makes a document into ZPL labels, one for each page, for Zebra label printers and those that emulate them. Each is
	/// the size of the page and has it as an image: text, lines and barcodes as black dots, every module of a barcode the
	/// same whole number of them.
	/// </summary>
	/// <remarks>
	/// <para>
	/// Print them with <see cref="ZplLabel.Combine(IEnumerable{ZplLabel}, int)"/>, or add to one first, such as with
	/// <see cref="ZplLabel.Raw"/>. A landscape page is turned a quarter turn, so it prints along the label; a page whose
	/// size is wider than it is tall isn't, as it is taken to be the label's. On a roll, each label is as long as its page.
	/// </para>
	/// <para>
	/// Grey text and lines print black, and areas lighter than half grey don't print. A barcode without a width of its
	/// own is as large as fits its space in whole dots, so it can be a little smaller than in the document's PDF.
	/// </para>
	/// </remarks>
	/// <param name="document">The document. From a template, build it first.</param>
	/// <param name="rasterizer">Renders its pages, such as <c>PdfiumRasterizer</c>.</param>
	/// <param name="settings">The printer's resolution, how the images are written and the label's origin, but no size;
	/// <see langword="null"/> for <see cref="ZplLabelSettings.Default"/>, 203 dpi.</param>
	/// <param name="options">How the document's images become dots; <see langword="null"/> for
	/// <see cref="DocumentRasterOptions.Default"/>.</param>
	/// <returns>The labels, in the pages' order.</returns>
	/// <exception cref="ArgumentNullException"><paramref name="document"/> or <paramref name="rasterizer"/> is
	/// <see langword="null"/>.</exception>
	/// <exception cref="ArgumentException"><paramref name="settings"/> has a width or a length, an element is out of
	/// range, or text can't be printed.</exception>
	/// <exception cref="ArgumentOutOfRangeException">A setting is out of range, or at its resolution a page would be over
	/// 32,000 dots wide or long, or over 64 million in all.</exception>
	/// <exception cref="DocumentLayoutException">Something can't be placed on any page, or a barcode's modules would be
	/// less than a dot wide.</exception>
	/// <exception cref="PrintException">The rasteriser couldn't render a page.</exception>
	public static IReadOnlyList<ZplLabel> ToZplLabels(this Document document, IPdfRasterizer rasterizer, ZplLabelSettings? settings = null, DocumentRasterOptions? options = null)
	{
		ArgumentNullException.ThrowIfNull(document);
		ArgumentNullException.ThrowIfNull(rasterizer);

		settings ??= ZplLabelSettings.Default;
		options ??= DocumentRasterOptions.Default;

		if (settings.WidthDots is not null || settings.LengthDots is not null || settings.WidthMillimeters is not null || settings.LengthMillimeters is not null)
		{
			throw new ArgumentException(ExceptionMessages.LabelSizeGiven, nameof(settings));
		}

		// Checks the resolution, before anything is worked out from it
		_ = new ZplLabel(settings);

		DotLayout layout = DocumentRasterizer.LayOut(document, settings.Dpi);
		bool isTurned = document.Page.IsLandscape;

		// Made first, which checks their sizes before anything is rendered
		List<ZplLabel> labels = layout.Heights
			.Select(height => new ZplLabel(settings with { WidthDots = isTurned ? height : layout.Width, LengthDots = isTurned ? layout.Width : height }))
			.ToList();

		foreach ((ZplLabel label, MonochromeImage page) in labels.Zip(DocumentRasterizer.Render(layout, rasterizer, DocumentRenderingExtensions.GetRotation(document), options)))
		{
			if (PrintedArea.Find(page) is PrintedArea printed)
			{
				label.Image(printed.Left, printed.Top, printed.Image);
			}
		}

		return labels;
	}

	/// <summary>
	/// Makes a document into an ESC/POS receipt, for receipt printers: its pages one after another, each an image of the
	/// page's text, lines and barcodes as black dots, every module of a barcode the same whole number of them.
	/// </summary>
	/// <remarks>
	/// <para>
	/// The receipt can be added to, such as with <see cref="EscPosReceipt.Cut"/> and
	/// <see cref="EscPosReceipt.OpenCashDrawer"/>, before it is printed. Lay the document out on
	/// <see cref="PageSettings.ForRoll"/>, so that the paper is as long as what is on it; a page of a fixed size is fed
	/// whole, its blank end included.
	/// </para>
	/// <para>
	/// The page is as wide as the paper, and the printer prints the middle of it, <see cref="EscPosSettings.PaperWidthDots"/>
	/// wide, so side margins narrower than what it leaves are refused where something is printed in them. A landscape page
	/// is turned a quarter turn.
	/// </para>
	/// <para>
	/// Grey text and lines print black, and areas lighter than half grey don't print. The image isn't compressed, which
	/// ESC/POS has no command for, so a long receipt takes a while over a serial cable.
	/// </para>
	/// </remarks>
	/// <param name="document">The document. From a template, build it first.</param>
	/// <param name="rasterizer">Renders its pages, such as <c>PdfiumRasterizer</c>.</param>
	/// <param name="settings">The printer's resolution and the dots it prints across the paper, with the rest for text
	/// added after; <see langword="null"/> for <see cref="EscPosSettings.Default"/>, 576 dots at 203 dpi.</param>
	/// <param name="options">How the document's images become dots; <see langword="null"/> for
	/// <see cref="DocumentRasterOptions.Default"/>.</param>
	/// <returns>The receipt.</returns>
	/// <exception cref="ArgumentNullException"><paramref name="document"/> or <paramref name="rasterizer"/> is
	/// <see langword="null"/>.</exception>
	/// <exception cref="ArgumentException">An element is out of range, text can't be printed, or the settings' replacement
	/// character isn't in the code page.</exception>
	/// <exception cref="ArgumentOutOfRangeException">A setting is out of range, or at its resolution a page would be over
	/// 64 million dots.</exception>
	/// <exception cref="DocumentLayoutException">Something can't be placed on any page, a barcode's modules would be less
	/// than a dot wide, or something is outside what the printer prints across the paper.</exception>
	/// <exception cref="PrintException">The rasteriser couldn't render a page.</exception>
	public static EscPosReceipt ToEscPosReceipt(this Document document, IPdfRasterizer rasterizer, EscPosSettings? settings = null, DocumentRasterOptions? options = null)
	{
		ArgumentNullException.ThrowIfNull(document);
		ArgumentNullException.ThrowIfNull(rasterizer);

		// Checks the settings, before anything is worked out from them
		EscPosReceipt receipt = new EscPosReceipt(settings);
		DotLayout layout = DocumentRasterizer.LayOut(document, receipt.Settings.Dpi);
		int number = 1;

		foreach (MonochromeImage page in DocumentRasterizer.Render(layout, rasterizer, DocumentRenderingExtensions.GetRotation(document), options ?? DocumentRasterOptions.Default))
		{
			receipt.Image(ReceiptPaper.Take(page, number++, receipt.Settings.PaperWidthDots));
		}

		return receipt;
	}

	/// <summary>
	/// Gets how far a document's pages are turned: landscape ones as network printers' are, for paper fed short side
	/// first (ADR 0067).
	/// </summary>
	private static RasterRotation GetRotation(Document document)
	{
		return document.Page.IsLandscape ? RasterRotation.Counterclockwise90 : RasterRotation.None;
	}
}
