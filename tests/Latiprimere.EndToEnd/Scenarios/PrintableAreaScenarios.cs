using Latiprimere.EndToEnd.Support;
using Latiprimere.FakeIppPrinter;
using Latiprimere.Testing.Fixtures;
using SharpIpp.Protocol.Models;

namespace Latiprimere.EndToEnd.Scenarios;

/// <summary>
/// Where printers can print on each paper size, and borderless printing (ADR 0061), over direct IPP, through CUPS and
/// on the Windows spooler.
/// </summary>
public static class PrintableAreaScenarios
{
	/// <summary>
	/// A printer's <c>media-col-database</c> becomes each listed size's printable area.
	/// </summary>
	public static readonly Scenario IppPrintableAreas = new Scenario
	{
		Id = "ipp.capabilities.printable-areas",
		Area = ScenarioArea.Capabilities,
		Title = "A printer listing A4 in two trays and 4 x 6 inches with and without margins gives A4 the larger margin on each side and 4 x 6 borderless, in the capabilities and for one size; Legal, which it gives no margins for, has none",
		Needs = TargetNeeds.None,
		RunAsync = PrintableAreaScenarios.IppPrintableAreasAsync
	};

	/// <summary>
	/// A borderless job goes with zero margins in <c>media-col</c>, and one for a size that can't be is refused.
	/// </summary>
	public static readonly Scenario IppBorderless = new Scenario
	{
		Id = "ipp.submission.borderless",
		Area = ScenarioArea.Submission,
		Title = "A borderless PDF on 4 x 6 inches reaches the printer with media-col giving the size and four zero margins; a borderless A4, which the printer gives only with margins, is refused with NotSupportedException before anything is sent",
		Needs = TargetNeeds.None,
		RunAsync = PrintableAreaScenarios.IppBorderlessAsync
	};

	/// <summary>
	/// A <c>media-col-database</c> past SharpIppNext's usual limit on attributes is still read.
	/// </summary>
	public static readonly Scenario IppLargeDatabase = new Scenario
	{
		Id = "ipp.capabilities.large-media-col-database",
		Area = ScenarioArea.Capabilities,
		Title = "A printer whose media-col-database holds 400 entries, about 8,400 attributes, past the 5,000 other answers may hold, still has its capabilities read, with A4's margins",
		Needs = TargetNeeds.None,
		RunAsync = PrintableAreaScenarios.IppLargeDatabaseAsync
	};

	/// <summary>
	/// Microsoft Print to PDF has no margins, so it prints borderless.
	/// </summary>
	public static readonly Scenario WindowsBorderless = new Scenario
	{
		Id = "windows.output.borderless",
		Area = ScenarioArea.Rendering,
		Title = "Microsoft Print to PDF gives A4 no margins, so it can be borderless, and a borderless PDF to it comes out as its one page of line art; its capabilities list no printable areas, as Windows reads one size when asked",
		Needs = TargetNeeds.MicrosoftPrintToPdf,
		RunAsync = PrintableAreaScenarios.WindowsBorderlessAsync
	};

	/// <summary>
	/// A CUPS queue lists its sizes' printable areas.
	/// </summary>
	public static readonly Scenario CupsPrintableAreas = new Scenario
	{
		Id = "cups.capabilities.printable-areas",
		Area = ScenarioArea.Capabilities,
		Title = "The CUPS Virtual-IPP queue in front of ippeveprinter lists a printable area for its sizes, and A4's agrees with what GetPrintableAreaAsync gives; which sizes can be borderless is recorded. The CUPS-PDF queue, whose PPD gives sizes in whole points, has an area for A4 too, where there is one",
		Needs = TargetNeeds.CupsServer,
		RunAsync = PrintableAreaScenarios.CupsPrintableAreasAsync
	};

	private static readonly MediaSize A4 = new MediaSize { Name = "iso_a4_210x297mm", DisplayName = "A4", WidthMillimeters = 210, HeightMillimeters = 297 };

