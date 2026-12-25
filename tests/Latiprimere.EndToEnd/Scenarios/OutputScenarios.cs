using System.Globalization;
using Latiprimere.EndToEnd.Support;
using Latiprimere.Testing.Fixtures;

namespace Latiprimere.EndToEnd.Scenarios;

/// <summary>
/// What the PDF-writing virtual printers actually print: page sizes, orientation, page count, and whether the content
/// and its colour arrive, measured from the PDFs they write.
/// </summary>
/// <remarks>
/// <para>
/// Each print system is checked only for what it does with each option, found on 2026-11-17 with
/// <c>mixed-1-page.pdf</c> (A4, 16% ink, 8% colour):
/// </para>
/// <list type="bullet">
/// <item><description>CUPS-PDF honours paper size and monochrome. It keeps a PDF's own orientation, as CUPS's PDF
/// filter does, and writes one copy, so landscape and copies aren't checked there.</description></item>
/// <item><description>Microsoft Print to PDF honours paper size, landscape and copies. It ignores the DEVMODE's colour
/// setting, so since 2026-11-17 Latiprimere greys a monochrome job's pages itself before the driver sees them
/// (ADR 0025).</description></item>
/// </list>
/// </remarks>
public static class OutputScenarios
{
	/// <summary>
	/// CUPS-PDF prints on the default and the chosen paper, with the content intact.
	/// </summary>
	public static readonly Scenario CupsPaper = new Scenario
	{
		Id = "cups.output.paper",
		Area = ScenarioArea.Rendering,
		Title = "CUPS-PDF prints a colour page on its default A4 and on Letter chosen from its capabilities, with the content and colour intact",
		Needs = TargetNeeds.CupsServer | TargetNeeds.CupsOutput | TargetNeeds.CupsContainer,
		RunAsync = OutputScenarios.CupsPaperAsync
	};

	/// <summary>
	/// CUPS-PDF prints in grey when monochrome is chosen, and in colour when colour is.
	/// </summary>
	public static readonly Scenario CupsColourMode = new Scenario
	{
		Id = "cups.output.colour-mode",
		Area = ScenarioArea.Rendering,
		Title = "CUPS-PDF prints a colour page with no colour when monochrome is chosen, and keeps its colour when colour is",
		Needs = TargetNeeds.CupsServer | TargetNeeds.CupsOutput | TargetNeeds.CupsContainer,
		RunAsync = OutputScenarios.CupsColourModeAsync
	};

	/// <summary>
	/// CUPS prints only the pages chosen, as it is sent <c>page-ranges</c> (ADR 0056).
	/// </summary>
	public static readonly Scenario CupsPageRanges = new Scenario
	{
		Id = "cups.output.page-ranges",
		Area = ScenarioArea.Rendering,
		Title = "Pages 2 and 3 of a three-page PDF to CUPS-PDF come out as two pages with text on each, CUPS choosing them from page-ranges",
		Needs = TargetNeeds.CupsServer | TargetNeeds.CupsOutput | TargetNeeds.CupsContainer,
		RunAsync = OutputScenarios.CupsPageRangesAsync
	};

	/// <summary>
	/// CUPS prints a banner page before a job that asks for one, charged to the account given where the queue takes
	/// one (ADR 0084). Counted from what CUPS says the job used: CUPS sends the banner to the backend apart from the
	/// document, and CUPS-PDF writes only the first into its file.
	/// </summary>
	public static readonly Scenario CupsBannerAndAccount = new Scenario
	{
		Id = "cups.output.banner-and-account",
		Area = ScenarioArea.Rendering,
		Title = "A three-page PDF to CUPS-PDF with a start banner and an account, where CUPS lists them, uses four impressions, the banner's and the pages', and CUPS-PDF writes the banner",
		Needs = TargetNeeds.CupsServer | TargetNeeds.CupsOutput | TargetNeeds.CupsContainer,
		RunAsync = OutputScenarios.CupsBannerAndAccountAsync
	};

