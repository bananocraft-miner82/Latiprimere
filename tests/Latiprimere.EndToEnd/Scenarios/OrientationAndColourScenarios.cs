using System.Globalization;
using Latiprimere.EndToEnd.Support;
using Latiprimere.FakeIppPrinter;
using Latiprimere.Testing.Fixtures;
using Latiprimere.Testing.Raster;
using SharpIpp.Protocol.Models;

namespace Latiprimere.EndToEnd.Scenarios;

/// <summary>
/// The reverse orientations, and the auto and bi-level colour modes (ADR 0067): pages turned where Latiprimere lays
/// them out, read back from the raster the scripted printer receives and the PDF Microsoft Print to PDF writes.
/// </summary>
public static class OrientationAndColourScenarios
{
	/// <summary>The line of text whose place shows which way a page was turned: at the top left as laid out.</summary>
	private const string TopLeftLine = "Top left";

	/// <summary>
	/// Text in each orientation to a printer that takes only PWG raster, turned before it is sent.
	/// </summary>
	public static readonly Scenario RasterOrientations = new Scenario
	{
		Id = "ipp.raster.orientations",
		Area = ScenarioArea.Rendering,
		Title = "A line of text at the top left, printed portrait, landscape, reverse landscape and reverse portrait to a printer that takes only PWG raster, arrives on portrait paper with the line at the top left, bottom left, top right and bottom right",
		Needs = TargetNeeds.None,
		RunAsync = OrientationAndColourScenarios.RasterOrientationsAsync
	};

	/// <summary>
	/// A PDF in black and white only to a printer that takes grey PWG raster.
	/// </summary>
	public static readonly Scenario RasterBiLevel = new Scenario
	{
		Id = "ipp.raster.bi-level",
		Area = ScenarioArea.Rendering,
		Title = "A line-art PDF printed black and white only to ippeveprinter's profile, which takes grey PWG raster and lists only monochrome, arrives as grey pages of only black and white pixels, sent as monochrome",
		Needs = TargetNeeds.None,
		RunAsync = OrientationAndColourScenarios.RasterBiLevelAsync
	};

	/// <summary>
	/// Auto colour to the HP ENVY 5640's profile, whose default it is.
	/// </summary>
	public static readonly Scenario AutoColour = new Scenario
	{
		Id = "ipp.raster.auto-colour",
		Area = ScenarioArea.Rendering,
		Title = "The HP ENVY 5640's profile reports auto as its default colour mode, and a PDF printed in auto arrives as colour Apple raster sent with print-color-mode auto",
		Needs = TargetNeeds.None,
		RunAsync = OrientationAndColourScenarios.AutoColourAsync
	};

	/// <summary>
	/// The reverse orientations and auto colour through the Windows spooler, which Latiprimere draws through GDI.
	/// </summary>
	public static readonly Scenario WindowsOutput = new Scenario
	{
		Id = "windows.output.reverse-and-auto",
		Area = ScenarioArea.Rendering,
		Title = "Microsoft Print to PDF prints a line of text reverse portrait at the bottom right of a portrait page, landscape at the top left of a landscape page and reverse landscape at its bottom right, the driver's landscape upside down; a colour page in auto keeps its colour and a page of black text in auto has none; and black and white has no colour",
		Needs = TargetNeeds.MicrosoftPrintToPdf,
		RunAsync = OrientationAndColourScenarios.WindowsOutputAsync
	};

