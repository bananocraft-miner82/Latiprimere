using System.Globalization;
using System.Text.Json;
using Latiprimere.Documents;
using Latiprimere.Documents.Commands;
using Latiprimere.Documents.Elements;
using Latiprimere.Documents.Rendering;
using Latiprimere.Documents.Templates;
using Latiprimere.EndToEnd.Scenarios.Models;
using Latiprimere.EndToEnd.Support;
using Latiprimere.FakeIppPrinter;
using Latiprimere.Rendering;
using Latiprimere.Rendering.Pdfium;
using Latiprimere.Testing.Fixtures;
using SharpIpp;
using SharpIpp.Models.Requests;
using SharpIpp.Models.Responses;
using SharpIpp.Protocol.Models;

namespace Latiprimere.EndToEnd.Scenarios;

/// <summary>
/// What a printer receives over direct IPP, checked on the scripted printer, which records every attribute.
/// </summary>
public static class IppSubmissionScenarios
{
	/// <summary>
	/// The typed print options and a vendor option reach the printer as the IPP job attributes they stand for.
	/// </summary>
	public static readonly Scenario OptionsArrive = new Scenario
	{
		Id = "ipp.submission.options-arrive",
		Area = ScenarioArea.Submission,
		Title = "Copies, two-sided, monochrome, landscape (with print-scaling auto-fit), A4 and ipp:print-quality reach the printer as IPP job attributes, with the PDF unchanged",
		Needs = TargetNeeds.None,
		RunAsync = IppSubmissionScenarios.OptionsArriveAsync
	};

	/// <summary>
	/// A tray goes in <c>media-col</c> with the paper size, rather than <c>media</c>.
	/// </summary>
	public static readonly Scenario TrayAndSize = new Scenario
	{
		Id = "ipp.submission.tray-and-size",
		Area = ScenarioArea.Submission,
		Title = "A tray and paper size chosen from the printer's capabilities arrive together in media-col, in hundredths of a millimetre",
		Needs = TargetNeeds.None,
		RunAsync = IppSubmissionScenarios.TrayAndSizeAsync
	};

	/// <summary>
	/// Raw data arrives byte for byte as <c>application/octet-stream</c>.
	/// </summary>
	public static readonly Scenario RawBytes = new Scenario
	{
		Id = "ipp.submission.raw-bytes",
		Area = ScenarioArea.Submission,
		Title = "Raw data reaches the printer byte for byte as application/octet-stream",
		Needs = TargetNeeds.None,
		RunAsync = IppSubmissionScenarios.RawBytesAsync
	};

	/// <summary>
	/// A label and a receipt built with Latiprimere.Documents.Commands arrive byte for byte as raw data (ADR 0072).
	/// </summary>
	public static readonly Scenario SeveralRawDocuments = new Scenario
	{
		Id = "ipp.submission.several-raw-documents",
		Area = ScenarioArea.Submission,
		Title = "Two documents of raw data go as one job: to a printer that takes several, by Create-Job and a Send-Document for each, the last saying so, and the job completes; with two copies, or to one that takes one, in one Print-Job, one after the other, so copies are whole sets (ADR 0087)",
		Needs = TargetNeeds.None,
		RunAsync = IppSubmissionScenarios.SeveralRawDocumentsAsync
	};

	public static readonly Scenario SendDocumentTimeOut = new Scenario
	{
		Id = "ipp.submission.send-document-time-out",
		Area = ScenarioArea.Submission,
		Title = "A printer that gives up on a job left waiting for its next document, after the time out it lists, refuses the late Send-Document; the submission fails, and the job ends aborted, not printed half-sent (ADR 0087)",
		Needs = TargetNeeds.None,
		RunAsync = IppSubmissionScenarios.SendDocumentTimeOutAsync
	};

	public static readonly Scenario CloseJob = new Scenario
	{
		Id = "ipp.submission.close-job",
		Area = ScenarioArea.Submission,
		Title = "A job made by Create-Job, sent a document that isn't its last, waits for more; Close-Job ends its documents and it completes; Close-Job for a job the printer doesn't know is refused (ADR 0087)",
		Needs = TargetNeeds.None,
		RunAsync = IppSubmissionScenarios.CloseJobAsync
	};

	public static readonly Scenario BuiltLabelAndReceipt = new Scenario
	{
		Id = "ipp.submission.built-label-and-receipt",
		Area = ScenarioArea.Submission,
		Title = "A ZPL label and an ESC/POS receipt built with Latiprimere.Documents.Commands, with text, barcodes, a QR code and an image, reach the printer byte for byte as application/octet-stream",
		Needs = TargetNeeds.None,
		RunAsync = IppSubmissionScenarios.BuiltLabelAndReceiptAsync
	};

	/// <summary>
	/// A document laid out with Latiprimere.Documents arrives as the PDF it wrote (ADR 0078), and builds the same PDF
	/// saved as a template and loaded again (ADR 0079).
	/// </summary>
	public static readonly Scenario BuiltDocument = new Scenario
	{
		Id = "ipp.submission.built-document",
		Area = ScenarioArea.Submission,
		Title = "A document laid out with Latiprimere.Documents for the printer's A4, with a header holding a PNG and a JPEG, a row of barcodes in every 2D symbology and two linear ones, a table flowing over several pages with its header repeated, a rounded box, a line and page numbers, reaches the printer byte for byte as application/pdf; saved as an .lpdt template and loaded again it writes the same PDF, and a template filled from JSON, or from a model the source generator describes, writes the PDF built in code",
		Needs = TargetNeeds.None,
		RunAsync = IppSubmissionScenarios.BuiltDocumentAsync
	};