	/// <summary>
	/// Microsoft Print to PDF prints on the chosen paper, turned for landscape, with the content intact.
	/// </summary>
	public static readonly Scenario WindowsPaperAndOrientation = new Scenario
	{
		Id = "windows.output.paper-and-orientation",
		Area = ScenarioArea.Rendering,
		Title = "Microsoft Print to PDF prints a colour page with its content and colour intact, on A5 when chosen, and on a landscape page when landscape is",
		Needs = TargetNeeds.MicrosoftPrintToPdf,
		RunAsync = OutputScenarios.WindowsPaperAndOrientationAsync
	};

	/// <summary>
	/// Microsoft Print to PDF prints each copy.
	/// </summary>
	public static readonly Scenario WindowsCopies = new Scenario
	{
		Id = "windows.output.copies",
		Area = ScenarioArea.Rendering,
		Title = "Two copies of a one-page PDF to Microsoft Print to PDF come out as two pages, each with the page's content",
		Needs = TargetNeeds.MicrosoftPrintToPdf,
		RunAsync = OutputScenarios.WindowsCopiesAsync
	};

	/// <summary>
	/// Microsoft Print to PDF prints only the pages chosen (ADR 0056).
	/// </summary>
	public static readonly Scenario WindowsPageRanges = new Scenario
	{
		Id = "windows.output.page-ranges",
		Area = ScenarioArea.Rendering,
		Title = "Pages 2 and 3 of a three-page PDF, at draft quality, to Microsoft Print to PDF come out as two pages with text on each",
		Needs = TargetNeeds.MicrosoftPrintToPdf,
		RunAsync = OutputScenarios.WindowsPageRangesAsync
	};

	/// <summary>
	/// Latiprimere places several pages on each sheet on the GDI path, so any driver prints them (ADR 0083).
	/// </summary>
	public static readonly Scenario WindowsPagesPerSheet = new Scenario
	{
		Id = "windows.output.pages-per-sheet",
		Area = ScenarioArea.Rendering,
		Title = "A three-page PDF at four pages per sheet to Microsoft Print to PDF comes out as one portrait page with text on it, which the driver doesn't place itself",
		Needs = TargetNeeds.MicrosoftPrintToPdf,
		RunAsync = OutputScenarios.WindowsPagesPerSheetAsync
	};

	/// <summary>
	/// A booklet is laid out by Latiprimere for any Windows driver: two pages turned side by side on each side of the
	/// sheet (ADR 0084).
	/// </summary>
	public static readonly Scenario WindowsBooklet = new Scenario
	{
		Id = "windows.output.booklet",
		Area = ScenarioArea.Rendering,
		Title = "A three-page PDF printed as a booklet to Microsoft Print to PDF, padded to four pages, comes out as the two sides of one portrait sheet, the front with less ink than the back as it holds the blank page",
		Needs = TargetNeeds.MicrosoftPrintToPdf,
		RunAsync = OutputScenarios.WindowsBookletAsync
	};

	/// <summary>
	/// Two PDFs in one job to CUPS-PDF, two-sided: combined into one, with a blank page so the second starts on a new
	/// sheet (ADR 0087).
	/// </summary>
	public static readonly Scenario CupsSeveralDocuments = new Scenario
	{
		Id = "cups.output.several-documents",
		Area = ScenarioArea.Rendering,
		Title = "A one-page PDF and a three-page PDF in one two-sided job to CUPS-PDF come out as one file of five pages, the second blank so the three-page PDF starts on a new sheet",
		Needs = TargetNeeds.CupsServer | TargetNeeds.CupsOutput | TargetNeeds.CupsContainer,
		RunAsync = OutputScenarios.CupsSeveralDocumentsAsync
	};

	/// <summary>
	/// A text cover sheet and a PDF in one job to Microsoft Print to PDF: one job in the queue, one file (ADR 0087).
	/// </summary>
	public static readonly Scenario WindowsSeveralDocuments = new Scenario
	{
		Id = "windows.output.several-documents",
		Area = ScenarioArea.Rendering,
		Title = "A text cover sheet and a three-page PDF in one job to Microsoft Print to PDF come out as one file of four pages, the cover first",
		Needs = TargetNeeds.MicrosoftPrintToPdf,
		RunAsync = OutputScenarios.WindowsSeveralDocumentsAsync
	};

