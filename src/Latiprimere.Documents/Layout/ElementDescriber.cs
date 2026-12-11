using Latiprimere.Documents.Barcodes;
using Latiprimere.Documents.Elements;

namespace Latiprimere.Documents.Layout;

/// <summary>
/// Describes an element in a few words, for messages: its kind, and the start of its text.
/// </summary>
internal static class ElementDescriber
{
	/// <summary>The most characters of a paragraph's text a description quotes.</summary>
	private const int QuotedLength = 40;

	/// <summary>
	/// Describes an element, starting with a capital, as a message's subject.
	/// </summary>
	/// <param name="element">The element.</param>
	/// <returns>The description, such as <c>The text "Order 1234"</c> or <c>A row of 3 items</c>.</returns>
	internal static string Describe(DocumentElement element)
	{
		return element switch
		{
			TextElement text                => "The text \"" + ElementDescriber.Quote(text) + "\"",
			RowElement row                  => "A row of " + row.Items.Count + (row.Items.Count == 1 ? " item" : " items"),
			ColumnElement                   => "A column",
			LayersElement                   => "Layers",
			AbsoluteElement                 => "An area of placed elements",
			SizeElement size                => size.Height is Length height ? "A box " + height + " tall" : "A box",
			SpacerElement                   => "A spacer",
			TableElement table              => "A table of " + table.Rows.Count + (table.Rows.Count == 1 ? " row" : " rows"),
			ImageElement { Image: DocumentImage picture } => "An image of " + picture.PixelWidth + " by " + picture.PixelHeight + " pixels",
			ImageElement image              => "An image of " + image.ImagePlaceholder,
			LineElement                     => "A line",
			BarcodeElement barcode          => "A " + BarcodeEncoder.Name(barcode.Kind) + (barcode.Kind is BarcodeKind.QrCode or BarcodeKind.DataMatrix or BarcodeKind.Pdf417 ? string.Empty : " barcode") + " of \"" + barcode.Data + "\"",
			BoxElement                      => "A rectangle",
			EllipseElement                  => "An ellipse",
			DecorationElement decoration    => ElementDescriber.Describe(decoration.Content),
			_                               => "An element",
		};
	}

	/// <summary>
	/// Gets the start of a paragraph's text.
	/// </summary>
	/// <param name="text">The paragraph.</param>
	/// <returns>Its text, shortened with an ellipsis; a page number as <c>#</c>.</returns>
	private static string Quote(TextElement text)
	{
		string whole = string.Concat(text.Runs.Select(run => run is PlainTextRun plain ? plain.Text : "#")).ReplaceLineEndings(" ");

		return whole.Length > ElementDescriber.QuotedLength ? string.Concat(whole.AsSpan(0, ElementDescriber.QuotedLength - 1), "\u2026") : whole;
	}
}