	/// <summary>
	/// Runs <see cref="RasterOrientations"/>.
	/// </summary>
	/// <param name="context">The scenario's context.</param>
	/// <returns>A task that completes when the scenario has run.</returns>
	private static async Task RasterOrientationsAsync(ScenarioContext context)
	{
		// ippeveprinter's profile, taking only PWG raster: the text is laid out as a PDF, then rendered
		FakePrinterProfile profile = (await FakePrinterProfile.LoadIppeveprinterAsync(context.CancellationToken))
			.Set("document-format-supported", Tag.MimeMediaType, "application/octet-stream", "image/pwg-raster");

		await using FakePrinter fake = await FakePrinters.StartAsync(context, new FakePrinterOptions { Profile = profile });
		await using CatalogFixture fixture = FakePrinters.CreateCatalog(fake.PrinterUri, renderPdfs: true);
		IPrinter printer = await fixture.Catalog.GetPrinterAsync(FakePrinters.GetPrinterId(fake), context.CancellationToken);

		(PageOrientation Orientation, bool Right, bool Bottom)[] expected =
		[
			(PageOrientation.Portrait, false, false),
			(PageOrientation.Landscape, false, true),
			(PageOrientation.ReverseLandscape, true, false),
			(PageOrientation.ReversePortrait, true, true),
		];

		foreach ((PageOrientation orientation, bool right, bool bottom) in expected)
		{
			IPrintJob job = await printer.SubmitAsync
			(
				PrintContent.FromText(OrientationAndColourScenarios.TopLeftLine),
				new PrintOptions { Orientation = orientation },
				context.CancellationToken
			);

			PrintJobStatus status = await JobFollower.WaitUntilFinishedAsync(context, job);
			context.CheckEqual($"the {orientation} job completes", PrintJobState.Completed, status.State);
		}

		await FakePrinters.SaveRequestsAsync(context, fake);
		RecordedRequest[] jobs = fake.GetRequests(IppOperation.PrintJob).ToArray();
		context.RequireEqual("four jobs arrive", expected.Length, jobs.Length);

		for (int index = 0; index < expected.Length; index++)
		{
			(PageOrientation orientation, bool right, bool bottom) = expected[index];
			RecordedRequest printJob = jobs[index];
			context.Check($"{orientation}: no orientation-requested is sent, as the page is turned already", printJob.Find("orientation-requested") is null);

			RasterPage page = RasterDocumentReader.Read(IppRasterScenarios.Gunzip(printJob.Document)).Pages.Single();
			(double x, double y) = OrientationAndColourScenarios.InkCentre(page);
			string where = string.Create(CultureInfo.InvariantCulture, $"ink centred at {x:P0} across, {y:P0} down");
			context.Check($"{orientation}: the page is portrait", page.Height > page.Width, $"{page.Width} × {page.Height}");
			context.Check($"{orientation}: the line is on the {(right ? "right" : "left")}", right == (x > 0.5), where);
			context.Check($"{orientation}: the line is at the {(bottom ? "bottom" : "top")}", bottom == (y > 0.5), where);
		}
	}

	/// <summary>
	/// Runs <see cref="RasterBiLevel"/>.
	/// </summary>
	/// <param name="context">The scenario's context.</param>
	/// <returns>A task that completes when the scenario has run.</returns>
	private static async Task RasterBiLevelAsync(ScenarioContext context)
	{
		FakePrinterProfile profile = (await FakePrinterProfile.LoadIppeveprinterAsync(context.CancellationToken))
			.Set("document-format-supported", Tag.MimeMediaType, "application/octet-stream", "image/pwg-raster")
			.Set("pwg-raster-document-type-supported", Tag.Keyword, "sgray_8");

		await using FakePrinter fake = await FakePrinters.StartAsync(context, new FakePrinterOptions { Profile = profile });
		await using CatalogFixture fixture = FakePrinters.CreateCatalog(fake.PrinterUri, renderPdfs: true);
		IPrinter printer = await fixture.Catalog.GetPrinterAsync(FakePrinters.GetPrinterId(fake), context.CancellationToken);
		using FileStream document = TestDocuments.Open(TestDocuments.LineArt);

		IPrintJob job = await printer.SubmitAsync(PrintContent.FromPdf(document), new PrintOptions { ColorMode = ColorMode.BiLevel }, context.CancellationToken);
		PrintJobStatus status = await JobFollower.WaitUntilFinishedAsync(context, job);
		await FakePrinters.SaveRequestsAsync(context, fake);
		context.CheckEqual("the job completes", PrintJobState.Completed, status.State);

		RecordedRequest printJob = fake.GetRequests(IppOperation.PrintJob).Single();
		context.CheckEqual("print-color-mode is monochrome, the nearest the printer lists", "monochrome", printJob.Find("print-color-mode")?.Value);

		RasterDocument raster = RasterDocumentReader.Read(IppRasterScenarios.Gunzip(printJob.Document));

		foreach (RasterPage page in raster.Pages)
		{
			context.CheckEqual("each page is 8-bit sGray (colour space 18)", (8, 18), (page.BitsPerPixel, page.ColorSpace));
			int greys = page.Lines.Sum(line => line.Count(value => value is not (0 or 255)));
			context.CheckEqual("each pixel is black or white, none grey", 0, greys);
			context.Check("each page has something printed on it", page.GetInk() is > 0.001 and < 0.9, $"ink {page.GetInk():P2}");
		}
	}

