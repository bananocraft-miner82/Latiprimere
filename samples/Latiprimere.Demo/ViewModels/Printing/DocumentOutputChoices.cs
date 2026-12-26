using Latiprimere.Demo.Resources;
using Latiprimere.Documents;
using Latiprimere.Documents.Commands;
using Latiprimere.Documents.Rendering;
using Latiprimere.Rendering;

namespace Latiprimere.Demo.ViewModels.Printing;

/// <summary>
/// What a document laid out with Latiprimere.Documents is sent as: the PDF it writes, or ZPL labels or an ESC/POS receipt
/// made with Latiprimere.Documents.Rendering (ADR 0090), for the common printers of each. Each choice's value is the
/// builder's settings, or null for PDF.
/// </summary>
internal static class DocumentOutputChoices
{
	private const int FeedLines = 4; // Past the cutter, before the receipt is cut

	/// <summary>Gets the choices, PDF first.</summary>
	public static IReadOnlyList<OptionChoice> All { get; } =
	[
		new OptionChoice(DemoStrings.DocumentOutputPdf, null),
		new OptionChoice(DemoStrings.FormatDocumentOutputZpl(203), new ZplLabelSettings { Dpi = 203 }),
		new OptionChoice(DemoStrings.FormatDocumentOutputZpl(300), new ZplLabelSettings { Dpi = 300 }),
		new OptionChoice(DemoStrings.FormatDocumentOutputEscPos(80), new EscPosSettings { PaperWidthDots = 576 }),
		new OptionChoice(DemoStrings.FormatDocumentOutputEscPos(58), new EscPosSettings { PaperWidthDots = 384 })
	];

	/// <summary>
	/// Makes a document into the printer's own language: a label for each page, or a receipt that is fed and cut.
	/// </summary>
	/// <param name="document">The document.</param>
	/// <param name="settings">The choice's value.</param>
	/// <param name="rasterizer">Renders the pages.</param>
	/// <returns>The commands.</returns>
	/// <exception cref="ArgumentOutOfRangeException"><paramref name="settings"/> isn't a label's or a receipt's.</exception>
	/// <exception cref="DocumentLayoutException">Something doesn't fit the page, or what the printer prints of it.</exception>
	/// <exception cref="PrintException">A page couldn't be rendered.</exception>
	public static byte[] Write(Document document, object settings, IPdfRasterizer rasterizer)
	{
		ArgumentNullException.ThrowIfNull(document);
		ArgumentNullException.ThrowIfNull(rasterizer);

		return settings switch
		{
			ZplLabelSettings label => [.. document.ToZplLabels(rasterizer, label).SelectMany(page => page.ToArray())],
			EscPosSettings receipt => document.ToEscPosReceipt(rasterizer, receipt).Feed(DocumentOutputChoices.FeedLines).Cut().ToArray(),
			_                      => throw new ArgumentOutOfRangeException(nameof(settings), settings, null)
		};
	}
}
