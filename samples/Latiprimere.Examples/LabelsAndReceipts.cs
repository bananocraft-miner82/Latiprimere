using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Latiprimere;
using Latiprimere.Documents;
using Latiprimere.Documents.Commands;
using Latiprimere.Documents.Rendering;
using Latiprimere.Rendering;

namespace LatiprimereExamples;

/// <summary>
/// The examples from "Labels and receipts": labels and receipts built in the printer's own language, the same made from
/// documents and written by hand, and PDF labels on a custom size.
/// </summary>
internal static class LabelsAndReceipts
{
	/// <summary>
	/// Prints a shipping label on a Zebra label printer: the order number, a Code 128 barcode of it, and a QR code of
	/// its tracking page, built in ZPL.
	/// </summary>
	/// <param name="printer">The label printer.</param>
	/// <param name="orderNumber">The order number to print and encode in the barcode.</param>
	/// <returns>A task that completes when the label has been sent.</returns>
	public static async Task PrintLabelAsync(IPrinter printer, string orderNumber)
	{
		ZplLabel label = new ZplLabel(new ZplLabelSettings { WidthMillimeters = 102, LengthMillimeters = 152 })
			.Text(50, 50, $"Order {orderNumber}", ZplFont.Scalable(40))
			.Code128(50, 110, orderNumber, heightDots: 100, new ZplBarcodeOptions { ModuleWidthDots = 3 })
			.Box(40, 280, 730, 4)
			.QrCode(50, 310, $"https://example.com/track/{orderNumber}", magnification: 6);

		IPrintJob job = await printer.SubmitAsync(label.ToPrintContent(), PrintOptions.Default);

		Console.WriteLine($"Sent the label as job {job.Id}");
	}

	/// <summary>
	/// Prints a receipt on an ESC/POS receipt printer: a large heading, priced lines in columns, a total and a QR
	/// code, in a code page with the pound sign, then cuts the paper.
	/// </summary>
	/// <param name="printer">The receipt printer.</param>
	/// <returns>A task that completes when the receipt has been sent.</returns>
	public static async Task PrintReceiptAsync(IPrinter printer)
	{
		EscPosReceipt receipt = new EscPosReceipt(new EscPosSettings { CodePage = EscPosCodePage.Pc858 })
			.Align(EscPosAlignment.Center)
			.Bold()
			.Size(2, 2)
			.Line("Corner Café")
			.Normal()
			.Align(EscPosAlignment.Left)
			.Columns("Flat white", "£3.20")
			.Columns("Croissant", "£2.80")
			.Line()
			.Bold()
			.Columns("Total", "£6.00")
			.Bold(on: false)
			.Align(EscPosAlignment.Center)
			.QrCode("https://example.com/receipts/1042", moduleSize: 5)
			.Feed(3)
			.Cut();

		await printer.SubmitAsync(receipt.ToPrintContent(), new PrintOptions { JobName = "Receipt" });
	}

	/// <summary>
	/// Prints a receipt that starts with a logo, from a PNG scaled to half the paper's width and dithered.
	/// </summary>
	/// <param name="printer">The receipt printer.</param>
	/// <param name="png">The logo, as a PNG.</param>
	/// <returns>A task that completes when the receipt has been sent.</returns>
	public static async Task PrintReceiptWithLogoAsync(IPrinter printer, Stream png)
	{
		MonochromeImageOptions options = new MonochromeImageOptions { WidthDots = 288, Conversion = MonochromeConversion.Dither };
		MonochromeImage logo = MonochromeImage.FromPng(png, options);

		EscPosReceipt receipt = new EscPosReceipt()
			.Align(EscPosAlignment.Center)
			.Image(logo)
			.Line("Thank you for visiting")
			.Feed(3)
			.Cut();

		await printer.SubmitAsync(receipt.ToPrintContent(), new PrintOptions { JobName = "Receipt" });
	}

	/// <summary>
	/// Prints a document on a Zebra label printer, a label for each page, rendered in the printer's own dots.
	/// </summary>
	/// <param name="printer">The label printer, at 203 dpi.</param>
	/// <param name="rasterizer">Renders the pages, such as PdfiumRasterizer.</param>
	/// <param name="document">The document, on pages of the label's size.</param>
	/// <returns>A task that completes when the labels have been sent.</returns>
	public static async Task PrintDocumentLabelsAsync(IPrinter printer, IPdfRasterizer rasterizer, Document document)
	{
		IReadOnlyList<ZplLabel> labels = document.ToZplLabels(rasterizer, new ZplLabelSettings { Dpi = 203 });

		IPrintJob job = await printer.SubmitAsync(ZplLabel.Combine(labels), new PrintOptions { JobName = "Labels" });

		Console.WriteLine($"Sent {labels.Count} label(s) as job {job.Id}");
	}