	/// <summary>
	/// Runs <see cref="AutoColour"/>.
	/// </summary>
	/// <param name="context">The scenario's context.</param>
	/// <returns>A task that completes when the scenario has run.</returns>
	private static async Task AutoColourAsync(ScenarioContext context)
	{
		FakePrinterProfile profile = await FakePrinterProfile.LoadBuiltInAsync(FakePrinterProfile.HpEnvy5640, context.CancellationToken);

		await using FakePrinter fake = await FakePrinters.StartAsync(context, new FakePrinterOptions { Profile = profile });
		await using CatalogFixture fixture = FakePrinters.CreateCatalog(fake.PrinterUri, renderPdfs: true);
		IPrinter printer = await fixture.Catalog.GetPrinterAsync(FakePrinters.GetPrinterId(fake), context.CancellationToken);

		PrinterCapabilities capabilities = await printer.GetCapabilitiesAsync(context.CancellationToken);
		context.CheckEqual("the default colour mode is auto", ColorMode.Auto, capabilities.DefaultColorMode);
		context.Check("auto is listed", capabilities.ColorModes.Contains(ColorMode.Auto), string.Join(", ", capabilities.ColorModes));

		using FileStream document = TestDocuments.Open(TestDocuments.MixedOnePage);
		IPrintJob job = await printer.SubmitAsync(PrintContent.FromPdf(document), new PrintOptions { ColorMode = ColorMode.Auto }, context.CancellationToken);
		PrintJobStatus status = await JobFollower.WaitUntilFinishedAsync(context, job);
		await FakePrinters.SaveRequestsAsync(context, fake);
		context.CheckEqual("the job completes", PrintJobState.Completed, status.State);

		RecordedRequest printJob = fake.GetRequests(IppOperation.PrintJob).Single();
		context.CheckEqual("print-color-mode is auto", "auto", printJob.Find("print-color-mode")?.Value);

		RasterPage page = RasterDocumentReader.Read(IppRasterScenarios.Gunzip(printJob.Document)).Pages.Single();
		context.CheckEqual("the page is 24-bit sRGB (colour space 1), for the printer to decide", (24, 1), (page.BitsPerPixel, page.ColorSpace));
	}