	/// <summary>
	/// A receipt laid out on a roll reaches the printer as a PDF on paper as long as its page, and as ESC/POS in the
	/// printer's dots (ADR 0090).
	/// </summary>
	public static readonly Scenario DocumentOnARoll = new Scenario
	{
		Id = "ipp.submission.document-on-a-roll",
		Area = ScenarioArea.Submission,
		Title = "A receipt laid out with Latiprimere.Documents on an 80 mm roll, with a header, a table, a QR code and a footer, is one page as long as what is on it: it reaches the printer as a PDF, on paper of that length, and, made into an ESC/POS receipt by Latiprimere.Documents.Rendering and PDFium, then cut, byte for byte as application/octet-stream",
		Needs = TargetNeeds.None,
		RunAsync = IppSubmissionScenarios.DocumentOnARollAsync
	};

	/// <summary>
	/// A document in embedded TrueType and CFF fonts reaches the printer as it was written, and as a template carrying
	/// its fonts (ADR 0089).
	/// </summary>
	public static readonly Scenario EmbeddedFonts = new Scenario
	{
		Id = "ipp.submission.embedded-fonts",
		Area = ScenarioArea.Submission,
		Title = "A document in Greek, Russian and Chinese, set in Noto Sans, TrueType, falling back to a subset of Noto Sans SC, CID-keyed CFF, with a bold face, a bold and an italic made, and kerning, embeds a subset of each and reaches the printer byte for byte as application/pdf; saved as an .lpdt template carrying its fonts and loaded again it writes the same PDF",
		Needs = TargetNeeds.None,
		RunAsync = IppSubmissionScenarios.EmbeddedFontsAsync
	};

	/// <summary>
	/// A value the printer doesn't support is refused with the printer's own status.
	/// </summary>
	public static readonly Scenario UnsupportedValueRefused = new Scenario
	{
		Id = "ipp.submission.unsupported-value-refused",
		Area = ScenarioArea.Submission,
		Title = "Two-sided printing on a one-sided printer is refused with client-error-attributes-or-values-not-supported by Validate-Job, before the document is sent, and no job is created",
		Needs = TargetNeeds.None,
		RunAsync = IppSubmissionScenarios.UnsupportedValueRefusedAsync
	};

	/// <summary>
	/// The IPP status a printer sends for a job asking for something it can't do.
	/// </summary>
	private const int AttributesOrValuesNotSupported = 0x040B;

	/// <summary>
	/// Runs <see cref="OptionsArrive"/>.
	/// </summary>
	/// <param name="context">The scenario's context.</param>
	/// <returns>A task that completes when the scenario has run.</returns>
	private static async Task OptionsArriveAsync(ScenarioContext context)
	{
		// ippeveprinter's profile, made two-sided and colour so every option is one the printer supports
		FakePrinterProfile profile = (await FakePrinterProfile.LoadIppeveprinterAsync(context.CancellationToken))
			.Set("sides-supported", Tag.Keyword, "one-sided", "two-sided-long-edge", "two-sided-short-edge")
			.Set("print-color-mode-supported", Tag.Keyword, "monochrome", "color");

		await using FakePrinter fake = await FakePrinters.StartAsync(context, new FakePrinterOptions { Profile = profile });
		await using CatalogFixture fixture = FakePrinters.CreateCatalog(fake.PrinterUri);
		IPrinter printer = await fixture.Catalog.GetPrinterAsync(FakePrinters.GetPrinterId(fake), context.CancellationToken);

		PrinterCapabilities capabilities = await printer.GetCapabilitiesAsync(context.CancellationToken);
		context.Check("the capabilities include long-edge two-sided printing", capabilities.DuplexModes.Contains(DuplexMode.LongEdge));
		MediaSize? a4 = capabilities.MediaSizes.FirstOrDefault(size => size.Name == "iso_a4_210x297mm");
		context.Require("the capabilities include A4", a4 is not null);

		byte[] pdf = await File.ReadAllBytesAsync(Path.Combine(AppContext.BaseDirectory, "Data", TestDocuments.ThreePages), context.CancellationToken);
		using MemoryStream document = new MemoryStream(pdf);

		PrintOptions options = new PrintOptions
		{
			JobName = "Latiprimere end-to-end options",
			Copies = 2,
			Duplex = DuplexMode.LongEdge,
			ColorMode = ColorMode.Monochrome,
			Orientation = PageOrientation.Landscape,
			MediaSize = a4,
			VendorOptions = new Dictionary<string, string> { ["ipp:print-quality"] = "5" }
		};

		IPrintJob job = await printer.SubmitAsync(PrintContent.FromPdf(document), options, context.CancellationToken);
		PrintJobStatus status = await JobFollower.WaitUntilFinishedAsync(context, job);
		await FakePrinters.SaveRequestsAsync(context, fake);
		context.CheckEqual("the job completes", PrintJobState.Completed, status.State);

		RecordedRequest printJob = fake.GetRequests(IppOperation.PrintJob).Single();
		context.CheckEqual("job-name is the job's name", "Latiprimere end-to-end options", printJob.Find("job-name")?.Value);
		context.CheckEqual("document-format is application/pdf", "application/pdf", printJob.Find("document-format")?.Value);
		context.Check("requesting-user-name is sent", !string.IsNullOrEmpty(printJob.Find("requesting-user-name")?.Value));
		context.CheckEqual("copies is 2", "2", printJob.Find("copies")?.Value);
		context.CheckEqual("the copies are collated, though the job doesn't say", "separate-documents-collated-copies", printJob.Find("multiple-document-handling")?.Value);
		context.CheckEqual("sides is two-sided-long-edge", "two-sided-long-edge", printJob.Find("sides")?.Value);
		context.CheckEqual("print-color-mode is monochrome", "monochrome", printJob.Find("print-color-mode")?.Value);
		context.CheckEqual("orientation-requested is landscape (4)", "4", printJob.Find("orientation-requested")?.Value);
		context.CheckEqual("print-scaling is auto-fit, so a turned page is shrunk to fit", "auto-fit", printJob.Find("print-scaling")?.Value);
		context.CheckEqual("media is A4", "iso_a4_210x297mm", printJob.Find("media")?.Value);
		context.Check("no media-col is sent with media", printJob.Find("media-col") is null);
		context.CheckEqual("print-quality is high (5), from the vendor option", "5", printJob.Find("print-quality")?.Value);
		context.Check("the PDF arrives unchanged", printJob.Document.AsSpan().SequenceEqual(pdf), $"{printJob.Document.Length} bytes received, {pdf.Length} sent");
	}

