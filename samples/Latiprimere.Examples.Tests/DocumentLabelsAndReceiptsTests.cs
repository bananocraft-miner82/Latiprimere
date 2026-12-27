using System;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Latiprimere;
using Latiprimere.Documents;
using Latiprimere.Rendering.Pdfium;
using LatiprimereExamples.Tests.Fakes;
using Xunit;

namespace LatiprimereExamples.Tests;

/// <summary>
/// The documents "Labels and receipts" prints on label and receipt printers, rendered with PDFium.
/// </summary>
public sealed class DocumentLabelsAndReceiptsTests
{
	[Fact]
	public async Task GivenTheShippingLabelWhenPrintedAsZplThenOneLabelOfThePagesSizeIsSentRaw()
	{
		// Arrange
		FakePrinter printer = new FakePrinter("appsocket:dock-3", "Dock 3 labels");
		Document label = MakingDocuments.ShippingLabel(MakingDocuments.SampleOrder, "1Z999AA10123456784");

		// Act
		await LabelsAndReceipts.PrintDocumentLabelsAsync(printer, new PdfiumRasterizer(), label);

		// Assert: 102 x 152 mm at 203 dpi
		SubmittedJob job = Assert.Single(printer.SubmittedJobs);
		string zpl = Encoding.UTF8.GetString(job.Document.ToArray());
		Assert.Equal(DocumentFormat.Raw, job.Format);
		Assert.Contains("^PW815", zpl, StringComparison.Ordinal);
		Assert.Contains("^LL1215", zpl, StringComparison.Ordinal);
		Assert.Contains("^GF", zpl, StringComparison.Ordinal);
		Assert.Equal(1, zpl.Split("^XA").Length - 1);
	}

	[Fact]
	public async Task GivenTheReceiptWhenPrintedAsEscPosThenItIsSentRawAndEndsWithACut()
	{
		// Arrange
		FakePrinter printer = new FakePrinter("appsocket:till-1", "Till 1");
		Document receipt = MakingDocuments.Receipt(MakingDocuments.SampleOrder);

		// Act
		await LabelsAndReceipts.PrintDocumentReceiptAsync(printer, new PdfiumRasterizer(), receipt);

		// Assert: GS v 0, an image, no wider than the 576 dots across; and GS V, the cut
		SubmittedJob job = Assert.Single(printer.SubmittedJobs);
		byte[] sent = job.Document.ToArray();
		Assert.Equal(DocumentFormat.Raw, job.Format);
		int image = sent.AsSpan().IndexOf((ReadOnlySpan<byte>)[0x1D, 0x76, 0x30, 0x00]);
		Assert.True(image >= 0);
		Assert.InRange(sent[image + 4] | (sent[image + 5] << 8), 1, 576 / 8);
		Assert.True(sent.AsSpan(sent.Length - 8).IndexOf((ReadOnlySpan<byte>)[0x1D, 0x56]) >= 0);
	}

	[Fact]
	public void GivenMoreLinesWhenTheReceiptIsLaidOutThenThePaperIsLongerAndStillOnePiece()
	{
		// Arrange
		Order order = MakingDocuments.SampleOrder;
		Order longer = order with { Lines = [.. Enumerable.Repeat(order.Lines, 10).SelectMany(lines => lines)] };

		// Act
		Document few = MakingDocuments.Receipt(order);
		Document many = MakingDocuments.Receipt(longer);

		// Assert
		Assert.Equal(1, many.CountPages());
		Assert.Equal(few.GetPaper().WidthMillimeters, many.GetPaper().WidthMillimeters);
		Assert.True(many.GetPaper().HeightMillimeters > few.GetPaper().HeightMillimeters + 100);
	}
}