	/// <summary>
	/// Runs <see cref="IppPrintableAreas"/>.
	/// </summary>
	/// <param name="context">The scenario's context.</param>
	/// <returns>A task that completes when the scenario has run.</returns>
	private static async Task IppPrintableAreasAsync(ScenarioContext context)
	{
		await using FakePrinter fake = await FakePrinters.StartAsync(context, new FakePrinterOptions { Profile = await PrintableAreaScenarios.CreateProfileAsync(context) });
		await using CatalogFixture fixture = FakePrinters.CreateCatalog(fake.PrinterUri);
		IPrinter printer = await fixture.Catalog.GetPrinterAsync(FakePrinters.GetPrinterId(fake), context.CancellationToken);

		PrinterCapabilities capabilities = await printer.GetCapabilitiesAsync(context.CancellationToken);
		context.Note("Printable areas: " + string.Join("; ", capabilities.PrintableAreas.Select(PrintableAreaScenarios.Describe)));

		PrintableArea? a4 = capabilities.FindPrintableArea(PrintableAreaScenarios.A4);
		MediaSize? photoSize = capabilities.MediaSizes.FirstOrDefault(size => size.Name == "na_index-4x6_4x6in");
		context.Require("the capabilities list A4 and 4 x 6 inches", a4 is not null && photoSize is not null);

		PageMargins expected = new PageMargins { TopMillimeters = 3, BottomMillimeters = 16, LeftMillimeters = 4.23, RightMillimeters = 4.23 };
		context.CheckEqual("A4 has the larger margin on each side of its two trays", expected, a4!.Margins);
		context.Check("A4 can't be borderless", !a4.CanPrintBorderless);

		// One size alone is answered from the margins the capabilities have just read, without asking again
		int requestsBefore = fake.GetRequests(IppOperation.GetPrinterAttributes).Count;
		PrintableArea? photo = await printer.GetPrintableAreaAsync(photoSize!, context.CancellationToken);
		context.Check("4 x 6 inches can be borderless, asked for alone", photo?.CanPrintBorderless == true, photo is null ? "none" : PrintableAreaScenarios.Describe(photo));
		context.CheckEqual("asking for it alone sends no request", requestsBefore, fake.GetRequests(IppOperation.GetPrinterAttributes).Count);
		context.CheckEqual("its margins are those of its entry with margins", 3.3, photo?.Margins.TopMillimeters);

		context.Check("Legal, given no margins, has no area", capabilities.PrintableAreas.All(area => area.Size.Name != "na_legal_8.5x14in"));
		// Each read of the capabilities asks for the margins afresh, in a request of their own
		List<IReadOnlyList<string>> marginRequests = fake.GetRequests(IppOperation.GetPrinterAttributes)
			.Select(request => request.Find("requested-attributes")?.Values ?? [])
			.Where(requested => requested.Contains("media-col-database"))
			.ToList();

		context.Check("the margins were asked for", marginRequests.Count > 0);
		context.Check("never with the capabilities, only with the other margin attributes and media-supported", marginRequests.All(requested => requested.All(name => name is "media-col-database" or "media-supported" || (name.StartsWith("media-", StringComparison.Ordinal) && name.EndsWith("-margin-supported", StringComparison.Ordinal)))), string.Join(" | ", marginRequests.Select(requested => string.Join(",", requested))));

		await FakePrinters.SaveRequestsAsync(context, fake);
	}

	/// <summary>
	/// Runs <see cref="IppBorderless"/>.
	/// </summary>
	/// <param name="context">The scenario's context.</param>
	/// <returns>A task that completes when the scenario has run.</returns>
	private static async Task IppBorderlessAsync(ScenarioContext context)
	{
		await using FakePrinter fake = await FakePrinters.StartAsync(context, new FakePrinterOptions { Profile = await PrintableAreaScenarios.CreateProfileAsync(context) });
		await using CatalogFixture fixture = FakePrinters.CreateCatalog(fake.PrinterUri);
		IPrinter printer = await fixture.Catalog.GetPrinterAsync(FakePrinters.GetPrinterId(fake), context.CancellationToken);
		PrinterCapabilities capabilities = await printer.GetCapabilitiesAsync(context.CancellationToken);
		MediaSize? photoSize = capabilities.MediaSizes.FirstOrDefault(size => size.Name == "na_index-4x6_4x6in");
		context.Require("the capabilities list 4 x 6 inches", photoSize is not null);

		using (FileStream document = TestDocuments.Open(TestDocuments.LineArt))
		{
			IPrintJob job = await printer.SubmitAsync(PrintContent.FromPdf(document), new PrintOptions { MediaSize = photoSize, Borderless = true }, context.CancellationToken);
			PrintJobStatus status = await JobFollower.WaitUntilFinishedAsync(context, job);
			context.CheckEqual("the borderless job completes", PrintJobState.Completed, status.State);
		}

		RecordedRequest printJob = fake.GetRequests(IppOperation.PrintJob).Single();
		string mediaCol = printJob.Find("media-col")?.Value ?? string.Empty;
		context.Check("media-col gives 4 x 6 inches as 10160 x 15240", mediaCol.Contains("x-dimension=10160", StringComparison.Ordinal) && mediaCol.Contains("y-dimension=15240", StringComparison.Ordinal), mediaCol);

		foreach (string margin in (string[])["media-top-margin=0", "media-bottom-margin=0", "media-left-margin=0", "media-right-margin=0"])
		{
			context.Check($"media-col has {margin}", mediaCol.Contains(margin, StringComparison.Ordinal), mediaCol);
		}

		context.Check("media isn't sent as well", printJob.Find("media") is null);

		using FileStream a4Document = TestDocuments.Open(TestDocuments.LineArt);
		NotSupportedException? refused = null;

		try
		{
			await printer.SubmitAsync(PrintContent.FromPdf(a4Document), new PrintOptions { MediaSize = PrintableAreaScenarios.A4, Borderless = true }, context.CancellationToken);
		}
		catch (NotSupportedException exception)
		{
			refused = exception;
		}

		await FakePrinters.SaveRequestsAsync(context, fake);
		context.Check("a borderless A4 is refused with NotSupportedException naming the size", refused?.Message.Contains("iso_a4_210x297mm", StringComparison.Ordinal) == true, refused?.Message);
		context.CheckEqual("no second Print-Job is sent", 1, fake.GetRequests(IppOperation.PrintJob).Count);
	}