	/// <summary>
	/// Runs <see cref="TrayAndSize"/>.
	/// </summary>
	/// <param name="context">The scenario's context.</param>
	/// <returns>A task that completes when the scenario has run.</returns>
	private static async Task TrayAndSizeAsync(ScenarioContext context)
	{
		await using FakePrinter fake = await FakePrinters.StartAsync(context);
		await using CatalogFixture fixture = FakePrinters.CreateCatalog(fake.PrinterUri);
		IPrinter printer = await fixture.Catalog.GetPrinterAsync(FakePrinters.GetPrinterId(fake), context.CancellationToken);

		PrinterCapabilities capabilities = await printer.GetCapabilitiesAsync(context.CancellationToken);
		InputTray? manual = capabilities.InputTrays.FirstOrDefault(tray => tray.Id == "manual");
		MediaSize? a4 = capabilities.MediaSizes.FirstOrDefault(size => size.Name == "iso_a4_210x297mm");
		context.Require("the capabilities include the manual tray and A4", manual is not null && a4 is not null);

		using FileStream document = TestDocuments.Open(TestDocuments.ThreePages);
		PrintOptions options = new PrintOptions { InputTray = manual, MediaSize = a4 };
		IPrintJob job = await printer.SubmitAsync(PrintContent.FromPdf(document), options, context.CancellationToken);
		PrintJobStatus status = await JobFollower.WaitUntilFinishedAsync(context, job);
		await FakePrinters.SaveRequestsAsync(context, fake);
		context.CheckEqual("the job completes", PrintJobState.Completed, status.State);

		RecordedRequest printJob = fake.GetRequests(IppOperation.PrintJob).Single();
		string mediaCol = printJob.Find("media-col")?.Value ?? string.Empty;
		context.Check("media-col names the manual tray", mediaCol.Contains("media-source=manual", StringComparison.Ordinal), mediaCol);
		context.Check("media-col gives A4 as 21000 x 29700", mediaCol.Contains("x-dimension=21000", StringComparison.Ordinal) && mediaCol.Contains("y-dimension=29700", StringComparison.Ordinal), mediaCol);
		context.Check("media isn't sent as well", printJob.Find("media") is null);
	}

	/// <summary>
	/// Runs <see cref="RawBytes"/>.
	/// </summary>
	/// <param name="context">The scenario's context.</param>
	/// <returns>A task that completes when the scenario has run.</returns>
	private static async Task RawBytesAsync(ScenarioContext context)
	{
		await using FakePrinter fake = await FakePrinters.StartAsync(context);
		await using CatalogFixture fixture = FakePrinters.CreateCatalog(fake.PrinterUri);
		IPrinter printer = await fixture.Catalog.GetPrinterAsync(FakePrinters.GetPrinterId(fake), context.CancellationToken);
		byte[] expected = RawData.Create(IppSubmissionScenarios.RawBytes.Id);
		using MemoryStream data = new MemoryStream(expected);

		IPrintJob job = await printer.SubmitAsync(PrintContent.FromRaw(data), PrintOptions.Default, context.CancellationToken);
		PrintJobStatus status = await JobFollower.WaitUntilFinishedAsync(context, job);
		await FakePrinters.SaveRequestsAsync(context, fake);
		context.CheckEqual("the job completes", PrintJobState.Completed, status.State);

		RecordedRequest printJob = fake.GetRequests(IppOperation.PrintJob).Single();
		context.CheckEqual("document-format is application/octet-stream", "application/octet-stream", printJob.Find("document-format")?.Value);
		context.Check("the printer received the same bytes", printJob.Document.AsSpan().SequenceEqual(expected), $"{printJob.Document.Length} bytes received, {expected.Length} sent");
		context.CheckEqual("no job template attributes are sent for the defaults", 0, printJob.JobAttributes.Count);
	}