	/// <summary>
	/// Runs <see cref="WindowsOutput"/>.
	/// </summary>
	/// <param name="context">The scenario's context.</param>
	/// <returns>A task that completes when the scenario has run.</returns>
	private static async Task WindowsOutputAsync(ScenarioContext context)
	{
		await using CatalogFixture fixture = context.CreateCatalog();
		IPrinter printer = await fixture.Catalog.GetPrinterAsync(TestPrinters.MicrosoftPrintToPdf, context.CancellationToken);

		PrinterCapabilities capabilities = await printer.GetCapabilitiesAsync(context.CancellationToken);
		context.Check("the reverse orientations are listed", capabilities.Orientations.Contains(PageOrientation.ReverseLandscape) && capabilities.Orientations.Contains(PageOrientation.ReversePortrait), string.Join(", ", capabilities.Orientations));
		context.Check("auto and black and white are listed", capabilities.ColorModes.Contains(ColorMode.Auto) && capabilities.ColorModes.Contains(ColorMode.BiLevel), string.Join(", ", capabilities.ColorModes));

		PdfPage upsideDown = (await PdfPrinters.PrintToMicrosoftPdfAsync(context, printer, PrintContent.FromText(OrientationAndColourScenarios.TopLeftLine), new PrintOptions { Orientation = PageOrientation.ReversePortrait }, "reverse-portrait")).Pages.Single();
		context.Check("reverse portrait: the page is portrait", !upsideDown.IsLandscape, upsideDown.ToString());
		context.Check("reverse portrait: the line is at the bottom right", upsideDown.InkCentre is { X: > 0.5, Y: > 0.5 }, OrientationAndColourScenarios.Describe(upsideDown));

		// The driver writes landscape pages as landscape; reverse landscape is its landscape upside down
		PdfPage landscape = (await PdfPrinters.PrintToMicrosoftPdfAsync(context, printer, PrintContent.FromText(OrientationAndColourScenarios.TopLeftLine), new PrintOptions { Orientation = PageOrientation.Landscape }, "landscape")).Pages.Single();
		context.Check("landscape: the page is landscape", landscape.IsLandscape, landscape.ToString());
		context.Check("landscape: the line is at the top left", landscape.InkCentre is { X: < 0.5, Y: < 0.5 }, OrientationAndColourScenarios.Describe(landscape));

		PdfPage turned = (await PdfPrinters.PrintToMicrosoftPdfAsync(context, printer, PrintContent.FromText(OrientationAndColourScenarios.TopLeftLine), new PrintOptions { Orientation = PageOrientation.ReverseLandscape }, "reverse-landscape")).Pages.Single();
		context.Check("reverse landscape: the page is landscape", turned.IsLandscape, turned.ToString());
		context.Check("reverse landscape: the line is at the bottom right, the other way from landscape", turned.InkCentre is { X: > 0.5, Y: > 0.5 }, OrientationAndColourScenarios.Describe(turned));

		PdfPage colour = (await PdfPrinters.PrintToMicrosoftPdfAsync(context, printer, TestDocuments.MixedOnePage, new PrintOptions { ColorMode = ColorMode.Auto }, "auto-colour")).Pages.Single();
		context.Check("auto: a colour page keeps its colour", colour.Colour > 0.01, colour.ToString());

		PdfPage black = (await PdfPrinters.PrintToMicrosoftPdfAsync(context, printer, PrintContent.FromText(OrientationAndColourScenarios.TopLeftLine), new PrintOptions { ColorMode = ColorMode.Auto }, "auto-black")).Pages.Single();
		context.Check("auto: a page of black text has content and no colour", black.Ink > 0 && black.Colour < 0.0001, black.ToString());

		PdfPage biLevel = (await PdfPrinters.PrintToMicrosoftPdfAsync(context, printer, TestDocuments.MixedOnePage, new PrintOptions { ColorMode = ColorMode.BiLevel }, "bi-level")).Pages.Single();
		context.Check("black and white: the page has content and no colour", biLevel.Ink > 0.001 && biLevel.Colour < 0.0001, biLevel.ToString());
	}

	/// <summary>
	/// Finds the middle of a raster page's ink, sampling every eighth pixel each way.
	/// </summary>
	/// <param name="page">The page.</param>
	/// <returns>The middle, as shares of the page's width from the left and its height from the top.</returns>
	private static (double X, double Y) InkCentre(RasterPage page)
	{
		const int step = 8;
		double sumX = 0;
		double sumY = 0;
		long inked = 0;

		for (int y = 0; y < page.Height; y += step)
		{
			for (int x = 0; x < page.Width; x += step)
			{
				if (page.GetGrey(x, y) < 128)
				{
					sumX += x;
					sumY += y;
					inked++;
				}
			}
		}

		return inked == 0 ? (0.5, 0.5) : (sumX / inked / page.Width, sumY / inked / page.Height);
	}

	/// <summary>
	/// Says where a printed page's ink is.
	/// </summary>
	/// <param name="page">The page.</param>
	/// <returns>The description.</returns>
	private static string Describe(PdfPage page)
	{
		return string.Create(CultureInfo.InvariantCulture, $"{page}; ink centred at {page.InkCentre.X:P0} across, {page.InkCentre.Y:P0} down");
	}
}