	/// <summary>
	/// Prints a document on an ESC/POS receipt printer with 80 mm paper, rendered in the printer's own dots, then cuts
	/// the paper.
	/// </summary>
	/// <param name="printer">The receipt printer.</param>
	/// <param name="rasterizer">Renders the pages, such as PdfiumRasterizer.</param>
	/// <param name="document">The document, on 80 mm paper on a roll.</param>
	/// <returns>A task that completes when the receipt has been sent.</returns>
	public static async Task PrintDocumentReceiptAsync(IPrinter printer, IPdfRasterizer rasterizer, Document document)
	{
		EscPosReceipt receipt = document.ToEscPosReceipt(rasterizer, new EscPosSettings { PaperWidthDots = 576 })
			.Feed(3)
			.Cut();

		await printer.SubmitAsync(receipt.ToPrintContent(), new PrintOptions { JobName = "Receipt" });
	}

	/// <summary>
	/// Prints a shipping label with a barcode on a Zebra label printer, in ZPL written by hand.
	/// </summary>
	/// <param name="printer">The label printer.</param>
	/// <param name="orderNumber">The order number to print and encode in the barcode.</param>
	/// <returns>A task that completes when the label has been sent.</returns>
	public static async Task PrintHandWrittenLabelAsync(IPrinter printer, string orderNumber)
	{
		string zpl = $"""
			^XA
			^CF0,40
			^FO50,50^FDOrder {orderNumber}^FS
			^FO50,110^BY3^BCN,100,Y,N,N^FD{orderNumber}^FS
			^XZ
			""";

		using MemoryStream data = new MemoryStream(Encoding.ASCII.GetBytes(zpl));
		IPrintJob job = await printer.SubmitAsync(PrintContent.FromRaw(data), PrintOptions.Default);

		Console.WriteLine($"Sent the label as job {job.Id}");
	}

	/// <summary>
	/// Prints a receipt on an ESC/POS receipt printer, with a bold heading, then cuts the paper, in commands written by
	/// hand.
	/// </summary>
	/// <param name="printer">The receipt printer.</param>
	/// <returns>A task that completes when the receipt has been sent.</returns>
	public static async Task PrintHandWrittenReceiptAsync(IPrinter printer)
	{
		byte[] reset = [0x1B, 0x40];           // ESC @: reset the printer
		byte[] boldOn = [0x1B, 0x45, 0x01];    // ESC E 1: bold on
		byte[] boldOff = [0x1B, 0x45, 0x00];   // ESC E 0: bold off
		byte[] cut = [0x1D, 0x56, 0x41, 0x03]; // GS V A 3: feed the paper, then cut it

		using MemoryStream data = new MemoryStream();

		data.Write(reset);
		data.Write(boldOn);
		data.Write(Encoding.ASCII.GetBytes("Corner Cafe\n"));
		data.Write(boldOff);
		data.Write(Encoding.ASCII.GetBytes("Flat white       3.20\nCroissant        2.80\n\nTotal            6.00\n"));
		data.Write(cut);
		data.Position = 0;

		await printer.SubmitAsync(PrintContent.FromRaw(data), new PrintOptions { JobName = "Receipt" });
	}

	/// <summary>
	/// Prints a PDF label on 102 x 152 mm labels, if the printer takes that size.
	/// </summary>
	/// <param name="printer">The label printer.</param>
	/// <param name="label">The label, as a PDF.</param>
	/// <returns>A task that completes when the label has been sent.</returns>
	public static async Task PrintPdfLabelAsync(IPrinter printer, Stream label)
	{
		PrinterCapabilities capabilities = await printer.GetCapabilitiesAsync();
		MediaSize size = MediaSize.Custom(102, 152);

		if (!capabilities.CustomMediaSizes.Any(range => range.Contains(size)))
		{
			Console.WriteLine($"{printer.Info.Name} doesn't take 102 x 152 mm labels.");

			return;
		}

		// IPP printers name label stock "labels"; Windows drivers number their media types
		MediaType? labels = capabilities.MediaTypes.FirstOrDefault(type => type.Id == "labels");

		PrintOptions options = new PrintOptions { MediaSize = size, MediaType = labels };
		IPrintJob job = await printer.SubmitAsync(PrintContent.FromPdf(label), options);

		Console.WriteLine($"Sent the label as job {job.Id}");
	}

	/// <summary>
	/// Prints a PDF label a little darker and slower, finding each label by the gap between them, where the label
	/// printer takes those settings (ADR 0084).
	/// </summary>
	/// <param name="printer">The label printer.</param>
	/// <param name="label">The PDF label, 102 x 152 mm.</param>
	/// <returns>A task that completes when the job has been sent.</returns>
	public static async Task PrintDarkerLabelAsync(IPrinter printer, Stream label)
	{
		PrinterCapabilities capabilities = await printer.GetCapabilitiesAsync();
		const double slow = 50.8; // Two inches a second

		PrintOptions options = new PrintOptions
		{
			MediaSize = MediaSize.Custom(102, 152),
			Darkness = capabilities.DarknessLevels is not null ? 20 : null,
			PrintSpeed = capabilities.PrintSpeeds.Any(range => range.Contains(slow)) ? slow : null,
			MediaTracking = capabilities.MediaTrackings.Contains(MediaTracking.Gap) ? MediaTracking.Gap : MediaTracking.PrinterDefault,
		};

		IPrintJob job = await printer.SubmitAsync(PrintContent.FromPdf(label), options);

		Console.WriteLine($"Sent the label as job {job.Id}");
	}
}