	/// <summary>
	/// Runs <see cref="SeveralRawDocuments"/>.
	/// </summary>
	/// <param name="context">The scenario's context.</param>
	/// <returns>A task that completes when the scenario has run.</returns>
	private static async Task SeveralRawDocumentsAsync(ScenarioContext context)
	{
		byte[] first = RawData.Create(IppSubmissionScenarios.SeveralRawDocuments.Id + "/1");
		byte[] second = RawData.Create(IppSubmissionScenarios.SeveralRawDocuments.Id + "/2");

		// A printer that takes several documents in a job
		await using (FakePrinter fake = await FakePrinters.StartAsync(context))
		{
			fake.Behaviour.SupportsMultipleDocuments = true;
			await using CatalogFixture fixture = FakePrinters.CreateCatalog(fake.PrinterUri);
			IPrinter printer = await fixture.Catalog.GetPrinterAsync(FakePrinters.GetPrinterId(fake), context.CancellationToken);

			IPrintJob job = await printer.SubmitAsync([PrintContent.FromRaw(new MemoryStream(first)), PrintContent.FromRaw(new MemoryStream(second))], new PrintOptions { JobName = "Labels" }, context.CancellationToken);
			PrintJobStatus status = await JobFollower.WaitUntilFinishedAsync(context, job);
			await FakePrinters.SaveRequestsAsync(context, fake);
			context.CheckEqual("the job completes", PrintJobState.Completed, status.State);

			context.CheckEqual("no Print-Job is sent", 0, fake.GetRequests(IppOperation.PrintJob).Count);
			RecordedRequest? created = fake.GetRequests(IppOperation.CreateJob).SingleOrDefault();
			context.CheckEqual("one Create-Job names the job", "Labels", created?.Find("job-name")?.Value);

			IReadOnlyList<RecordedRequest> sent = fake.GetRequests(IppOperation.SendDocument);
			context.CheckEqual("a Send-Document goes for each", 2, sent.Count);
			context.Check("each carries its document, in order", sent.Count == 2 && sent[0].Document.AsSpan().SequenceEqual(first) && sent[1].Document.AsSpan().SequenceEqual(second));
			context.CheckEqual("only the last says it is", "false,true", string.Join(',', sent.Select(request => request.Find("last-document")?.Value)));
		}

		// The same printer, with two copies: sent separately, CUPS prints each document's copies together (A A B B)
		await using (FakePrinter fake = await FakePrinters.StartAsync(context))
		{
			fake.Behaviour.SupportsMultipleDocuments = true;
			await using CatalogFixture fixture = FakePrinters.CreateCatalog(fake.PrinterUri);
			IPrinter printer = await fixture.Catalog.GetPrinterAsync(FakePrinters.GetPrinterId(fake), context.CancellationToken);

			IPrintJob job = await printer.SubmitAsync([PrintContent.FromRaw(new MemoryStream(first)), PrintContent.FromRaw(new MemoryStream(second))], new PrintOptions { Copies = 2 }, context.CancellationToken);
			PrintJobStatus status = await JobFollower.WaitUntilFinishedAsync(context, job);
			await FakePrinters.SaveRequestsAsync(context, fake);
			context.CheckEqual("with two copies, the job completes", PrintJobState.Completed, status.State);

			RecordedRequest? printJob = fake.GetRequests(IppOperation.PrintJob).SingleOrDefault();
			context.Check("and one Print-Job carries both, one after the other", printJob?.Document.AsSpan().SequenceEqual([.. first, .. second]) == true);
			context.CheckEqual("asking for two copies of the set", "2", printJob?.JobAttributes.FirstOrDefault(attribute => attribute.Name == "copies")?.Value);
			context.CheckEqual("with no Create-Job", 0, fake.GetRequests(IppOperation.CreateJob).Count);
		}

		// A printer that takes one
		await using (FakePrinter fake = await FakePrinters.StartAsync(context))
		{
			await using CatalogFixture fixture = FakePrinters.CreateCatalog(fake.PrinterUri);
			IPrinter printer = await fixture.Catalog.GetPrinterAsync(FakePrinters.GetPrinterId(fake), context.CancellationToken);

			IPrintJob job = await printer.SubmitAsync([PrintContent.FromRaw(new MemoryStream(first)), PrintContent.FromRaw(new MemoryStream(second))], PrintOptions.Default, context.CancellationToken);
			PrintJobStatus status = await JobFollower.WaitUntilFinishedAsync(context, job);
			await FakePrinters.SaveRequestsAsync(context, fake);
			context.CheckEqual("to a printer taking one document a job, the job completes", PrintJobState.Completed, status.State);

			RecordedRequest? printJob = fake.GetRequests(IppOperation.PrintJob).SingleOrDefault();
			context.Check("and one Print-Job carries both, one after the other", printJob?.Document.AsSpan().SequenceEqual([.. first, .. second]) == true);
			context.CheckEqual("no Create-Job is sent", 0, fake.GetRequests(IppOperation.CreateJob).Count);
		}
	}

	/// <summary>
	/// Runs <see cref="SendDocumentTimeOut"/>.
	/// </summary>
	/// <param name="context">The scenario's context.</param>
	/// <returns>A task that completes when the scenario has run.</returns>
	private static async Task SendDocumentTimeOutAsync(ScenarioContext context)
	{
		await using FakePrinter fake = await FakePrinters.StartAsync(context);
		fake.Behaviour.SupportsMultipleDocuments = true;
		fake.Behaviour.MultipleOperationTimeOut = TimeSpan.FromSeconds(1);
		await using CatalogFixture fixture = FakePrinters.CreateCatalog(fake.PrinterUri);
		IPrinter printer = await fixture.Catalog.GetPrinterAsync(FakePrinters.GetPrinterId(fake), context.CancellationToken);

		// The second document comes well after the time out
		byte[] first = RawData.Create(IppSubmissionScenarios.SendDocumentTimeOut.Id + "/1");
		using DelayedStream slow = new DelayedStream(RawData.Create(IppSubmissionScenarios.SendDocumentTimeOut.Id + "/2"), TimeSpan.FromSeconds(3));
		PrintException? refusal = null;

		try
		{
			await printer.SubmitAsync([PrintContent.FromRaw(new MemoryStream(first)), PrintContent.FromRaw(slow)], PrintOptions.Default, context.CancellationToken);
		}
		catch (PrintException exception)
		{
			refusal = exception;
		}

		await FakePrinters.SaveRequestsAsync(context, fake);
		context.Check("the submission fails", refusal is not null, refusal?.Message ?? "it was accepted");
		context.CheckEqual("with the late document's refusal", (int)IppStatusCode.ClientErrorNotPossible, refusal?.NativeErrorCode);

		IReadOnlyList<RecordedRequest> sent = fake.GetRequests(IppOperation.SendDocument);
		context.CheckEqual("the first document was taken", IppStatusCode.SuccessfulOk, sent.Count > 0 ? sent[0].StatusCode : null);
		context.CheckEqual("the late one wasn't", IppStatusCode.ClientErrorNotPossible, sent.Count > 1 ? sent[1].StatusCode : null);

		IReadOnlyList<PrintJobInfo> jobs = await printer.GetJobsAsync(new PrintJobQuery { IncludeFinished = true }, context.CancellationToken);
		context.CheckEqual("the job ended aborted", PrintJobState.Aborted, jobs.SingleOrDefault()?.Status.State);
	}