	/// <summary>
	/// Microsoft Print to PDF prints in grey when monochrome is chosen, and in colour when colour is.
	/// </summary>
	public static readonly Scenario WindowsColourMode = new Scenario
	{
		Id = "windows.output.colour-mode",
		Area = ScenarioArea.Rendering,
		Title = "Microsoft Print to PDF prints a colour page with no colour when monochrome is chosen, though the driver ignores the DEVMODE's colour setting, and keeps its colour when colour is",
		Needs = TargetNeeds.MicrosoftPrintToPdf,
		RunAsync = OutputScenarios.WindowsColourModeAsync
	};

	/// <summary>
	/// Microsoft Print to PDF takes its paper from a Print Ticket, and a typed option wins over the ticket (ADR 0031).
	/// </summary>
	public static readonly Scenario WindowsPrintTicket = new Scenario
	{
		Id = "windows.output.print-ticket",
		Area = ScenarioArea.Rendering,
		Title = "A Print Ticket in windows:print-ticket puts Microsoft Print to PDF's page on A5, and a paper size chosen in the options wins over the ticket's",
		Needs = TargetNeeds.MicrosoftPrintToPdf,
		RunAsync = OutputScenarios.WindowsPrintTicketAsync
	};

	/// <summary>
	/// A delta Print Ticket that asks for A5 paper and nothing else.
	/// </summary>
	private const string A5PrintTicket = """
		<?xml version="1.0" encoding="utf-8"?>
		<psf:PrintTicket xmlns:psf="http://schemas.microsoft.com/windows/2003/08/printing/printschemaframework" xmlns:psk="http://schemas.microsoft.com/windows/2003/08/printing/printschemakeywords" version="1">
		  <psf:Feature name="psk:PageMediaSize">
		    <psf:Option name="psk:ISOA5" />
		  </psf:Feature>
		</psf:PrintTicket>
		""";

	/// <summary>
	/// The most a page's ink may differ from the source's, as a share of it, for its content to count as intact on
	/// paper of the same shape: allows for scaling to fit and for anti-aliasing.
	/// </summary>
	private const double InkTolerance = 0.3;

	/// <summary>
	/// The colour share above which a page counts as printed in colour; the test page is about 8%.
	/// </summary>
	private const double HasColour = 0.02;

	/// <summary>
	/// The colour share below which a page counts as printed without colour.
	/// </summary>
	private const double NoColour = 0.005;

	/// <summary>
	/// The ink share above which a page counts as not blank.
	/// </summary>
	private const double NotBlank = 0.02;

	/// <summary>
	/// Runs <see cref="CupsPaper"/>.
	/// </summary>
	/// <param name="context">The scenario's context.</param>
	/// <returns>A task that completes when the scenario has run.</returns>
	private static async Task CupsPaperAsync(ScenarioContext context)
	{
		await using CatalogFixture fixture = context.CreateCatalog();
		IPrinter printer = await fixture.Catalog.GetPrinterAsync(TestPrinters.CupsPdf, context.CancellationToken);
		PdfPage source = OutputScenarios.InspectSourcePage(context);
		PrinterCapabilities capabilities = await printer.GetCapabilitiesAsync(context.CancellationToken);
		MediaSize? letter = capabilities.MediaSizes.FirstOrDefault(size => size.Name == "na_letter_8.5x11in");
		context.Require("the capabilities include Letter", letter is not null);

		PdfPage onDefault = (await PdfPrinters.PrintToCupsPdfAsync(context, printer, TestDocuments.MixedOnePage, PrintOptions.Default, "default")).Pages.Single();
		context.Check("by default the page is A4, portrait", onDefault.IsPaper(210, 297) && !onDefault.IsLandscape, onDefault.ToString());
		OutputScenarios.CheckContent(context, "on A4", source, onDefault);

		PdfPage onLetter = (await PdfPrinters.PrintToCupsPdfAsync(context, printer, TestDocuments.MixedOnePage, new PrintOptions { MediaSize = letter }, "letter")).Pages.Single();
		context.Check("with Letter chosen the page is Letter, 216 x 279 mm", onLetter.IsPaper(215.9, 279.4), onLetter.ToString());
		OutputScenarios.CheckContent(context, "on Letter", source, onLetter);
	}

