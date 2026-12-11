using System.Text;
using Latiprimere.EndToEnd.Support;
using Latiprimere.FakeIppPrinter;
using Latiprimere.Preview;
using Latiprimere.Rendering;
using Latiprimere.Rendering.Pdfium;
using Latiprimere.Testing.Fixtures;
using Latiprimere.Testing.Raster;
using SharpIpp.Protocol.Models;

namespace Latiprimere.EndToEnd.Scenarios;

/// <summary>
/// The preview without a UI framework, against what the printer receives (ADR 0074).
/// </summary>
public static class PreviewScenarios
{
	/// <summary>
	/// A PDF, text and an image previewed for a printer, then printed to it as raster: every page the printer
	/// receives is the preview, pixel for pixel.
	/// </summary>
	public static readonly Scenario MatchesThePrintout = new Scenario
	{
		Id = "preview.pages.match-the-printout",
		Area = ScenarioArea.Rendering,
		Title = "A three-page PDF, two pages of text and a PNG, previewed for a printer that takes only PWG raster, on its default paper, at its resolution, with its margins, match every pixel of the raster pages it receives when they are printed",
		Needs = TargetNeeds.None,
		RunAsync = PreviewScenarios.MatchesThePrintoutAsync
	};

	/// <summary>
	/// The most bytes direct IPP renders a raster page's content in at a time: its bands' size.
	/// </summary>
	private const int PrintingBandBytes = 16 * 1024 * 1024;

	/// <summary>
	/// Runs <see cref="MatchesThePrintout"/>.
	/// </summary>
	/// <param name="context">The scenario's context.</param>
	/// <returns>A task that completes when the scenario has run.</returns>
	private static async Task MatchesThePrintoutAsync(ScenarioContext context)
	{
		// ippeveprinter's profile with PWG raster alone, so every document arrives laid out and rendered by Latiprimere
		FakePrinterProfile profile = (await FakePrinterProfile.LoadIppeveprinterAsync(context.CancellationToken))
			.Set("document-format-supported", Tag.MimeMediaType, "application/octet-stream", "image/pwg-raster");

		await using FakePrinter fake = await FakePrinters.StartAsync(context, new FakePrinterOptions { Profile = profile });
		await using CatalogFixture fixture = FakePrinters.CreateCatalog(fake.PrinterUri, renderPdfs: true);
		IPrinter printer = await fixture.Catalog.GetPrinterAsync(FakePrinters.GetPrinterId(fake), context.CancellationToken);
		PrintPreview preview = new PrintPreview(new PdfiumRasterizer());

		int job = 0;

		foreach (string fileName in (string[])[TestDocuments.ThreePages, TestDocuments.TwoPagesText, TestDocuments.PhotoPng])
		{
			// The preview, from the printer's capabilities: its default paper and margins
			using PreviewDocument document = await PreviewScenarios.PreviewAsync(preview, printer, fileName, context.CancellationToken);

			using FileStream file = TestDocuments.Open(fileName);
			IPrintJob printed = await printer.SubmitAsync(PreviewScenarios.ToContent(fileName, file), PrintOptions.Default, context.CancellationToken);
			PrintJobStatus status = await JobFollower.WaitUntilFinishedAsync(context, printed);
			context.CheckEqual($"the job for {fileName} completes", PrintJobState.Completed, status.State);

			RecordedRequest request = fake.GetRequests(IppOperation.PrintJob)[job++];
			RasterDocument raster = RasterDocumentReader.Read(IppRasterScenarios.Gunzip(request.Document));
			context.CheckEqual($"{fileName}'s preview has the pages the printer receives", raster.Pages.Count, document.PageCount);

			for (int pageIndex = 0; pageIndex < Math.Min(raster.Pages.Count, document.PageCount); pageIndex++)
			{
				RasterPage page = raster.Pages[pageIndex];

				// Turned as the printer receives it: a page shown landscape lies a quarter anticlockwise on its paper
				RasterRotation turn = document.GetPageSize(pageIndex).IsLandscape ? RasterRotation.Counterclockwise90 : RasterRotation.None;
				byte[] pixels = new byte[page.Width * page.Height];

				// In the bands printing renders the page's content in, 16 MiB of it at a time from the content's top,
				// which PWG raster's header gives, as PDFium smooths text a hair differently in each band
				(int contentLeft, int contentTop, int contentRight, _) = page.ImageBox;
				int rows = PrintingBandBytes / (contentRight - contentLeft);
				List<int> tops = [0, .. Enumerable.Range(0, page.Height).Where(row => row >= contentTop && (row - contentTop) % rows == 0)];

				for (int band = 0; band < tops.Count; band++)
				{
					int top = tops[band];
					int end = band + 1 < tops.Count ? tops[band + 1] : page.Height;

					if (end > top)
					{
						RasterBand area = RasterBand.Create(page.Width, page.Height, top, end - top, RasterPixelFormat.Gray8) with { Rotation = turn };
						document.RenderBand(pageIndex, area, pixels.AsSpan(top * page.Width));
					}
				}

				(int differences, int firstRow, int lastRow) = PreviewScenarios.CountDifferences(page, pixels);
				context.Note($"{fileName}, page {pageIndex + 1}: {page.Width} × {page.Height} at {page.DpiX} dpi, ink {page.GetInk():P2}, differing rows {firstRow} to {lastRow}");
				context.CheckEqual($"{fileName}, page {pageIndex + 1}: every pixel the printer receives is the preview's", 0, differences);
			}
		}

		await FakePrinters.SaveRequestsAsync(context, fake);
	}

	/// <summary>
	/// Previews a test document for a printer, with its defaults.
	/// </summary>
	/// <param name="preview">The preview.</param>
	/// <param name="printer">The printer.</param>
	/// <param name="fileName">The document.</param>
	/// <param name="cancellationToken">A token to cancel it.</param>
	/// <returns>The preview, which no longer needs the file.</returns>
	private static async Task<PreviewDocument> PreviewAsync(PrintPreview preview, IPrinter printer, string fileName, CancellationToken cancellationToken)
	{
		using FileStream file = TestDocuments.Open(fileName);

		return await preview.OpenAsync(PreviewScenarios.ToContent(fileName, file), printer, PrintOptions.Default, cancellationToken);
	}

	/// <summary>
	/// Gives a test document as content of its format.
	/// </summary>
	/// <param name="fileName">The document's name.</param>
	/// <param name="file">The open file.</param>
	/// <returns>The content.</returns>
	private static PrintContent ToContent(string fileName, FileStream file)
	{
		return Path.GetExtension(fileName) switch
		{
			".pdf" => PrintContent.FromPdf(file),
			".png" => PrintContent.FromPng(file),
			_      => PrintContent.FromText(file, Encoding.UTF8),
		};
	}

	/// <summary>
	/// Counts the pixels of a grey raster page that differ from the preview's.
	/// </summary>
	/// <param name="page">The page the printer received.</param>
	/// <param name="pixels">The preview's grey pixels, a row as wide as the page.</param>
	/// <returns>The number that differ.</returns>
	private static (int Differences, int FirstRow, int LastRow) CountDifferences(RasterPage page, byte[] pixels)
	{
		int differences = 0;
		int firstRow = -1;
		int lastRow = -1;

		for (int y = 0; y < page.Height; y++)
		{
			for (int x = 0; x < page.Width; x++)
			{
				if (page.GetGrey(x, y) != pixels[(y * page.Width) + x])
				{
					differences++;
					firstRow = firstRow < 0 ? y : firstRow;
					lastRow = y;
				}
			}
		}

		return (differences, firstRow, lastRow);
	}
}