	/// <summary>
	/// Runs <see cref="CloseJob"/>, sending the operations straight to the printer, as Latiprimere sends no Close-Job.
	/// </summary>
	/// <param name="context">The scenario's context.</param>
	/// <returns>A task that completes when the scenario has run.</returns>
	private static async Task CloseJobAsync(ScenarioContext context)
	{
		await using FakePrinter fake = await FakePrinters.StartAsync(context);
		fake.Behaviour.SupportsMultipleDocuments = true;
		await using CatalogFixture fixture = FakePrinters.CreateCatalog(fake.PrinterUri);
		IPrinter printer = await fixture.Catalog.GetPrinterAsync(FakePrinters.GetPrinterId(fake), context.CancellationToken);

		using HttpClient httpClient = new HttpClient();
		SharpIppClient client = new SharpIppClient(httpClient);
		IppValue<Uri> printerUri = new IppValue<Uri>(fake.PrinterUri);
		StringWithLanguage user = new StringWithLanguage("scenario");

		CreateJobResponse created = await client.CreateJobAsync(new CreateJobRequest
		{
			OperationAttributes = new CreateJobOperationAttributes { PrinterUri = printerUri, RequestingUserName = user }
		}, context.CancellationToken);

		int jobId = created.JobAttributes?.JobId ?? 0;

		using MemoryStream document = new MemoryStream(RawData.Create(IppSubmissionScenarios.CloseJob.Id));

		await client.SendDocumentAsync(new SendDocumentRequest
		{
			Document            = document,
			OperationAttributes = new SendDocumentOperationAttributes
			{
				PrinterUri         = printerUri,
				JobId              = new IppValue<int>(jobId),
				RequestingUserName = user,
				DocumentFormat     = new IppValue<SharpIpp.Protocol.Models.DocumentFormat>(new SharpIpp.Protocol.Models.DocumentFormat("application/octet-stream")),
				LastDocument       = false
			}
		}, context.CancellationToken);

		IPrintJob? job = await printer.GetJobAsync(jobId.ToString(CultureInfo.InvariantCulture), context.CancellationToken);
		PrintJobState? waiting = job is null ? null : (await job.GetStatusAsync(context.CancellationToken)).State;
		context.CheckEqual("sent a document that isn't its last, the job waits", PrintJobState.Pending, waiting);

		CloseJobResponse closed = await client.CloseJobAsync(new CloseJobRequest
		{
			OperationAttributes = new CloseJobOperationAttributes { PrinterUri = printerUri, JobId = new IppValue<int>(jobId), RequestingUserName = user }
		}, context.CancellationToken);

		context.CheckEqual("Close-Job is accepted", IppStatusCode.SuccessfulOk, closed.StatusCode);

		PrintJobState? finished = job is null ? null : (await JobFollower.WaitUntilFinishedAsync(context, job)).State;
		context.CheckEqual("and the job completes", PrintJobState.Completed, finished);

		IppStatusCode unknown;

		try
		{
			unknown = (await client.CloseJobAsync(new CloseJobRequest
			{
				OperationAttributes = new CloseJobOperationAttributes { PrinterUri = printerUri, JobId = new IppValue<int>(jobId + 100), RequestingUserName = user }
			}, context.CancellationToken)).StatusCode;
		}
		catch (SharpIpp.Exceptions.IppResponseException exception)
		{
			unknown = exception.ResponseMessage?.StatusCode ?? IppStatusCode.ServerErrorInternalError;
		}

		await FakePrinters.SaveRequestsAsync(context, fake);
		context.CheckEqual("Close-Job for a job it doesn't know is refused", IppStatusCode.ClientErrorNotFound, unknown);
	}

	/// <summary>
	/// Runs <see cref="BuiltLabelAndReceipt"/>.
	/// </summary>
	/// <param name="context">The scenario's context.</param>
	/// <returns>A task that completes when the scenario has run.</returns>
	private static async Task BuiltLabelAndReceiptAsync(ScenarioContext context)
	{
		await using FakePrinter fake = await FakePrinters.StartAsync(context);
		await using CatalogFixture fixture = FakePrinters.CreateCatalog(fake.PrinterUri);
		IPrinter printer = await fixture.Catalog.GetPrinterAsync(FakePrinters.GetPrinterId(fake), context.CancellationToken);

		// A checkerboard, so the image's dots are both black and white
		byte[] pixels = new byte[64 * 64];

		for (int index = 0; index < pixels.Length; index++)
		{
			pixels[index] = (byte)((((index % 64) / 8) + (index / 64 / 8)) % 2 == 0 ? 0 : 255);
		}

		MonochromeImage image = MonochromeImage.FromGray(pixels, 64, 64);

		ZplLabel label = new ZplLabel(new ZplLabelSettings { WidthMillimeters = 100, LengthMillimeters = 60 })
			.Text(40, 30, "Order 1042 ^ café", ZplFont.Scalable(40))
			.Code128(40, 90, "1042", heightDots: 80)
			.QrCode(500, 90, "https://example.com/track/1042")
			.Image(300, 90, image);

		EscPosReceipt receipt = new EscPosReceipt(new EscPosSettings { CodePage = EscPosCodePage.Pc858 })
			.Bold()
			.Line("Corner Café")
			.Normal()
			.Columns("Flat white", "€3.20")
			.Ean13("4006381333931")
			.QrCode("https://example.com/receipts/1042")
			.Image(image)
			.Cut();

		IPrintJob labelJob = await printer.SubmitAsync(label.ToPrintContent(), PrintOptions.Default, context.CancellationToken);
		PrintJobStatus labelStatus = await JobFollower.WaitUntilFinishedAsync(context, labelJob);
		IPrintJob receiptJob = await printer.SubmitAsync(receipt.ToPrintContent(), PrintOptions.Default, context.CancellationToken);
		PrintJobStatus receiptStatus = await JobFollower.WaitUntilFinishedAsync(context, receiptJob);
		await FakePrinters.SaveRequestsAsync(context, fake);

		context.CheckEqual("the label's job completes", PrintJobState.Completed, labelStatus.State);
		context.CheckEqual("the receipt's job completes", PrintJobState.Completed, receiptStatus.State);

		RecordedRequest[] printJobs = [.. fake.GetRequests(IppOperation.PrintJob)];
		context.Require("the printer received two jobs", printJobs.Length == 2);

		byte[] labelBytes = label.ToArray();
		byte[] receiptBytes = receipt.ToArray();
		context.CheckEqual("the label is sent as application/octet-stream", "application/octet-stream", printJobs[0].Find("document-format")?.Value);
		context.Check("the printer received the label byte for byte", printJobs[0].Document.AsSpan().SequenceEqual(labelBytes), $"{printJobs[0].Document.Length} bytes received, {labelBytes.Length} sent");
		context.Check("the printer received the receipt byte for byte", printJobs[1].Document.AsSpan().SequenceEqual(receiptBytes), $"{printJobs[1].Document.Length} bytes received, {receiptBytes.Length} sent");
	}