	/// <summary>
	/// Runs <see cref="CupsColourMode"/>.
	/// </summary>
	/// <param name="context">The scenario's context.</param>
	/// <returns>A task that completes when the scenario has run.</returns>
	private static async Task CupsColourModeAsync(ScenarioContext context)
	{
		await using CatalogFixture fixture = context.CreateCatalog();
		IPrinter printer = await fixture.Catalog.GetPrinterAsync(TestPrinters.CupsPdf, context.CancellationToken);

		PdfPage mono = (await PdfPrinters.PrintToCupsPdfAsync(context, printer, TestDocuments.MixedOnePage, new PrintOptions { ColorMode = ColorMode.Monochrome }, "monochrome")).Pages.Single();
		context.Check("with monochrome, the page has content", mono.Ink > OutputScenarios.NotBlank, mono.ToString());
		context.Check("with monochrome, the page has no colour", mono.Colour < OutputScenarios.NoColour, OutputScenarios.Percent(mono.Colour));

		PdfPage colour = (await PdfPrinters.PrintToCupsPdfAsync(context, printer, TestDocuments.MixedOnePage, new PrintOptions { ColorMode = ColorMode.Color }, "colour")).Pages.Single();
		context.Check("with colour, the page keeps its colour", colour.Colour > OutputScenarios.HasColour, OutputScenarios.Percent(colour.Colour));
	}

	/// <summary>
	/// Runs <see cref="CupsPageRanges"/>.
	/// </summary>
	/// <param name="context">The scenario's context.</param>
	/// <returns>A task that completes when the scenario has run.</returns>
	private static async Task CupsPageRangesAsync(ScenarioContext context)
	{
		await using CatalogFixture fixture = context.CreateCatalog();
		IPrinter printer = await fixture.Catalog.GetPrinterAsync(TestPrinters.CupsPdf, context.CancellationToken);
		PrintOptions options = new PrintOptions { PageRanges = [new PageRange(2, 3)] };

		PdfSummary summary = await PdfPrinters.PrintToCupsPdfAsync(context, printer, TestDocuments.ThreePages, options, "page-ranges");
		context.CheckEqual("pages 2 and 3 come out as two pages", 2, summary.PageCount);

		for (int index = 0; index < summary.PageCount; index++)
		{
			context.Check($"page {index + 1} has text on it", summary.Pages[index].Ink > OutputScenarios.NotBlank, summary.Pages[index].ToString());
		}
	}

	/// <summary>
	/// Runs <see cref="CupsSeveralDocuments"/>.
	/// </summary>
	/// <param name="context">The scenario's context.</param>
	/// <returns>A task that completes when the scenario has run.</returns>
	private static async Task CupsSeveralDocumentsAsync(ScenarioContext context)
	{
		await using CatalogFixture fixture = context.CreateCatalog();
		IPrinter printer = await fixture.Catalog.GetPrinterAsync(TestPrinters.CupsPdf, context.CancellationToken);
		using FileStream cover = TestDocuments.Open(TestDocuments.MixedOnePage);
		using FileStream body = TestDocuments.Open(TestDocuments.ThreePages);
		PrintOptions options = new PrintOptions { Duplex = DuplexMode.LongEdge };

		(PdfSummary summary, _) = await PdfPrinters.PrintToCupsPdfWithStatusAsync(context, [PrintContent.FromPdf(cover), PrintContent.FromPdf(body)], printer, options, "several-documents");
		context.CheckEqual("the two documents come out as five pages in one file", 5, summary.PageCount);

		for (int index = 0; index < summary.PageCount; index++)
		{
			bool isBlank = summary.Pages[index].Ink <= OutputScenarios.NotBlank;
			context.Check(index == 1 ? "page 2 is blank, so the second document starts on a new sheet" : $"page {index + 1} has ink on it", index == 1 ? isBlank : !isBlank, summary.Pages[index].ToString());
		}
	}