	/// <summary>
	/// Runs <see cref="IppLargeDatabase"/>.
	/// </summary>
	/// <param name="context">The scenario's context.</param>
	/// <returns>A task that completes when the scenario has run.</returns>
	private static async Task IppLargeDatabaseAsync(ScenarioContext context)
	{
		// A4 in 400 trays, each entry about 21 attributes, as a large office printer's trays and kinds of paper add up
		(int Width, int Height, int Top, int Bottom, int Left, int Right, string? Source)[] entries = Enumerable.Range(1, 400)
			.Select(tray => (21000, 29700, 423, 423, 423, 423, (string?)$"tray-{tray}"))
			.ToArray();

		FakePrinterProfile profile = (await FakePrinterProfile.LoadIppeveprinterAsync(context.CancellationToken)).SetMediaColDatabase(entries);

		await using FakePrinter fake = await FakePrinters.StartAsync(context, new FakePrinterOptions { Profile = profile });
		await using CatalogFixture fixture = FakePrinters.CreateCatalog(fake.PrinterUri);
		IPrinter printer = await fixture.Catalog.GetPrinterAsync(FakePrinters.GetPrinterId(fake), context.CancellationToken);

		PrinterCapabilities capabilities = await printer.GetCapabilitiesAsync(context.CancellationToken);
		await FakePrinters.SaveRequestsAsync(context, fake);

		PrintableArea? a4 = capabilities.FindPrintableArea(PrintableAreaScenarios.A4);
		context.Check("the capabilities are read, with paper sizes", capabilities.MediaSizes.Count > 0);
		context.CheckEqual("A4's margins come from the database", 4.23, a4?.Margins.TopMillimeters);
	}

	/// <summary>
	/// Runs <see cref="WindowsBorderless"/>.
	/// </summary>
	/// <param name="context">The scenario's context.</param>
	/// <returns>A task that completes when the scenario has run.</returns>
	private static async Task WindowsBorderlessAsync(ScenarioContext context)
	{
		await using CatalogFixture fixture = context.CreateCatalog();
		IPrinter printer = await fixture.Catalog.GetPrinterAsync(TestPrinters.MicrosoftPrintToPdf, context.CancellationToken);

		PrinterCapabilities capabilities = await printer.GetCapabilitiesAsync(context.CancellationToken);
		context.Check("the capabilities list no printable areas", capabilities.PrintableAreas.Count == 0, capabilities.PrintableAreas.Count.ToString(System.Globalization.CultureInfo.InvariantCulture));
		context.Check("Borderless is among the applied options", printer.AppliedOptions.HasFlag(PrintOptionKinds.Borderless), printer.AppliedOptions.ToString());

		MediaSize? a4 = capabilities.MediaSizes.FirstOrDefault(size => size.Name == PrintableAreaScenarios.A4.Name);
		context.Require("the driver lists A4", a4 is not null);

		PrintableArea? area = await printer.GetPrintableAreaAsync(a4!, context.CancellationToken);
		context.Note("A4: " + (area is null ? "none" : PrintableAreaScenarios.Describe(area)));
		context.CheckEqual("A4 has no margins", PageMargins.None, area?.Margins);
		context.Check("A4 can be borderless", area?.CanPrintBorderless == true);

		PdfSummary summary = await PdfPrinters.PrintToMicrosoftPdfAsync(context, printer, TestDocuments.LineArt, new PrintOptions { MediaSize = a4, Borderless = true }, "borderless");
		context.CheckEqual("the PDF's one page comes out", 1, summary.PageCount);
		context.Check("the page has the line art on it", summary.Pages[0].Ink > 0.001, summary.Pages[0].ToString());
	}