	/// <summary>
	/// Runs <see cref="DocumentOnARoll"/>.
	/// </summary>
	/// <param name="context">The scenario's context.</param>
	/// <returns>A task that completes when the scenario has run.</returns>
	private static async Task DocumentOnARollAsync(ScenarioContext context)
	{
		await using FakePrinter fake = await FakePrinters.StartAsync(context);
		await using CatalogFixture fixture = FakePrinters.CreateCatalog(fake.PrinterUri);
		IPrinter printer = await fixture.Catalog.GetPrinterAsync(FakePrinters.GetPrinterId(fake), context.CancellationToken);

		Document document = Document.Create(PageSettings.ForRoll(Length.FromMillimeters(80)), builder =>
		{
			builder.Header(header => header.Text("Corner Café", TextStyle.Default.WithSize(16).Bold(), TextAlignment.Center));

			builder.Content(content =>
			{
				content.Table(table =>
				{
					table.Columns(columns =>
					{
						columns.Relative(3);
						columns.Relative(1);
					});
					table.Row("Flat white", "€3.20");
					table.Row("Banana bread", "€2.80");
				});
				content.QrCode("https://example.com/receipts/1042", moduleWidth: Length.FromMillimeters(0.8));
			});
			builder.Footer(footer => footer.Text("Thank you", TextStyle.Default, TextAlignment.Center));
		});

		PdfiumRasterizer rasterizer = new PdfiumRasterizer();
		byte[] pdf = document.ToPdf();
		PageSize page;

		using (IRasterDocument opened = rasterizer.Open(new MemoryStream(pdf)))
		{
			context.CheckEqual("the receipt is one page", 1, opened.PageCount);
			page = opened.GetPageSize(0);
		}

		int length = (int)Math.Round(page.HeightPoints / 72 * 2540);
		context.Check("the page is only as long as what is on it", length is > 5000 and < 12000, $"{length / 100.0} mm");

		EscPosReceipt receipt = document.ToEscPosReceipt(rasterizer).Cut();
		IPrintJob pdfJob = await printer.PrintAsync(document, PrintOptions.Default, context.CancellationToken);
		PrintJobStatus pdfStatus = await JobFollower.WaitUntilFinishedAsync(context, pdfJob);
		IPrintJob receiptJob = await printer.SubmitAsync(receipt.ToPrintContent(), PrintOptions.Default, context.CancellationToken);
		PrintJobStatus receiptStatus = await JobFollower.WaitUntilFinishedAsync(context, receiptJob);
		await FakePrinters.SaveRequestsAsync(context, fake);

		context.CheckEqual("the PDF's job completes", PrintJobState.Completed, pdfStatus.State);
		context.CheckEqual("the receipt's job completes", PrintJobState.Completed, receiptStatus.State);

		RecordedRequest[] printJobs = [.. fake.GetRequests(IppOperation.PrintJob)];
		context.Require("the printer received two jobs", printJobs.Length == 2);
		context.Check("the printer received the PDF byte for byte", printJobs[0].Document.AsSpan().SequenceEqual(pdf), $"{printJobs[0].Document.Length} bytes received, {pdf.Length} sent");

		string paper = printJobs[0].Find("media-col")?.Value ?? string.Empty;
		context.Check("the PDF's paper is 80 mm by the page's length", paper.Contains("x-dimension=8000", StringComparison.Ordinal) && paper.Contains($"y-dimension={length}", StringComparison.Ordinal), paper);

		byte[] receiptBytes = receipt.ToArray();
		context.CheckEqual("the receipt is sent as application/octet-stream", "application/octet-stream", printJobs[1].Find("document-format")?.Value);
		context.Check("the printer received the receipt byte for byte", printJobs[1].Document.AsSpan().SequenceEqual(receiptBytes), $"{printJobs[1].Document.Length} bytes received, {receiptBytes.Length} sent");
	}