	/// <summary>
	/// Runs <see cref="CupsBannerAndAccount"/>.
	/// </summary>
	/// <param name="context">The scenario's context.</param>
	/// <returns>A task that completes when the scenario has run.</returns>
	private static async Task CupsBannerAndAccountAsync(ScenarioContext context)
	{
		await using CatalogFixture fixture = context.CreateCatalog();
		IPrinter printer = await fixture.Catalog.GetPrinterAsync(TestPrinters.CupsPdf, context.CancellationToken);
		PrinterCapabilities capabilities = await printer.GetCapabilitiesAsync(context.CancellationToken);
		context.Note($"CUPS-PDF lists banner pages {string.Join(", ", capabilities.BannerPages)}; account {capabilities.SupportsAccountId?.ToString() ?? "not reported"}");

		// Not yet tried against the container (OL-6): which of these CUPS-PDF lists is recorded above
		context.Require("CUPS-PDF lists a start banner", capabilities.BannerPages.Contains(BannerPages.Start));

		PrintOptions options = new PrintOptions
		{
			BannerPages = BannerPages.Start,
			AccountId = capabilities.SupportsAccountId == true ? "sales" : null,
		};

		(PdfSummary summary, PrintJobStatus status) = await PdfPrinters.PrintToCupsPdfWithStatusAsync(context, printer, TestDocuments.ThreePages, options, "banner-and-account");
		context.CheckEqual("CUPS counts four impressions for three pages and the banner", 4, status.ImpressionsCompleted);

		// CUPS runs the banner through the backend apart from the document, and CUPS-PDF writes the first it's given
		// into the job's file: the banner alone, a page of text, where a job without one writes its three pages
		context.CheckEqual("CUPS-PDF's file is the banner, one page", 1, summary.PageCount);
		context.Check("the banner page has text on it", summary.Pages[0].Ink > OutputScenarios.NotBlank, summary.Pages[0].ToString());
	}

	/// <summary>
	/// Runs <see cref="WindowsPaperAndOrientation"/>.
	/// </summary>
	/// <param name="context">The scenario's context.</param>
	/// <returns>A task that completes when the scenario has run.</returns>
	private static async Task WindowsPaperAndOrientationAsync(ScenarioContext context)
	{
		await using CatalogFixture fixture = context.CreateCatalog();
		IPrinter printer = await fixture.Catalog.GetPrinterAsync(TestPrinters.MicrosoftPrintToPdf, context.CancellationToken);
		PdfPage source = OutputScenarios.InspectSourcePage(context);
		PrinterCapabilities capabilities = await printer.GetCapabilitiesAsync(context.CancellationToken);
		MediaSize? a4 = capabilities.MediaSizes.FirstOrDefault(size => size.Name == "iso_a4_210x297mm");
		MediaSize? a5 = capabilities.MediaSizes.FirstOrDefault(size => size.Name == "iso_a5_148x210mm");
		context.Require("the capabilities include A4 and A5", a4 is not null && a5 is not null);

		// A4 chosen, since the driver's default paper depends on the PC's region
		PdfPage onA4 = (await PdfPrinters.PrintToMicrosoftPdfAsync(context, printer, TestDocuments.MixedOnePage, new PrintOptions { MediaSize = a4 }, "a4")).Pages.Single();
		context.Check("with A4 chosen the page is A4, portrait", onA4.IsPaper(210, 297) && !onA4.IsLandscape, onA4.ToString());
		OutputScenarios.CheckContent(context, "on A4", source, onA4);

		PdfPage onA5 = (await PdfPrinters.PrintToMicrosoftPdfAsync(context, printer, TestDocuments.MixedOnePage, new PrintOptions { MediaSize = a5 }, "a5")).Pages.Single();
		context.Check("with A5 chosen the page is A5, 148 x 210 mm", onA5.IsPaper(148, 210), onA5.ToString());
		OutputScenarios.CheckContent(context, "on A5", source, onA5);

		PrintOptions landscapeOptions = new PrintOptions { MediaSize = a4, Orientation = PageOrientation.Landscape };
		PdfPage landscape = (await PdfPrinters.PrintToMicrosoftPdfAsync(context, printer, TestDocuments.MixedOnePage, landscapeOptions, "landscape")).Pages.Single();
		context.Check("with landscape the page is A4 turned, 297 x 210 mm", landscape.IsPaper(210, 297) && landscape.IsLandscape, landscape.ToString());

		// The portrait page is scaled down to fit across the landscape one, so it covers less of it
		context.Check("with landscape the page has content", landscape.Ink > OutputScenarios.NotBlank, landscape.ToString());
	}