	/// <summary>
	/// Runs <see cref="CupsPrintableAreas"/>.
	/// </summary>
	/// <param name="context">The scenario's context.</param>
	/// <returns>A task that completes when the scenario has run.</returns>
	private static async Task CupsPrintableAreasAsync(ScenarioContext context)
	{
		await using CatalogFixture fixture = context.CreateCatalog();
		IPrinter printer = await fixture.Catalog.GetPrinterAsync(TestPrinters.CupsVirtualIpp, context.CancellationToken);

		PrinterCapabilities capabilities = await printer.GetCapabilitiesAsync(context.CancellationToken);
		context.Note("Printable areas: " + string.Join("; ", capabilities.PrintableAreas.Select(PrintableAreaScenarios.Describe)));
		context.Note("Borderless: " + string.Join(", ", capabilities.PrintableAreas.Where(area => area.CanPrintBorderless).Select(area => area.Size.Name)));
		context.Check("the queue lists a printable area for its sizes", capabilities.PrintableAreas.Count > 0);

		MediaSize? a4 = capabilities.MediaSizes.FirstOrDefault(size => size.Name == PrintableAreaScenarios.A4.Name);
		context.Require("the queue lists A4", a4 is not null);

		PrintableArea? area = await printer.GetPrintableAreaAsync(a4!, context.CancellationToken);
		context.CheckEqual("A4's area, asked for alone, is the capabilities'", capabilities.FindPrintableArea(a4!)?.Margins, area?.Margins);

		if (context.Targets.CupsSetup == CupsTestSetup.Mac)
		{
			context.Note("A Mac has no CUPS-PDF queue, so its areas weren't checked");

			return;
		}

		// A PPD gives A4 as 595 by 842 points, which CUPS lists as 209.9 by 297.04 mm
		IPrinter ppdQueue = await fixture.Catalog.GetPrinterAsync(TestPrinters.CupsPdf, context.CancellationToken);
		PrinterCapabilities ppdCapabilities = await ppdQueue.GetCapabilitiesAsync(context.CancellationToken);
		context.Note("CUPS-PDF printable areas: " + string.Join("; ", ppdCapabilities.PrintableAreas.Select(PrintableAreaScenarios.Describe)));

		MediaSize? ppdA4 = ppdCapabilities.MediaSizes.FirstOrDefault(size => size.Name == PrintableAreaScenarios.A4.Name);
		context.Require("the CUPS-PDF queue lists A4", ppdA4 is not null);
		context.Check("the CUPS-PDF queue's A4 has a printable area", ppdCapabilities.FindPrintableArea(ppdA4!) is not null);
		context.CheckEqual("and the same asked for alone", ppdCapabilities.FindPrintableArea(ppdA4!)?.Margins, (await ppdQueue.GetPrintableAreaAsync(ppdA4!, context.CancellationToken))?.Margins);
	}

	/// <summary>
	/// Makes the profile the IPP scenarios share: ippeveprinter's, with 4 x 6 inches added, and a
	/// <c>media-col-database</c> giving A4 in two trays with different margins, 4 x 6 inches with and without, and
	/// nothing for Legal.
	/// </summary>
	/// <param name="context">The scenario's context.</param>
	/// <returns>The profile.</returns>
	private static async Task<FakePrinterProfile> CreateProfileAsync(ScenarioContext context)
	{
		return (await FakePrinterProfile.LoadIppeveprinterAsync(context.CancellationToken))
			.Set("media-supported", Tag.Keyword, "na_letter_8.5x11in", "na_legal_8.5x14in", "iso_a4_210x297mm", "na_index-4x6_4x6in")
			.SetMediaColDatabase
			(
				(21590, 27940, 635, 635, 635, 635, null),
				(21000, 29700, 300, 1600, 300, 300, "main"),
				(21000, 29700, 300, 500, 423, 423, "by-pass-tray"),
				(10160, 15240, 0, 0, 0, 0, "photo"),
				(10160, 15240, 330, 330, 330, 330, "photo")
			);
	}

	/// <summary>
	/// Describes a printable area for the report.
	/// </summary>
	/// <param name="area">The area.</param>
	/// <returns>Its size and margins, top, bottom, left and right, and whether it can be borderless.</returns>
	private static string Describe(PrintableArea area)
	{
		PageMargins margins = area.Margins;

		return string.Create
		(
			System.Globalization.CultureInfo.InvariantCulture,
			$"{area.Size.Name} {margins.TopMillimeters:0.##}/{margins.BottomMillimeters:0.##}/{margins.LeftMillimeters:0.##}/{margins.RightMillimeters:0.##} mm{(area.CanPrintBorderless ? " or borderless" : string.Empty)}"
		);
	}
}