	/// <summary>
	/// Runs <see cref="EmbeddedFonts"/>.
	/// </summary>
	/// <param name="context">The scenario's context.</param>
	/// <returns>A task that completes when the scenario has run.</returns>
	private static async Task EmbeddedFontsAsync(ScenarioContext context)
	{
		await using FakePrinter fake = await FakePrinters.StartAsync(context);
		await using CatalogFixture fixture = FakePrinters.CreateCatalog(fake.PrinterUri);
		IPrinter printer = await fixture.Catalog.GetPrinterAsync(FakePrinters.GetPrinterId(fake), context.CancellationToken);
		PrinterCapabilities capabilities = await printer.GetCapabilitiesAsync(context.CancellationToken);

		string fonts = Path.Combine(AppContext.BaseDirectory, "Data", "Fonts");
		FontFamily chinese = FontFamily.Create("Noto Sans SC", FontFace.FromFile(Path.Combine(fonts, "NotoSansSC-Subset.otf")));
		FontFamily notoSans = FontFamily.Create("Noto Sans", FontFace.FromFile(Path.Combine(fonts, "NotoSans-Regular.ttf")), bold: FontFace.FromFile(Path.Combine(fonts, "NotoSans-Bold.ttf"))).WithFallbacks(chinese);
		TextStyle text = TextStyle.Default.WithFamily(notoSans).WithSize(12);

		Document document = Document.Create(PageSettings.ForPrinter(capabilities, MediaSize.A4), builder =>
		{
			builder.Information(title: "Embedded fonts");
			builder.DefaultTextStyle(text);
			builder.Content(content =>
			{
				content.Text("Thank you from WAVE Traders", text.WithSize(18).Bold());
				content.Text("Ευχαριστούμε για την παραγγελία σας");
				content.Text("Спасибо за ваш заказ", text.Italic());
				content.Text("感谢您的订购", text.Bold());
				content.Text("如有任何问题，请随时联系我们，我们会尽快回复。", text.Italic());
			});
		});

		byte[] pdf = document.ToPdf();
		string written = System.Text.Encoding.Latin1.GetString(pdf);
		context.Check("the PDF embeds a TrueType subset", written.Contains("/FontFile2", StringComparison.Ordinal));
		context.Check("the PDF embeds a CFF subset", written.Contains("/FontFile3", StringComparison.Ordinal));
		context.Check("each face has a ToUnicode map, for its text to copy", written.Contains("/ToUnicode", StringComparison.Ordinal));

		IPrintJob job = await printer.SubmitAsync(document.ToPrintContent(), PrintOptions.Default, context.CancellationToken);
		PrintJobStatus status = await JobFollower.WaitUntilFinishedAsync(context, job);
		await FakePrinters.SaveRequestsAsync(context, fake);
		context.CheckEqual("the job completes", PrintJobState.Completed, status.State);

		RecordedRequest printJob = fake.GetRequests(IppOperation.PrintJob).Single();
		context.CheckEqual("the document is sent as application/pdf", "application/pdf", printJob.Find("document-format")?.Value);
		context.Check("the printer received the PDF byte for byte", printJob.Document.AsSpan().SequenceEqual(pdf), $"{printJob.Document.Length} bytes received, {pdf.Length} written");

		// Saved as a template, its fonts go with it, and loaded again it writes the same PDF (ADR 0089, D9)
		using MemoryStream saved = new MemoryStream();
		DocumentTemplate.FromDocument(document).Save(saved);
		saved.Position = 0;
		byte[] reloaded = DocumentTemplate.Load(saved).Build(DocumentModel.FromDictionary(new Dictionary<string, object?>())).ToPdf();
		context.Check("the document saved as a template and loaded again writes the same PDF", reloaded.AsSpan().SequenceEqual(pdf), $"{saved.Length} bytes saved, {reloaded.Length} written from them, {pdf.Length} at first");
	}