	/// <summary>
	/// Runs <see cref="WindowsPrintTicket"/>.
	/// </summary>
	/// <param name="context">The scenario's context.</param>
	/// <returns>A task that completes when the scenario has run.</returns>
	private static async Task WindowsPrintTicketAsync(ScenarioContext context)
	{
		await using CatalogFixture fixture = context.CreateCatalog();
		IPrinter printer = await fixture.Catalog.GetPrinterAsync(TestPrinters.MicrosoftPrintToPdf, context.CancellationToken);
		PdfPage source = OutputScenarios.InspectSourcePage(context);
		PrinterCapabilities capabilities = await printer.GetCapabilitiesAsync(context.CancellationToken);
		MediaSize? a4 = capabilities.MediaSizes.FirstOrDefault(size => size.Name == "iso_a4_210x297mm");
		context.Require("the capabilities include A4", a4 is not null);

		Dictionary<string, string> ticket = new Dictionary<string, string> { ["windows:print-ticket"] = OutputScenarios.A5PrintTicket };

		PrintOptions ticketOnly = new PrintOptions { VendorOptions = ticket };
		PdfPage onA5 = (await PdfPrinters.PrintToMicrosoftPdfAsync(context, printer, TestDocuments.MixedOnePage, ticketOnly, "ticket-a5")).Pages.Single();
		context.Check("with the ticket asking for A5 the page is A5, 148 x 210 mm", onA5.IsPaper(148, 210), onA5.ToString());
		OutputScenarios.CheckContent(context, "on the ticket's A5", source, onA5);

		PrintOptions typedWins = new PrintOptions { MediaSize = a4, VendorOptions = ticket };
		PdfPage onA4 = (await PdfPrinters.PrintToMicrosoftPdfAsync(context, printer, TestDocuments.MixedOnePage, typedWins, "ticket-a4")).Pages.Single();
		context.Check("with A4 chosen in the options as well, the page is A4", onA4.IsPaper(210, 297), onA4.ToString());
	}

	/// <summary>
	/// Runs <see cref="WindowsCopies"/>.
	/// </summary>
	/// <param name="context">The scenario's context.</param>
	/// <returns>A task that completes when the scenario has run.</returns>
	private static async Task WindowsCopiesAsync(ScenarioContext context)
	{
		await using CatalogFixture fixture = context.CreateCatalog();
		IPrinter printer = await fixture.Catalog.GetPrinterAsync(TestPrinters.MicrosoftPrintToPdf, context.CancellationToken);
		PdfPage source = OutputScenarios.InspectSourcePage(context);

		PdfSummary summary = await PdfPrinters.PrintToMicrosoftPdfAsync(context, printer, TestDocuments.MixedOnePage, new PrintOptions { Copies = 2 }, "copies");
		context.CheckEqual("two copies come out as two pages", 2, summary.PageCount);

		for (int index = 0; index < summary.PageCount; index++)
		{
			OutputScenarios.CheckContent(context, $"in copy {index + 1}", source, summary.Pages[index]);
		}
	}

	/// <summary>
	/// Runs <see cref="WindowsPageRanges"/>.
	/// </summary>
	/// <param name="context">The scenario's context.</param>
	/// <returns>A task that completes when the scenario has run.</returns>
	private static async Task WindowsPageRangesAsync(ScenarioContext context)
	{
		await using CatalogFixture fixture = context.CreateCatalog();
		IPrinter printer = await fixture.Catalog.GetPrinterAsync(TestPrinters.MicrosoftPrintToPdf, context.CancellationToken);
		PrintOptions options = new PrintOptions { PageRanges = [new PageRange(2, 3)], Quality = PrintQuality.Draft };

		PdfSummary summary = await PdfPrinters.PrintToMicrosoftPdfAsync(context, printer, TestDocuments.ThreePages, options, "page-ranges");
		context.CheckEqual("pages 2 and 3 come out as two pages", 2, summary.PageCount);

		for (int index = 0; index < summary.PageCount; index++)
		{
			context.Check($"page {index + 1} has text on it", summary.Pages[index].Ink > OutputScenarios.NotBlank, summary.Pages[index].ToString());
		}
	}

