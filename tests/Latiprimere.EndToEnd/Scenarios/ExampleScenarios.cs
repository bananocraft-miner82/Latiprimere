using System.Net;
using System.Net.Http.Headers;
using System.Text;
using Latiprimere.EndToEnd.Support;
using Latiprimere.FakeEsclScanner;
using Latiprimere.FakeIppPrinter;
using Latiprimere.Testing.Fakes;
using Latiprimere.Testing.Fixtures;
using Microsoft.Extensions.DependencyInjection;
using SharpIpp.Protocol.Models;

namespace Latiprimere.EndToEnd.Scenarios;

/// <summary>
/// The documentation's examples (<c>samples/Latiprimere.Examples</c>, one file per page of docs/site), run as the
/// program a reader would run, against the test printers. Each prints only to a test printer named on its command
/// line, except <see cref="FirstPrintJob"/>, which uses the default printer and so runs only where that is one.
/// </summary>
public static class ExampleScenarios
{
	/// <summary>
	/// The eight bytes every PNG starts with.
	/// </summary>
	private static readonly byte[] PngSignature = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];

	/// <summary>
	/// "Finding printers" and "Installation": listing with and without dependency injection.
	/// </summary>
	public static readonly Scenario Listing = new Scenario
	{
		Id = "samples.examples.list",
		Area = ScenarioArea.Samples,
		Title = "The listing examples, with and without dependency injection, run and list this machine's test printers",
		Needs = TargetNeeds.None,
		RunAsync = ExampleScenarios.ListingAsync
	};

	/// <summary>
	/// "Reading printer capabilities".
	/// </summary>
	public static readonly Scenario Capabilities = new Scenario
	{
		Id = "samples.examples.capabilities",
		Area = ScenarioArea.Samples,
		Title = "The capabilities example runs against a test printer and shows its paper sizes",
		Needs = TargetNeeds.None,
		RunAsync = ExampleScenarios.CapabilitiesAsync
	};

	/// <summary>
	/// "Vendor options and Windows Print Capabilities".
	/// </summary>
	public static readonly Scenario VendorOptions = new Scenario
	{
		Id = "samples.examples.vendor-options",
		Area = ScenarioArea.Samples,
		Title = "The vendor options example runs against a test printer and lists its options under that print system's prefix",
		Needs = TargetNeeds.None,
		RunAsync = ExampleScenarios.VendorOptionsAsync
	};

	/// <summary>
	/// "Logging", with and without dependency injection.
	/// </summary>
	public static readonly Scenario Logging = new Scenario
	{
		Id = "samples.examples.logging",
		Area = ScenarioArea.Samples,
		Title = "The logging examples, with and without dependency injection, log the catalog's print systems at Debug and list printers",
		Needs = TargetNeeds.None,
		RunAsync = ExampleScenarios.LoggingAsync
	};

	/// <summary>
	/// "Your first print job", which prints to the default printer.
	/// </summary>
	public static readonly Scenario FirstPrintJob = new Scenario
	{
		Id = "samples.examples.first-print-job",
		Area = ScenarioArea.Samples,
		Title = "The first-print-job example prints to the default printer and follows the job to Completed (run only where the default printer is a CUPS test queue)",
		Needs = TargetNeeds.CupsContainer,
		RunAsync = ExampleScenarios.FirstPrintJobAsync
	};

	/// <summary>
	/// "Print options and following jobs".
	/// </summary>
	public static readonly Scenario PrintOptionsAndJobs = new Scenario
	{
		Id = "samples.examples.print-options",
		Area = ScenarioArea.Samples,
		Title = "The print-options examples print two copies, two-sided and landscape, to CUPS-PDF and follow the job to Completed; print pages 2 and 3 collated; print a job held, then release it; and follow the printer until stopped",
		Needs = TargetNeeds.CupsContainer,
		RunAsync = ExampleScenarios.PrintOptionsAndJobsAsync
	};

	/// <summary>
	/// "Print options and following jobs": a job charged to an account, with what it used, and a booklet (ADR 0084).
	/// </summary>
	public static readonly Scenario ChargedAndBooklet = new Scenario
	{
		Id = "samples.examples.charged-and-booklet",
		Area = ScenarioArea.Samples,
		Title = "The charged-job example prints to CUPS-PDF with the account and banner pages where CUPS lists them, follows the job to Completed and reports what it used; the booklet example says CUPS-PDF can't print booklets",
		Needs = TargetNeeds.CupsContainer,
		RunAsync = ExampleScenarios.ChargedAndBookletAsync
	};

	/// <summary>
	/// "Labels and receipts".
	/// </summary>
	public static readonly Scenario LabelsAndReceipts = new Scenario
	{
		Id = "samples.examples.labels-and-receipts",
		Area = ScenarioArea.Samples,
		Title = "The label and receipt examples, built, made from documents and written by hand, send their ZPL and ESC/POS to the Raw queue, which saves them unchanged",
		Needs = TargetNeeds.CupsServer | TargetNeeds.CupsOutput,
		RunAsync = ExampleScenarios.LabelsAndReceiptsAsync
	};

	/// <summary>
	/// "Printers on port 9100".
	/// </summary>
	public static readonly Scenario PrintersOnPort9100 = new Scenario
	{
		Id = "samples.examples.printers-on-port-9100",
		Area = ScenarioArea.Samples,
		Title = "The port 9100 example checks a scripted socket printer, sends it a ZPL label, and reports the job sent",
		Needs = TargetNeeds.None,
		RunAsync = ExampleScenarios.PrintersOnPort9100Async
	};

	/// <summary>
	/// The scanning example scans to a PDF and to files, and copies a page (ADR 0091, S3 and SC-6).
	/// </summary>
	public static readonly Scenario Scanning = new Scenario
	{
		Id = "samples.examples.scanning",
		Area = ScenarioArea.Samples,
		Title = "The scanning example lists the scripted scanner, saves the sheets in its feeder as one PDF and the page on its glass as a JPEG, and copies that page to the scripted printer, which gets it once, as a JPEG",
		Needs = TargetNeeds.None,
		RunAsync = ExampleScenarios.ScanningAsync
	};

	/// <summary>
	/// "Jobs for printers that are off" (ADR 0088, DO-6).
	/// </summary>
	public static readonly Scenario JobsForPrintersThatAreOff = new Scenario
	{
		Id = "samples.examples.outbox",
		Area = ScenarioArea.Samples,
		Title = "The outbox example queues a PDF for the scripted printer in a host, follows it to sent, and finds it on the printer by the job ID the outbox gives, the printer getting it once",
		Needs = TargetNeeds.None,
		RunAsync = ExampleScenarios.JobsForPrintersThatAreOffAsync
	};

	/// <summary>
	/// "Previewing a print".
	/// </summary>
	public static readonly Scenario PreviewingAPrint = new Scenario
	{
		Id = "samples.examples.previewing-a-print",
		Area = ScenarioArea.Samples,
		Title = "The preview examples save text on A4 as a PNG and draw it in bands; and, with Microsoft Print to PDF, save the pages a PDF job would print, and answer an endpoint's requests with PNGs, 404 and 415",
		Needs = TargetNeeds.None,
		RunAsync = ExampleScenarios.PreviewingAPrintAsync
	};

	/// <summary>
	/// "Making documents" and "Document templates", saved as files.
	/// </summary>
	public static readonly Scenario Documents = new Scenario
	{
		Id = "samples.examples.documents",
		Area = ScenarioArea.Samples,
		Title = "The document examples save a packing slip, an invoice, a shipping label and a receipt as PDFs; the slip saved as an .lpdt template and filled from the order, and from JSON, writes the slip's PDF byte for byte; and a file that isn't a template is refused with its problems listed",
		Needs = TargetNeeds.None,
		RunAsync = ExampleScenarios.DocumentsAsync
	};

	/// <summary>
	/// "Making documents" and "Document templates", printed.
	/// </summary>
	public static readonly Scenario DocumentsPrinted = new Scenario
	{
		Id = "samples.examples.documents-printed",
		Area = ScenarioArea.Samples,
		Title = "The document examples print a packing slip, a shipping label and a packing slip from the template to the CUPS PDF queue",
		Needs = TargetNeeds.CupsContainer,
		RunAsync = ExampleScenarios.DocumentsPrintedAsync
	};

	/// <summary>
	/// "Errors and troubleshooting".
	/// </summary>
	public static readonly Scenario Errors = new Scenario
	{
		Id = "samples.examples.errors",
		Area = ScenarioArea.Samples,
		Title = "The error-handling example explains a printer ID that doesn't exist, and (with the CUPS test server) sends a job to one that does",
		Needs = TargetNeeds.None,
		RunAsync = ExampleScenarios.ErrorsAsync
	};

	/// <summary>
	/// "CUPS servers and the Windows spooler": saving with Microsoft Print to PDF.
	/// </summary>
	public static readonly Scenario PrintToPdf = new Scenario
	{
		Id = "samples.examples.print-to-pdf",
		Area = ScenarioArea.Samples,
		Title = "The Microsoft Print to PDF example writes a PDF of the document's three pages",
		Needs = TargetNeeds.MicrosoftPrintToPdf,
		RunAsync = ExampleScenarios.PrintToPdfAsync
	};

	/// <summary>
	/// The CUPS test queues, the only printers safe to be the default for <see cref="FirstPrintJob"/>: Microsoft
	/// Print to PDF would ask where to save, and any other printer may be real.
	/// </summary>
	private static readonly string[] SafeDefaultPrinters = [TestPrinters.CupsPdf, TestPrinters.CupsRaw, TestPrinters.CupsVirtualIpp];

	private static async Task ScanningAsync(ScenarioContext context)
	{
		await using FakeScanner scanner = await FakeScanners.StartAsync(context);
		await using FakePrinter printer = await FakePrinters.StartAsync(context);
		scanner.Behaviour.SheetsInFeeder = 2;
		string folder = Path.Combine(context.EvidenceDirectory, "scans");

		SampleRun run = await Samples.RunAsync(context, Samples.Examples, ["scan", scanner.ScannerUri.AbsoluteUri, printer.PrinterUri.AbsoluteUri, folder]);
		await FakeScanners.SaveRequestsAsync(context, scanner);
		await FakePrinters.SaveRequestsAsync(context, printer);
		context.CheckEqual("the scanning example exits with 0", 0, run.ExitCode);
		context.Check("and lists the scanner", run.Output.Contains("escl:" + scanner.ScannerUri.AbsoluteUri, StringComparison.Ordinal), run.Output);
		context.Check("the sheets in the feeder are one PDF", File.Exists(Path.Combine(folder, "scanned.pdf")) && run.Output.Contains("Scanned everything", StringComparison.Ordinal), run.Output);
		context.Require("the page on the glass is a JPEG", File.Exists(Path.Combine(folder, "page-1.jpg")));

		IReadOnlyList<RecordedRequest> jobs = printer.GetRequests(IppOperation.PrintJob);
		context.CheckEqual("the printer gets the copy once", 1, jobs.Count);
		context.Check("as a JPEG", jobs.Count == 1 && jobs[0].Document.AsSpan().StartsWith((byte[])[0xFF, 0xD8, 0xFF]));
	}

	/// <summary>
	/// Runs <see cref="Listing"/>.
	/// </summary>
	/// <param name="context">The scenario's context.</param>
	/// <returns>A task that completes when the scenario has run.</returns>
	private static async Task ListingAsync(ScenarioContext context)
	{
		List<string> expected = new List<string>();

		if (context.Targets.CupsServer is not null)
		{
			expected.Add(TestPrinters.CupsRaw);
		}

		if (context.Targets.HasMicrosoftPrintToPdf)
		{
			expected.Add(TestPrinters.MicrosoftPrintToPdf);
		}

		foreach (string example in new[] { "list", "without-di" })
		{
			SampleRun run = await Samples.RunAsync(context, Samples.Examples, [example]);
			context.CheckEqual($"'{example}' exits with 0", 0, run.ExitCode);

			foreach (string printerId in expected)
			{
				context.Check($"'{example}' lists {printerId}", run.Output.Contains(printerId, StringComparison.Ordinal));
			}
		}
	}

	/// <summary>
	/// Runs <see cref="Capabilities"/>.
	/// </summary>
	/// <param name="context">The scenario's context.</param>
	/// <returns>A task that completes when the scenario has run.</returns>
	private static async Task CapabilitiesAsync(ScenarioContext context)
	{
		string? printerId = context.Targets.Available.HasFlag(TargetNeeds.CupsContainer) ? TestPrinters.CupsPdf
			: context.Targets.HasMicrosoftPrintToPdf ? TestPrinters.MicrosoftPrintToPdf
			: null;

		if (printerId is null)
		{
			context.Skip("no test printer to read: needs the CUPS test container or Microsoft Print to PDF");
		}

		SampleRun run = await Samples.RunAsync(context, Samples.Examples, ["capabilities", printerId]);
		context.CheckEqual("it exits with 0", 0, run.ExitCode);
		context.Check("it shows the paper sizes, A4 among them", run.Output.Contains("Paper sizes:", StringComparison.Ordinal) && run.Output.Contains("A4", StringComparison.Ordinal));
	}

	/// <summary>
	/// Runs <see cref="VendorOptions"/>.
	/// </summary>
	/// <param name="context">The scenario's context.</param>
	/// <returns>A task that completes when the scenario has run.</returns>
	private static async Task VendorOptionsAsync(ScenarioContext context)
	{
		// CUPS-PDF lists ipp: keys; Microsoft Print to PDF lists its driver's windows: features
		(string PrinterId, string Prefix)? target = context.Targets.Available.HasFlag(TargetNeeds.CupsContainer) ? (TestPrinters.CupsPdf, "ipp:")
			: context.Targets.HasMicrosoftPrintToPdf ? (TestPrinters.MicrosoftPrintToPdf, "windows:feature:")
			: null;

		if (target is null)
		{
			context.Skip("no test printer to read: needs the CUPS test container or Microsoft Print to PDF");
		}

		SampleRun run = await Samples.RunAsync(context, Samples.Examples, ["vendor-options", target.Value.PrinterId]);
		context.CheckEqual("it exits with 0", 0, run.ExitCode);
		context.Check($"it lists options as {target.Value.Prefix} keys", run.Output.Contains(Environment.NewLine + target.Value.Prefix, StringComparison.Ordinal) || run.Output.StartsWith(target.Value.Prefix, StringComparison.Ordinal));
		// Pages per sheet and what the pages hold are typed options now (ADRs 0083 and 0084), so the example asks for
		// perceptual colour instead, which stays a vendor option: IPP printers list it, and for a Windows driver, which
		// doesn't, the line lists nothing
		context.Check("it says how it would ask for perceptual colour", run.Output.Contains("Perceptual colour:", StringComparison.Ordinal), run.Output);
	}

	/// <summary>
	/// Runs <see cref="Logging"/>.
	/// </summary>
	/// <param name="context">The scenario's context.</param>
	/// <returns>A task that completes when the scenario has run.</returns>
	private static async Task LoggingAsync(ScenarioContext context)
	{
		foreach (string example in new[] { "logging", "logging-without-di" })
		{
			SampleRun run = await Samples.RunAsync(context, Samples.Examples, [example]);
			context.CheckEqual($"'{example}' exits with 0", 0, run.ExitCode);
			context.Check($"'{example}' logs under Latiprimere.PrinterCatalog", run.Output.Contains("Latiprimere.PrinterCatalog", StringComparison.Ordinal));
			context.Check($"'{example}' logs which print systems are available", run.Output.Contains("is available.", StringComparison.Ordinal));
		}
	}

	/// <summary>
	/// Runs <see cref="FirstPrintJob"/>.
	/// </summary>
	/// <param name="context">The scenario's context.</param>
	/// <returns>A task that completes when the scenario has run.</returns>
	private static async Task FirstPrintJobAsync(ScenarioContext context)
	{
		// The same print systems as the example, in its order, to see which printer it would use
		string server = context.Targets.CupsServer!; // Needed, so set
		string? defaultId;

		await using (CatalogFixture fixture = new CatalogFixture(services => services.AddLatiprimereCups(options => options.Server = server).AddLatiprimereWindows().AddLatiprimerePdfium()))
		{
			IPrinter? defaultPrinter = await fixture.Catalog.GetDefaultPrinterAsync(context.CancellationToken);
			defaultId = defaultPrinter?.Info.Id;
		}

		if (defaultId is null || !ExampleScenarios.SafeDefaultPrinters.Contains(defaultId))
		{
			context.Skip($"the default printer here is {defaultId ?? "none"}, not a CUPS test queue, so the example could print on paper");
		}

		context.Note($"The default printer is {defaultId}.");
		SampleRun run = await Samples.RunAsync(context, Samples.Examples, ["first-print-job", Samples.GetDocumentPath(TestDocuments.ThreePages)]);
		context.CheckEqual("it exits with 0", 0, run.ExitCode);
		context.Check("it prints on the test queue", run.Output.Contains("Printing on ", StringComparison.Ordinal) && run.Output.Contains(defaultId[(defaultId.IndexOf(':', StringComparison.Ordinal) + 1)..], StringComparison.Ordinal));
		context.Check("it follows the job to Completed", run.Output.Contains(": Completed", StringComparison.Ordinal));
	}

	/// <summary>
	/// Runs <see cref="PrintOptionsAndJobs"/>.
	/// </summary>
	/// <param name="context">The scenario's context.</param>
	/// <returns>A task that completes when the scenario has run.</returns>
	private static async Task PrintOptionsAndJobsAsync(ScenarioContext context)
	{
		SampleRun run = await Samples.RunAsync(context, Samples.Examples, ["options", TestPrinters.CupsPdf, Samples.GetDocumentPath(TestDocuments.ThreePages)]);
		context.CheckEqual("it exits with 0", 0, run.ExitCode);
		context.Check("it follows the job to Completed", run.Output.Contains("Completed", StringComparison.Ordinal));
		context.Check("it doesn't give up following", !run.Output.Contains("Stopped following", StringComparison.Ordinal));

		SampleRun pages = await Samples.RunAsync(context, Samples.Examples, ["pages", TestPrinters.CupsPdf, Samples.GetDocumentPath(TestDocuments.ThreePages)]);
		context.CheckEqual("the pages example exits with 0", 0, pages.ExitCode);
		context.Check("it sends pages 2 and 3", pages.Output.Contains("Printing pages 2 and 3 as job", StringComparison.Ordinal));

		SampleRun held = await Samples.RunAsync(context, Samples.Examples, ["held", TestPrinters.CupsPdf, Samples.GetDocumentPath(TestDocuments.ThreePages)]);
		context.CheckEqual("the held example exits with 0", 0, held.ExitCode);
		context.Check("it reports the job held", held.Output.Contains("is Held.", StringComparison.Ordinal), held.Output);
		context.Check("then released, and followed to Completed", held.Output.Contains("Released it.", StringComparison.Ordinal) && held.Output.Contains("Completed", StringComparison.Ordinal), held.Output);

		SampleRun status = await Samples.RunAsync(context, Samples.Examples, ["printer-status", TestPrinters.CupsPdf]);
		context.CheckEqual("the printer-status example exits with 0", 0, status.ExitCode);
		context.Check("it reports the printer's state", status.Output.Contains("Idle", StringComparison.Ordinal) || status.Output.Contains("Processing", StringComparison.Ordinal), status.Output);
		context.Check("it stops following when cancelled", status.Output.Contains("Stopped following the printer.", StringComparison.Ordinal));
	}

	/// <summary>
	/// Runs <see cref="ChargedAndBooklet"/>.
	/// </summary>
	/// <param name="context">The scenario's context.</param>
	/// <returns>A task that completes when the scenario has run.</returns>
	private static async Task ChargedAndBookletAsync(ScenarioContext context)
	{
		// CUPS-PDF takes the account and banner pages where CUPS lists them; the example leaves out what it doesn't
		string document = Samples.GetDocumentPath(TestDocuments.ThreePages);

		SampleRun charged = await Samples.RunAsync(context, Samples.Examples, ["charged", TestPrinters.CupsPdf, document, "sales"]);
		context.CheckEqual("the charged example exits with 0", 0, charged.ExitCode);
		context.Check("it follows the job to Completed and says what it used", charged.Output.Contains("Completed: ", StringComparison.Ordinal) && charged.Output.Contains("sides", StringComparison.Ordinal), charged.Output);

		// CUPS queues list no imposition-template and Latiprimere doesn't lay pages out for CUPS, so it says so
		SampleRun booklet = await Samples.RunAsync(context, Samples.Examples, ["booklet", TestPrinters.CupsPdf, document]);
		context.CheckEqual("the booklet example exits with 0", 0, booklet.ExitCode);
		context.Check("it says CUPS-PDF can't print booklets", booklet.Output.Contains("can't print booklets.", StringComparison.Ordinal), booklet.Output);
	}

	/// <summary>
	/// Runs <see cref="PreviewingAPrint"/>.
	/// </summary>
	/// <param name="context">The scenario's context.</param>
	/// <returns>A task that completes when the scenario has run.</returns>
	private static async Task PreviewingAPrintAsync(ScenarioContext context)
	{
		string folder = context.GetEvidencePath("previewing-a-print");

		SampleRun text = await Samples.RunAsync(context, Samples.Examples, ["preview-text", folder]);
		context.CheckEqual("the text example exits with 0", 0, text.ExitCode);
		context.Check("it previews one page on A4", text.Output.Contains("1 page of text on A4", StringComparison.Ordinal), text.Output);
		context.Check("and saves it as a PNG", ExampleScenarios.IsPng(Path.Combine(folder, "text-1.png")));
		context.Check("it draws the page in bands, 600 by 849 pixels of BGRA", text.Output.Contains("Drawn in bands: 600 by 849 pixels, 2037600 bytes", StringComparison.Ordinal), text.Output);

		if (!context.Targets.HasMicrosoftPrintToPdf)
		{
			context.Note("Microsoft Print to PDF isn't here, so the examples that preview for a printer weren't run");

			return;
		}

		string document = Samples.GetDocumentPath(TestDocuments.ThreePages);
		SampleRun pages = await Samples.RunAsync(context, Samples.Examples, ["preview", TestPrinters.MicrosoftPrintToPdf, document, folder]);
		context.CheckEqual("the PDF example exits with 0", 0, pages.ExitCode);
		context.Check("it saves pages 1 and 2 landscape, 800 pixels wide", pages.Output.Contains("Page 1: 800 by 566 pixels", StringComparison.Ordinal) && pages.Output.Contains("Page 2: 800 by 566 pixels", StringComparison.Ordinal), pages.Output);
		context.Check("and not page 3, which the page ranges leave out", pages.Output.Contains("Page 3 doesn't print", StringComparison.Ordinal) && !File.Exists(Path.Combine(folder, "page-3.png")));
		context.Check("the pages are PNGs", ExampleScenarios.IsPng(Path.Combine(folder, "page-1.png")) && ExampleScenarios.IsPng(Path.Combine(folder, "page-2.png")));

		await ExampleScenarios.PreviewEndpointAsync(context, document);
	}

	/// <summary>
	/// Runs the preview endpoint example and asks it for pages.
	/// </summary>
	/// <param name="context">The scenario's context.</param>
	/// <param name="document">The path of the PDF to preview.</param>
	/// <returns>A task that completes when the endpoint has been checked.</returns>
	private static async Task PreviewEndpointAsync(ScenarioContext context, string document)
	{
		int port = WebServiceScenarios.GetFreePort();
		Uri baseUri = new Uri($"http://127.0.0.1:{port}/");
		string[] arguments = ["preview-web", "--urls", baseUri.AbsoluteUri.TrimEnd('/')];
		await using RunningSample web = Samples.Start(context, Samples.Examples, arguments);

		try
		{
			bool isListening = await web.WaitForOutputAsync("Now listening on", TimeSpan.FromSeconds(60), context.CancellationToken);
			context.Require("the endpoint example starts", isListening, web.Output);

			using HttpClient client = new HttpClient { BaseAddress = baseUri, Timeout = TimeSpan.FromSeconds(60) };
			byte[] pdf = await File.ReadAllBytesAsync(document, context.CancellationToken);
			string printer = Uri.EscapeDataString(TestPrinters.MicrosoftPrintToPdf);

			using (HttpResponseMessage page = await ExampleScenarios.PostForPreviewAsync(client, $"preview/2?printer={printer}", pdf, "application/pdf", context.CancellationToken))
			{
				byte[] png = await page.Content.ReadAsByteArrayAsync(context.CancellationToken);
				context.CheckEqual("POST /preview/2 answers 200", HttpStatusCode.OK, page.StatusCode);
				context.CheckEqual("with a PNG", "image/png", page.Content.Headers.ContentType?.MediaType);
				context.Check("that is one", png.AsSpan().StartsWith(ExampleScenarios.PngSignature));
				context.CheckEqual("and the page count", "3", page.Headers.TryGetValues("X-Page-Count", out IEnumerable<string>? count) ? count.Single() : null);
			}

			using (HttpResponseMessage missing = await ExampleScenarios.PostForPreviewAsync(client, $"preview/9?printer={printer}", pdf, "application/pdf", context.CancellationToken))
			{
				context.CheckEqual("a page the PDF hasn't is 404", HttpStatusCode.NotFound, missing.StatusCode);
			}

			using (HttpResponseMessage unknown = await ExampleScenarios.PostForPreviewAsync(client, "preview/1?printer=nosuch%3Aprinter", pdf, "application/pdf", context.CancellationToken))
			{
				context.CheckEqual("a printer that doesn't exist is 404", HttpStatusCode.NotFound, unknown.StatusCode);
			}

			using (HttpResponseMessage refused = await ExampleScenarios.PostForPreviewAsync(client, $"preview/1?printer={printer}", Encoding.ASCII.GetBytes("not a PDF"), "text/plain", context.CancellationToken))
			{
				context.CheckEqual("text is refused as 415", HttpStatusCode.UnsupportedMediaType, refused.StatusCode);
			}

			context.Check("the endpoint is still running", !web.HasExited);
		}
		finally
		{
			await Samples.SaveOutputAsync(context, Samples.Examples, arguments, new SampleRun(web.HasExited ? -1 : 0, web.Output));
		}
	}

	/// <summary>
	/// Posts a document to the preview endpoint.
	/// </summary>
	/// <param name="client">The HTTP client.</param>
	/// <param name="path">The path and query.</param>
	/// <param name="body">The document.</param>
	/// <param name="mediaType">The document's media type.</param>
	/// <param name="cancellationToken">Cancels the request.</param>
	/// <returns>The answer, which the caller disposes.</returns>
	private static async Task<HttpResponseMessage> PostForPreviewAsync(HttpClient client, string path, byte[] body, string mediaType, CancellationToken cancellationToken)
	{
		using ByteArrayContent content = new ByteArrayContent(body);
		content.Headers.ContentType = new MediaTypeHeaderValue(mediaType);

		return await client.PostAsync(path, content, cancellationToken);
	}

	/// <summary>
	/// Runs <see cref="Documents"/>.
	/// </summary>
	/// <param name="context">The scenario's context.</param>
	/// <returns>A task that completes when the scenario has run.</returns>
	private static async Task DocumentsAsync(ScenarioContext context)
	{
		string folder = context.GetEvidencePath("documents");
		string template = Path.Combine(folder, "packing-slip.lpdt");
		string json = Path.Combine(HarnessEnvironment.FindRepositoryRoot()!, "samples", "Latiprimere.Examples", "order.json");

		SampleRun documents = await Samples.RunAsync(context, Samples.Examples, ["documents", folder]);
		context.CheckEqual("the documents example exits with 0", 0, documents.ExitCode);

		foreach (string name in new[] { "packing-slip.pdf", "invoice.pdf", "shipping-label.pdf", "receipt.pdf" })
		{
			context.Check($"it saves {name}", ExampleScenarios.IsPdf(Path.Combine(folder, name)));
		}

		SampleRun saved = await Samples.RunAsync(context, Samples.Examples, ["save-template", template]);
		context.CheckEqual("the template example exits with 0", 0, saved.ExitCode);
		context.Check("it saves the template as a ZIP", File.Exists(template) && File.ReadAllBytes(template).AsSpan().StartsWith("PK"u8));
		context.Check("and lists its placeholders", saved.Output.Contains("Number, Date, ShipTo.Name", StringComparison.Ordinal), saved.Output);

		SampleRun fromOrder = await Samples.RunAsync(context, Samples.Examples, ["fill-template", template, Path.Combine(folder, "from-order.pdf")]);
		SampleRun fromJson = await Samples.RunAsync(context, Samples.Examples, ["fill-template-json", template, json, Path.Combine(folder, "from-json.pdf")]);
		byte[] inCode = File.ReadAllBytes(Path.Combine(folder, "packing-slip.pdf"));
		context.Check("the template filled from the order writes the slip's PDF", fromOrder.ExitCode == 0 && File.ReadAllBytes(Path.Combine(folder, "from-order.pdf")).AsSpan().SequenceEqual(inCode));
		context.Check("and filled from JSON writes it too", fromJson.ExitCode == 0 && File.ReadAllBytes(Path.Combine(folder, "from-json.pdf")).AsSpan().SequenceEqual(inCode));

		SampleRun upload = await Samples.RunAsync(context, Samples.Examples, ["load-upload", template]);
		context.CheckEqual("the template loads as an upload", 0, upload.ExitCode);

		SampleRun notTemplate = await Samples.RunAsync(context, Samples.Examples, ["load-upload", Path.Combine(folder, "invoice.pdf")]);
		context.CheckEqual("a PDF is refused as an upload", 1, notTemplate.ExitCode);
		context.Check("with its problem listed", notTemplate.Output.Trim().Length > 0, notTemplate.Output);
	}

	/// <summary>
	/// Runs <see cref="DocumentsPrinted"/>.
	/// </summary>
	/// <param name="context">The scenario's context.</param>
	/// <returns>A task that completes when the scenario has run.</returns>
	private static async Task DocumentsPrintedAsync(ScenarioContext context)
	{
		string folder = context.GetEvidencePath("documents-printed");
		string template = Path.Combine(folder, "packing-slip.lpdt");
		Directory.CreateDirectory(folder);

		SampleRun slip = await Samples.RunAsync(context, Samples.Examples, ["packing-slip", TestPrinters.CupsPdf]);
		context.CheckEqual("the packing slip example exits with 0", 0, slip.ExitCode);
		context.Check("and says it sent a page", slip.Output.Contains("1 page(s), as job", StringComparison.Ordinal), slip.Output);

		SampleRun label = await Samples.RunAsync(context, Samples.Examples, ["shipping-label", TestPrinters.CupsPdf, "1Z999AA10123456784"]);
		context.CheckEqual("the shipping label example exits with 0", 0, label.ExitCode);

		await Samples.RunAsync(context, Samples.Examples, ["save-template", template]);
		SampleRun fromTemplate = await Samples.RunAsync(context, Samples.Examples, ["print-template", TestPrinters.CupsPdf, template]);
		context.CheckEqual("the template example prints and exits with 0", 0, fromTemplate.ExitCode);
	}

	/// <summary>
	/// Checks that a file is there and starts as a PDF does.
	/// </summary>
	/// <param name="path">The file's path.</param>
	/// <returns>Whether it is a PDF.</returns>
	private static bool IsPdf(string path)
	{
		return File.Exists(path) && File.ReadAllBytes(path).AsSpan().StartsWith("%PDF-"u8);
	}

	/// <summary>
	/// Checks that a file is there and starts as a PNG does.
	/// </summary>
	/// <param name="path">The file's path.</param>
	/// <returns>Whether it is a PNG.</returns>
	private static bool IsPng(string path)
	{
		return File.Exists(path) && File.ReadAllBytes(path).AsSpan().StartsWith(ExampleScenarios.PngSignature);
	}

	/// <summary>
	/// Runs <see cref="LabelsAndReceipts"/>.
	/// </summary>
	/// <param name="context">The scenario's context.</param>
	/// <returns>A task that completes when the scenario has run.</returns>
	private static async Task LabelsAndReceiptsAsync(ScenarioContext context)
	{
		string outputDirectory = context.Targets.CupsOutputDirectory!; // Needed, so set
		string orderNumber = "E2E" + Guid.NewGuid().ToString("N")[..8].ToUpperInvariant();
		DateTime startedAt = DateTime.UtcNow.AddSeconds(-2);

		SampleRun label = await Samples.RunAsync(context, Samples.Examples, ["label", TestPrinters.CupsRaw, orderNumber]);
		context.CheckEqual("the label example exits with 0", 0, label.ExitCode);
		string? labelFile = await OutputSearch.FindNewFileContainingAsync(outputDirectory, startedAt, Encoding.ASCII.GetBytes($"^FDOrder {orderNumber}^FS"), context.CancellationToken);
		context.Check("the Raw queue saved the ZPL label, with the order number", labelFile is not null, labelFile ?? "not found");

		SampleRun receipt = await Samples.RunAsync(context, Samples.Examples, ["receipt", TestPrinters.CupsRaw]);
		context.CheckEqual("the receipt example exits with 0", 0, receipt.ExitCode);

		// Bold, double size, then the heading in code page 858, where é is 0x82
		byte[] heading = [0x1B, 0x45, 0x01, 0x1D, 0x21, 0x11, .. Encoding.ASCII.GetBytes("Corner Caf"), 0x82, 0x0A];
		string? receiptFile = await OutputSearch.FindNewFileContainingAsync(outputDirectory, startedAt, heading, context.CancellationToken);
		context.Check("the Raw queue saved the built ESC/POS receipt, control codes and code page included", receiptFile is not null, receiptFile ?? "not found");

		// Each is found by its image, which none of the examples before it send
		SampleRun documentLabel = await Samples.RunAsync(context, Samples.Examples, ["document-label", TestPrinters.CupsRaw, "1Z999AA10123456784"]);
		context.CheckEqual("the document label example exits with 0", 0, documentLabel.ExitCode);
		string? documentLabelFile = await OutputSearch.FindNewFileContainingAsync(outputDirectory, startedAt, "^GF"u8.ToArray(), context.CancellationToken);
		context.Check("the Raw queue saved the document's ZPL label, its page an image", documentLabelFile is not null, documentLabelFile ?? "not found");
		context.Check("on a label of the page's size, 102 x 152 mm at 203 dpi", documentLabelFile is not null && File.ReadAllBytes(documentLabelFile).AsSpan().IndexOf("^PW815\n^LL1215\n"u8) >= 0);

		SampleRun documentReceipt = await Samples.RunAsync(context, Samples.Examples, ["document-receipt", TestPrinters.CupsRaw]);
		context.CheckEqual("the document receipt example exits with 0", 0, documentReceipt.ExitCode);
		string? documentReceiptFile = await OutputSearch.FindNewFileContainingAsync(outputDirectory, startedAt, [0x1D, 0x76, 0x30, 0x00], context.CancellationToken);
		context.Check("the Raw queue saved the document's ESC/POS receipt", documentReceiptFile is not null, documentReceiptFile ?? "not found");

		string handOrderNumber = orderNumber + "H";
		SampleRun handLabel = await Samples.RunAsync(context, Samples.Examples, ["hand-label", TestPrinters.CupsRaw, handOrderNumber]);
		context.CheckEqual("the hand-written label example exits with 0", 0, handLabel.ExitCode);
		string? handLabelFile = await OutputSearch.FindNewFileContainingAsync(outputDirectory, startedAt, Encoding.ASCII.GetBytes($"^FDOrder {handOrderNumber}^FS"), context.CancellationToken);
		context.Check("the Raw queue saved the hand-written ZPL label", handLabelFile is not null, handLabelFile ?? "not found");

		SampleRun handReceipt = await Samples.RunAsync(context, Samples.Examples, ["hand-receipt", TestPrinters.CupsRaw]);
		context.CheckEqual("the hand-written receipt example exits with 0", 0, handReceipt.ExitCode);
		byte[] handStart = [0x1B, 0x40, 0x1B, 0x45, 0x01, .. Encoding.ASCII.GetBytes("Corner Cafe\n")];
		string? handReceiptFile = await OutputSearch.FindNewFileContainingAsync(outputDirectory, startedAt, handStart, context.CancellationToken);
		context.Check("the Raw queue saved the hand-written ESC/POS receipt", handReceiptFile is not null, handReceiptFile ?? "not found");
	}

	/// <summary>
	/// Runs <see cref="PrintersOnPort9100"/>.
	/// </summary>
	/// <param name="context">The scenario's context.</param>
	/// <returns>A task that completes when the scenario has run.</returns>
	private static async Task PrintersOnPort9100Async(ScenarioContext context)
	{
		await using FakeSocketPrinter labelPrinter = FakeSocketPrinter.Start();
		await using FakeSocketPrinter receiptPrinter = FakeSocketPrinter.Start();
		string orderNumber = "E2E" + Guid.NewGuid().ToString("N")[..8].ToUpperInvariant();

		SampleRun run = await Samples.RunAsync(context, Samples.Examples, ["socket-label", labelPrinter.Address.ToString(), receiptPrinter.Address.ToString(), orderNumber]);
		context.CheckEqual("the socket-label example exits with 0", 0, run.ExitCode);
		context.Check("it finds the printer there", run.Output.Contains("Dock 3 labels is Idle", StringComparison.Ordinal), run.Output);
		context.Check("it reports the job sent, and that the printer doesn't say whether it printed", run.Output.Contains("Completed", StringComparison.Ordinal) && run.Output.Contains("don't report whether a job printed", StringComparison.Ordinal), run.Output);

		// The status check's connection, then the job's
		IReadOnlyList<FakeSocketConnection> connections = await labelPrinter.WaitForEndedConnectionsAsync(2, TimeSpan.FromSeconds(30));
		byte[] expected = Encoding.ASCII.GetBytes($"^FDOrder {orderNumber}^FS");
		context.Check("the label printer received the ZPL label, with the order number", connections.Any(connection => connection.Data.AsSpan().IndexOf(expected) >= 0));
		context.CheckEqual("the receipt printer was not used", 0, receiptPrinter.Connections.Count);
	}

	/// <summary>
	/// Runs <see cref="JobsForPrintersThatAreOff"/>.
	/// </summary>
	/// <param name="context">The scenario's context.</param>
	/// <returns>A task that completes when the scenario has run.</returns>
	private static async Task JobsForPrintersThatAreOffAsync(ScenarioContext context)
	{
		await using FakePrinter printer = await FakePrinters.StartAsync(context);
		string document = Samples.GetDocumentPath(TestDocuments.ThreePages);
		string folder = Path.Combine(context.EvidenceDirectory, "outbox");

		SampleRun run = await Samples.RunAsync(context, Samples.Examples, ["outbox", printer.PrinterUri.AbsoluteUri, folder, document]);
		await FakePrinters.SaveRequestsAsync(context, printer);

		context.CheckEqual("the outbox example exits with 0", 0, run.ExitCode);
		context.Check("it queues the job", run.Output.Contains("Queued job ", StringComparison.Ordinal), run.Output);
		context.Check("follows it to sent, with the printer's job ID", run.Output.Contains("Sent as the printer's job ", StringComparison.Ordinal), run.Output);
		context.Check("and finds it on the printer", run.Output.Contains("On the printer: ", StringComparison.Ordinal), run.Output);
		context.CheckEqual("the printer gets the job once", 1, printer.GetRequests(IppOperation.PrintJob).Count);
	}

	/// <summary>
	/// Runs <see cref="Errors"/>.
	/// </summary>
	/// <param name="context">The scenario's context.</param>
	/// <returns>A task that completes when the scenario has run.</returns>
	private static async Task ErrorsAsync(ScenarioContext context)
	{
		string document = Samples.GetDocumentPath(TestDocuments.ThreePages);
		SampleRun missing = await Samples.RunAsync(context, Samples.Examples, ["errors", "nosuch:printer", document]);
		context.CheckEqual("it exits with 0", 0, missing.ExitCode);
		context.Check("it explains the missing printer", missing.Output.Contains("There's no printer with the ID nosuch:printer.", StringComparison.Ordinal));

		if (context.Targets.CupsServer is not null)
		{
			SampleRun sent = await Samples.RunAsync(context, Samples.Examples, ["errors", TestPrinters.CupsRaw, document]);
			context.CheckEqual("with a test printer, it exits with 0", 0, sent.ExitCode);
			context.Check("and sends the job", sent.Output.Contains("Sent as job", StringComparison.Ordinal));
		}
	}

	/// <summary>
	/// Runs <see cref="PrintToPdf"/>.
	/// </summary>
	/// <param name="context">The scenario's context.</param>
	/// <returns>A task that completes when the scenario has run.</returns>
	private static async Task PrintToPdfAsync(ScenarioContext context)
	{
		if (!OperatingSystem.IsWindows())
		{
			throw new PlatformNotSupportedException("Microsoft Print to PDF is a Windows printer.");
		}

		string outputFile = context.GetEvidencePath("example-print-to-pdf.pdf");

		// The example's process prints while this one holds the printer for it
		using (SharedPrinterLock printerLock = new SharedPrinterLock(TestPrinters.MicrosoftPrintToPdfName))
		{
			SampleRun run = await Samples.RunAsync(context, Samples.Examples, ["print-to-pdf", Samples.GetDocumentPath(TestDocuments.ThreePages), outputFile]);
			context.CheckEqual("it exits with 0", 0, run.ExitCode);
			context.Check("it follows the job to Completed", run.Output.Contains("Completed", StringComparison.Ordinal));
		}

		byte[]? written = await OutputFileWaiter.WaitForAnyContentAsync(outputFile, context.CancellationToken);
		context.Require("it writes the file", written is not null && written.Length > 0, outputFile);
		context.AddEvidence(outputFile, "What the example saved");
		context.CheckEqual("the PDF has the document's three pages", 3, PdfInspector.Inspect(written!).PageCount);
	}
}