	/// <summary>
	/// Runs <see cref="BuiltDocument"/>.
	/// </summary>
	/// <param name="context">The scenario's context.</param>
	/// <returns>A task that completes when the scenario has run.</returns>
	private static async Task BuiltDocumentAsync(ScenarioContext context)
	{
		await using FakePrinter fake = await FakePrinters.StartAsync(context);
		await using CatalogFixture fixture = FakePrinters.CreateCatalog(fake.PrinterUri);
		IPrinter printer = await fixture.Catalog.GetPrinterAsync(FakePrinters.GetPrinterId(fake), context.CancellationToken);
		PrinterCapabilities capabilities = await printer.GetCapabilitiesAsync(context.CancellationToken);

		DocumentImage logo;
		DocumentImage photo;

		using (FileStream png = TestDocuments.Open(TestDocuments.PhotoPng))
		using (FileStream jpeg = TestDocuments.Open(TestDocuments.PhotoJpeg))
		{
			logo = DocumentImage.FromStream(png);
			photo = DocumentImage.FromStream(jpeg);
		}

		Document document = Document.Create(PageSettings.ForPrinter(capabilities, MediaSize.A4), builder =>
		{
			builder.Information(title: "Packing slip 1042");
			builder.Header(header => header.Background(Color.FromHex("#1F4E79")).Padding(Length.FromMillimeters(2)).StackHorizontally(row =>
			{
				row.Item(Length.FromMillimeters(15)).Image(logo);
				row.Item().Padding(new Edges(Length.FromMillimeters(3), Length.Zero, Length.Zero, Length.Zero)).Text("Corner Caf\u00E9", TextStyle.Default.WithColor(Color.White));
				row.Item(Length.FromMillimeters(15)).Image(photo);
			}));
			builder.Content(content =>
			{
				content.Height(Length.FromMillimeters(12)).Box(fill: Color.FromGray(235), stroke: Color.Black, cornerRadius: Length.FromMillimeters(3));
				content.HorizontalLine(Length.FromPoints(0.5), style: LineStyle.Dashed);
				content.StackHorizontally(row =>
				{
					row.Item(Length.FromMillimeters(60)).Barcode(BarcodeKind.Code128, "SLIP-1042", Length.FromMillimeters(12));
					row.Item(Length.FromMillimeters(40)).Barcode(BarcodeKind.Ean13, "590123412345", Length.FromMillimeters(12));
					row.Item(Length.FromMillimeters(20)).QrCode("https://example.com/slips/1042");
					row.Item(Length.FromMillimeters(15)).DataMatrix("1042");
					row.RelativeItem(1).Pdf417("Packing slip 1042, Corner Caf\u00E9");
				});
				content.Table(table =>
				{
					table.Columns(columns => columns.Relative(3).Auto().Fixed(Length.FromMillimeters(25)));
					table.HeaderStyle(TextStyle.Default.Bold());
					table.AlternateRowBackground(Color.FromGray(240));
					table.Header("Item", "Quantity", "Price");

					for (int line = 1; line <= 150; line++)
					{
						string number = line.ToString(CultureInfo.InvariantCulture);
						table.Row("Item " + number, number, number + ".00");
					}

					table.Footer("Total", string.Empty, "11325.00");
				});
			});
			builder.Footer(footer => footer.AlignCenter().PageNumber("Page {0} of {1}"));
		});

		context.Check("the document runs to several pages", document.CountPages() > 1, $"{document.CountPages()} pages");

		IPrintJob job = await printer.SubmitAsync(document.ToPrintContent(), PrintOptions.Default, context.CancellationToken);
		PrintJobStatus status = await JobFollower.WaitUntilFinishedAsync(context, job);
		await FakePrinters.SaveRequestsAsync(context, fake);
		context.CheckEqual("the job completes", PrintJobState.Completed, status.State);

		RecordedRequest printJob = fake.GetRequests(IppOperation.PrintJob).Single();
		byte[] pdf = document.ToPdf();
		context.CheckEqual("the document is sent as application/pdf", "application/pdf", printJob.Find("document-format")?.Value);
		context.Check("the printer received the PDF byte for byte", printJob.Document.AsSpan().SequenceEqual(pdf), $"{printJob.Document.Length} bytes received, {pdf.Length} written");

		// The document saved as a template and loaded again, images and all, writes the same PDF (ADR 0079)
		using MemoryStream saved = new MemoryStream();
		DocumentTemplate.FromDocument(document).Save(saved);
		saved.Position = 0;
		byte[] reloaded = DocumentTemplate.Load(saved).Build(DocumentModel.FromDictionary(new Dictionary<string, object?>())).ToPdf();
		context.Check("the document saved as a template and loaded again writes the same PDF", reloaded.AsSpan().SequenceEqual(pdf), $"{saved.Length} bytes saved, {reloaded.Length} written from them, {pdf.Length} at first");

		// A template with placeholders and a repeat, filled from JSON
		Action<DocumentBuilder> describeSlip = builder => builder.Content(content =>
		{
			content.Text(Placeholder.For("Shop"), TextStyle.Default.Bold());
			content.Repeat("Lines").Text(text => text.Value(Placeholder.For("$index")).Span(". ").Value(Placeholder.For("Item")).Span(" ").Value(Placeholder.For("Price", "0.00")));
			content.Barcode(BarcodeKind.Code128, Placeholder.For("Number"));
		});
		DocumentTemplate slip = DocumentTemplate.Create(PageSettings.For(MediaSize.A6), describeSlip);
		using JsonDocument data = JsonDocument.Parse("""{ "Shop": "Corner Caf\u00E9", "Number": "SLIP-1042", "Lines": [ { "Item": "Tea", "Price": 2.5 }, { "Item": "Cake", "Price": 3 } ] }""");
		Document filled = slip.Build(DocumentModel.FromJson(data.RootElement));
		Document inCode = Document.Create(PageSettings.For(MediaSize.A6), builder => builder.Content(content =>
		{
			content.Text("Corner Caf\u00E9", TextStyle.Default.Bold());
			content.Text(text => text.Span("1").Span(". ").Span("Tea").Span(" ").Span("2.50"));
			content.Text(text => text.Span("2").Span(". ").Span("Cake").Span(" ").Span("3.00"));
			content.Barcode(BarcodeKind.Code128, "SLIP-1042");
		}));
		context.Check("a template filled from JSON writes the PDF built in code", filled.ToPdf().AsSpan().SequenceEqual(inCode.ToPdf()));

		// The same template for a model the source generator describes, filled from it
		DocumentTemplate<PackingSlip> typedSlip = DocumentTemplate.Create(PackingSlipModels.Default.PackingSlip, PageSettings.For(MediaSize.A6), describeSlip);
		Document fromModel = typedSlip.Build(new PackingSlip("Corner Caf\u00E9", "SLIP-1042", [new PackingSlipLine("Tea", 2.5m), new PackingSlipLine("Cake", 3m)]));
		context.Check("a template filled from a model the source generator describes writes the PDF built in code", fromModel.ToPdf().AsSpan().SequenceEqual(inCode.ToPdf()));
	}

	/// <summary>
	/// Runs <see cref="UnsupportedValueRefused"/>.
	/// </summary>
	/// <param name="context">The scenario's context.</param>
	/// <returns>A task that completes when the scenario has run.</returns>
	private static async Task UnsupportedValueRefusedAsync(ScenarioContext context)
	{
		await using FakePrinter fake = await FakePrinters.StartAsync(context);
		await using CatalogFixture fixture = FakePrinters.CreateCatalog(fake.PrinterUri);
		IPrinter printer = await fixture.Catalog.GetPrinterAsync(FakePrinters.GetPrinterId(fake), context.CancellationToken);
		using FileStream document = TestDocuments.Open(TestDocuments.ThreePages);
		PrintOptions options = new PrintOptions { Duplex = DuplexMode.LongEdge };

		PrintException? exception = null;

		try
		{
			await printer.SubmitAsync(PrintContent.FromPdf(document), options, context.CancellationToken);
		}
		catch (PrintException caught)
		{
			exception = caught;
		}

		await FakePrinters.SaveRequestsAsync(context, fake);
		context.Require("submitting throws a PrintException", exception is not null);
		context.Note("Message: " + exception!.Message);
		context.CheckEqual("its error code is the printer's status 0x040B", (int?)IppSubmissionScenarios.AttributesOrValuesNotSupported, exception.NativeErrorCode);

		// Validate-Job carries the job's attributes without the document, so the refusal costs no upload (ADR 0033)
		IReadOnlyList<RecordedRequest> validations = fake.GetRequests(IppOperation.ValidateJob);
		context.CheckEqual("the job's attributes are validated once", 1, validations.Count);
		context.Check("Validate-Job is what the printer refused", validations.All(request => request.StatusCode == (IppStatusCode)IppSubmissionScenarios.AttributesOrValuesNotSupported));
		context.Check("Validate-Job asked for two-sided printing", validations.Single().Find("sides")?.Value == "two-sided-long-edge");
		context.CheckEqual("the document is never sent", 0, fake.GetRequests(IppOperation.PrintJob).Count);
	}
}