	/// <summary>
	/// Runs <see cref="WindowsPagesPerSheet"/>.
	/// </summary>
	/// <param name="context">The scenario's context.</param>
	/// <returns>A task that completes when the scenario has run.</returns>
	private static async Task WindowsPagesPerSheetAsync(ScenarioContext context)
	{
		await using CatalogFixture fixture = context.CreateCatalog();
		IPrinter printer = await fixture.Catalog.GetPrinterAsync(TestPrinters.MicrosoftPrintToPdf, context.CancellationToken);
		PrintOptions options = new PrintOptions { MediaSize = MediaSize.A4, PagesPerSheet = 4 };

		PdfSummary summary = await PdfPrinters.PrintToMicrosoftPdfAsync(context, printer, TestDocuments.ThreePages, options, "pages-per-sheet");
		context.CheckEqual("three pages come out on one sheet", 1, summary.PageCount);

		if (summary.PageCount == 1)
		{
			PdfPage sheet = summary.Pages[0];
			context.Check("the sheet is portrait, the paper's own shape", sheet.Size.HeightPoints > sheet.Size.WidthPoints, sheet.ToString());
			context.Check("and has text on it", sheet.Ink > OutputScenarios.NotBlank, sheet.ToString());
		}
	}

	/// <summary>
	/// Runs <see cref="WindowsSeveralDocuments"/>.
	/// </summary>
	/// <param name="context">The scenario's context.</param>
	/// <returns>A task that completes when the scenario has run.</returns>
	private static async Task WindowsSeveralDocumentsAsync(ScenarioContext context)
	{
		await using CatalogFixture fixture = context.CreateCatalog();
		IPrinter printer = await fixture.Catalog.GetPrinterAsync(TestPrinters.MicrosoftPrintToPdf, context.CancellationToken);
		using FileStream body = TestDocuments.Open(TestDocuments.ThreePages);
		PrintContent cover = PrintContent.FromText("Latiprimere end-to-end: a cover sheet, then a three-page PDF, in one job");
		PrintOptions options = new PrintOptions { MediaSize = MediaSize.A4 };

		PdfSummary summary = await PdfPrinters.PrintToMicrosoftPdfAsync(context, [cover, PrintContent.FromPdf(body)], printer, options, "several-documents");
		context.CheckEqual("the cover sheet and the PDF come out as four pages in one file", 4, summary.PageCount);

		// The cover is one line of text, a few thousandths of the page
		for (int index = 0; index < summary.PageCount; index++)
		{
			double least = index == 0 ? 0 : OutputScenarios.NotBlank;
			context.Check(index == 0 ? "the cover sheet comes first, with its line of text" : $"page {index + 1} has ink on it", summary.Pages[index].Ink > least, summary.Pages[index].ToString());
		}
	}

	/// <summary>
	/// Runs <see cref="WindowsBooklet"/>.
	/// </summary>
	/// <param name="context">The scenario's context.</param>
	/// <returns>A task that completes when the scenario has run.</returns>
	private static async Task WindowsBookletAsync(ScenarioContext context)
	{
		await using CatalogFixture fixture = context.CreateCatalog();
		IPrinter printer = await fixture.Catalog.GetPrinterAsync(TestPrinters.MicrosoftPrintToPdf, context.CancellationToken);
		PrintOptions options = new PrintOptions { MediaSize = MediaSize.A4, Booklet = true };

		PdfSummary summary = await PdfPrinters.PrintToMicrosoftPdfAsync(context, printer, TestDocuments.ThreePages, options, "booklet");

		// The driver writes each side as a page, the paper's own shape with the two pages turned on it, as for pages
		// per sheet (ADR 0083): the front holds pages 4, a blank, and 1, the back pages 2 and 3
		context.CheckEqual("four pages come out on the two sides of one sheet", 2, summary.PageCount);

		if (summary.PageCount == 2)
		{
			PdfPage front = summary.Pages[0];
			PdfPage back = summary.Pages[1];
			context.Check("each side is portrait, the paper's own shape", front.Size.HeightPoints > front.Size.WidthPoints && back.Size.HeightPoints > back.Size.WidthPoints, $"{front}; {back}");
			context.Check("the front has text on it", front.Ink > OutputScenarios.NotBlank, front.ToString());
			context.Check("and less than the back, as one of its pages is the blank", front.Ink < back.Ink * 0.75, $"{front}; {back}");
		}
	}

	/// <summary>
	/// Runs <see cref="WindowsColourMode"/>.
	/// </summary>
	/// <param name="context">The scenario's context.</param>
	/// <returns>A task that completes when the scenario has run.</returns>
	private static async Task WindowsColourModeAsync(ScenarioContext context)
	{
		await using CatalogFixture fixture = context.CreateCatalog();
		IPrinter printer = await fixture.Catalog.GetPrinterAsync(TestPrinters.MicrosoftPrintToPdf, context.CancellationToken);

		PdfPage colour = (await PdfPrinters.PrintToMicrosoftPdfAsync(context, printer, TestDocuments.MixedOnePage, new PrintOptions { ColorMode = ColorMode.Color }, "colour")).Pages.Single();
		context.Check("with colour, the page keeps its colour", colour.Colour > OutputScenarios.HasColour, OutputScenarios.Percent(colour.Colour));

		PdfPage mono = (await PdfPrinters.PrintToMicrosoftPdfAsync(context, printer, TestDocuments.MixedOnePage, new PrintOptions { ColorMode = ColorMode.Monochrome }, "monochrome")).Pages.Single();
		context.Check("with monochrome, the page has content", mono.Ink > OutputScenarios.NotBlank, mono.ToString());
		context.Check("with monochrome, the page has no colour", mono.Colour < OutputScenarios.NoColour, OutputScenarios.Percent(mono.Colour));
	}

	/// <summary>
	/// Checks that a printed page has the source page's content: not blank, its ink within
	/// <see cref="InkTolerance"/> of the source's, and its colour kept.
	/// </summary>
	/// <param name="context">The scenario.</param>
	/// <param name="where">Which page, for the checks' names, such as <c>on A4</c>.</param>
	/// <param name="source">The source page.</param>
	/// <param name="printed">The printed page.</param>
	private static void CheckContent(ScenarioContext context, string where, PdfPage source, PdfPage printed)
	{
		double ratio = printed.Ink / source.Ink;
		string detail = string.Create(CultureInfo.InvariantCulture, $"ink {OutputScenarios.Percent(printed.Ink)} against {OutputScenarios.Percent(source.Ink)} sent");
		context.Check($"{where}, the content arrives intact", ratio >= 1 - OutputScenarios.InkTolerance && ratio <= 1 + OutputScenarios.InkTolerance, detail);
		context.Check($"{where}, the colour arrives", printed.Colour > OutputScenarios.HasColour, OutputScenarios.Percent(printed.Colour));
	}

	/// <summary>
	/// Reads the test page as it is sent, and notes it.
	/// </summary>
	/// <param name="context">The scenario.</param>
	/// <returns>Its only page.</returns>
	private static PdfPage InspectSourcePage(ScenarioContext context)
	{
		PdfPage source = PdfPrinters.InspectSource(TestDocuments.MixedOnePage).Pages.Single();
		context.Note($"Sent: {source}");

		return source;
	}

	/// <summary>
	/// Formats a share as a percentage.
	/// </summary>
	/// <param name="share">The share, from 0 to 1.</param>
	/// <returns>The percentage, such as <c>8.2%</c>.</returns>
	private static string Percent(double share)
	{
		return share.ToString("P1", CultureInfo.InvariantCulture);
	}
}
