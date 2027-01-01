using System.ComponentModel;
using System.Diagnostics;
using System.Net.Security;
using System.Net.Sockets;
using System.Security.Cryptography;
using Latiprimere.Documents;
using Latiprimere.Documents.Templates;
using Latiprimere.EndToEnd.Support;
using Latiprimere.FakeEsclScanner;
using Latiprimere.FakeIppPrinter;
using Latiprimere.Rendering;
using Latiprimere.Rendering.Pdfium;
using Latiprimere.Testing.Fixtures;
using SharpIpp.Protocol.Models;

namespace Latiprimere.EndToEnd.Scenarios;

/// <summary>
/// The command-line sample (<c>samples/Latiprimere.Cli</c>), run as a program against the scripted printer, which
/// records what reaches it.
/// </summary>
public static class CliScenarios
{
	/// <summary>
	/// The CLI lists, describes and prints to an IPP printer, and reports a refusal with its exit code.
	/// </summary>
	public static readonly Scenario AgainstFakePrinter = new Scenario
	{
		Id = "samples.cli.ipp-printer",
		Area = ScenarioArea.Samples,
		Title = "The CLI lists an IPP printer, shows its capabilities, previews the pages a job would print as PNGs without printing them, prints with paper, tray, colour, pages, quality and a vendor option that all reach the printer, exits with 1 when the printer refuses a value, with 3 when release finds nothing to release, and with 64 for a printer address that isn't one",
		Needs = TargetNeeds.None,
		RunAsync = CliScenarios.AgainstFakePrinterAsync
	};

	/// <summary>
	/// The CLI fills a document template from JSON and prints it.
	/// </summary>
	public static readonly Scenario PrintTemplate = new Scenario
	{
		Id = "samples.cli.print-template",
		Area = ScenarioArea.Samples,
		Title = "The CLI fills the Examples' packing slip template from JSON and prints it on the template's A4, the printer receiving the PDF the Examples build in code; a template on a roll prints on paper as long as what is on it; one that fits on no page, and data the template can't use, exit with 64 and say why",
		Needs = TargetNeeds.None,
		RunAsync = CliScenarios.PrintTemplateAsync
	};

	/// <summary>
	/// The CLI prints to a printer over IPPS once its certificate's fingerprint is listed, and says how to list it.
	/// </summary>
	public static readonly Scenario AgainstSecurePrinter = new Scenario
	{
		Id = "samples.cli.ipps-printer",
		Area = ScenarioArea.Samples,
		Title = "The CLI refuses an ipps:// printer's self-signed certificate with exit code 1, giving the fingerprint and LATIPRIMERE_IPP_FINGERPRINTS to list it in; with it listed, prints and shows the job's reasons; and exits with 64 for a fingerprint that isn't one",
		Needs = TargetNeeds.None,
		RunAsync = CliScenarios.AgainstSecurePrinterAsync
	};

	/// <summary>
	/// The CLI sends an account, banner pages, what the pages hold and a label printer's settings, lists them in
	/// <c>caps</c>, and takes a PIN only from its environment variable (ADR 0084).
	/// </summary>
	public static readonly Scenario OfficeAndLabelSettings = new Scenario
	{
		Id = "samples.cli.office-and-label-settings",
		Area = ScenarioArea.Samples,
		Title = "The CLI lists a printer's account, banner pages, optimisation, darkness, speeds and label tracking in caps, prints with --account, --banner-pages, --optimize-for, --darkness, --print-speed and --media-tracking that all reach the printer, tracking inside media-col, and refuses a PIN from LATIPRIMERE_RELEASE_PIN over plain IPP with exit code 1 without ever showing it",
		Needs = TargetNeeds.None,
		RunAsync = CliScenarios.OfficeAndLabelSettingsAsync
	};

	/// <summary>
	/// The CLI trusts the CUPS server's own certificate once its thumbprint is listed, and says how to list it
	/// (ADR 0086, KB-5).
	/// </summary>
	public static readonly Scenario CupsServerThumbprint = new Scenario
	{
		Id = "samples.cli.cups-thumbprint",
		Area = ScenarioArea.Samples,
		Title = "With LATIPRIMERE_KERBEROS, which turns TLS on, the CLI refuses the test container's self-signed CUPS certificate with exit code 1, giving its SHA-256 thumbprint and LATIPRIMERE_CUPS_FINGERPRINTS to list it in; with it listed, in lower case with colons, and a ticket from kinit, it reads the queue's status; and exits with 64 for a thumbprint that isn't one",
		Needs = TargetNeeds.CupsServer | TargetNeeds.CupsContainer | TargetNeeds.KerberosRealm,
		RunAsync = CliScenarios.CupsServerThumbprintAsync
	};

	/// <summary>
	/// The CLI's outbox queues a job for a printer that is off, sends it once the printer is back, and lists and
	/// refuses as it says (ADR 0088, DO-6).
	/// </summary>
	public static readonly Scenario Outbox = new Scenario
	{
		Id = "samples.cli.outbox",
		Area = ScenarioArea.Samples,
		Title = "The CLI's outbox print queues a job for a printer that is off and waits, a second outbox on the folder exits with 1 while it runs, and once the printer is back the job is sent once, whole, within about 30 s, and outbox print exits with 0; then outbox list shows it sent, outbox cancel exits with 3 for it, outbox run finds nothing to send, and --paper exits with 64",
		Needs = TargetNeeds.None,
		RunAsync = CliScenarios.OutboxAsync
	};

	/// <summary>
	/// The CLI lists, describes and scans from a scanner, to one PDF or a file for each page (ADR 0091, SC-6).
	/// </summary>
	public static readonly Scenario Scan = new Scenario
	{
		Id = "samples.cli.scan",
		Area = ScenarioArea.Samples,
		Title = "The CLI lists a scanner, shows what it can do, scans two sheets to one PDF and one page from the glass to a folder with the options given, leaves the file that was there alone and exits with 1 when the feeder is empty, keeps the pages before a jam and exits with 1, exits with 64 for a resolution or an address that isn't one, and refuses an https:// scanner's certificate with 1 until LATIPRIMERE_SCANNER_FINGERPRINTS lists it",
		Needs = TargetNeeds.None,
		RunAsync = CliScenarios.ScanAsync
	};

	/// <summary>
	/// The CLI's exit code when printing fails (<c>ExitCodes.PrintFailed</c>).
	/// </summary>
	private const int PrintFailed = 1;

	/// <summary>
	/// The CLI's exit code for arguments or settings it can't use (<c>ExitCodes.InvalidArguments</c>).
	/// </summary>
	private const int InvalidArguments = 64;

	/// <summary>
	/// The CLI's exit code when a job's state left nothing to change (<c>ExitCodes.NotChanged</c>).
	/// </summary>
	private const int NotChanged = 3;

	/// <summary>
	/// Runs <see cref="Outbox"/>.
	/// </summary>
	/// <param name="context">The scenario's context.</param>
	/// <returns>A task that completes when the scenario has run.</returns>
	private static async Task ScanAsync(ScenarioContext context)
	{
		await using FakeScanner fake = await FakeScanners.StartAsync(context);
		Dictionary<string, string?> environment = new Dictionary<string, string?> { ["LATIPRIMERE_SCANNERS"] = fake.ScannerUri.AbsoluteUri };
		string id = "escl:" + fake.ScannerUri.AbsoluteUri;
		string pdf = context.GetEvidencePath("scanned.pdf");
		string folder = context.GetEvidencePath("pages");

		SampleRun list = await Samples.RunAsync(context, Samples.Cli, ["scanners"], environment);
		context.CheckEqual("'scanners' exits with 0", 0, list.ExitCode);
		context.Require("and lists the scanner by its ID", list.Output.Contains(id, StringComparison.Ordinal), list.Output);

		SampleRun capabilities = await Samples.RunAsync(context, Samples.Cli, ["scan-caps", id], environment);
		context.CheckEqual("'scan-caps' exits with 0", 0, capabilities.ExitCode);
		context.Check("and shows the feeder and its resolutions", capabilities.Output.Contains("Feeder, one side", StringComparison.Ordinal) && capabilities.Output.Contains("300", StringComparison.Ordinal), capabilities.Output);

		// Nothing in the feeder: the file there before stays as it was
		await File.WriteAllTextAsync(pdf, "before", context.CancellationToken);
		SampleRun empty = await Samples.RunAsync(context, Samples.Cli, ["scan", id, pdf, "--source", "feeder"], environment);
		context.CheckEqual("an empty feeder exits with 1", CliScenarios.PrintFailed, empty.ExitCode);
		context.CheckEqual("and leaves the file that was there", "before", await File.ReadAllTextAsync(pdf, context.CancellationToken));

		fake.Behaviour.SheetsInFeeder = 2;
		SampleRun scanned = await Samples.RunAsync(context, Samples.Cli, ["scan", id, pdf, "--paper", "iso_a4_210x297mm", "--color", "gray", "--resolution", "75"], environment);
		context.CheckEqual("'scan' to a PDF exits with 0", 0, scanned.ExitCode);
		context.CheckEqual("with both sheets in it", 2, CliScenarios.CountPages(pdf));

		FakeScanSettings? settings = fake.Requests.Select(request => request.Settings).OfType<FakeScanSettings>().LastOrDefault();
		context.CheckEqual("the scanner is asked for grey", "Grayscale8", settings?.ColorMode);
		context.CheckEqual("at 75 dpi", 75, settings?.XResolution);

		SampleRun page = await Samples.RunAsync(context, Samples.Cli, ["scan", id, folder, "--source", "glass"], environment);
		context.CheckEqual("'scan' to a folder exits with 0", 0, page.ExitCode);
		context.CheckEqual("with the page as a JPEG", "page-1.jpg", string.Join(", ", Directory.GetFiles(folder).Select(Path.GetFileName)));

		fake.Behaviour.SheetsInFeeder = 5;
		fake.Behaviour.JamsAfterPages = 3;
		SampleRun jam = await Samples.RunAsync(context, Samples.Cli, ["scan", id, pdf, "--resolution", "75"], environment);
		context.CheckEqual("a jam exits with 1", CliScenarios.PrintFailed, jam.ExitCode);
		context.CheckEqual("and keeps the pages before it", 3, CliScenarios.CountPages(pdf));
		context.CheckEqual("leaving nothing unfinished behind", 0, Directory.GetFiles(Path.GetDirectoryName(pdf)!, "*.part").Length);

		SampleRun resolution = await Samples.RunAsync(context, Samples.Cli, ["scan", id, pdf, "--resolution", "fine"], environment);
		context.CheckEqual("a resolution that isn't one exits with 64", CliScenarios.InvalidArguments, resolution.ExitCode);

		SampleRun address = await Samples.RunAsync(context, Samples.Cli, ["scanners"], new Dictionary<string, string?> { ["LATIPRIMERE_SCANNERS"] = "upstairs" });
		context.CheckEqual("an address that isn't one exits with 64", CliScenarios.InvalidArguments, address.ExitCode);

		await FakeScanners.SaveRequestsAsync(context, fake);
		await CliScenarios.ScanSecurelyAsync(context);
	}

	/// <summary>
	/// Scans from a scanner over HTTPS, before and after its certificate is trusted.
	/// </summary>
	/// <param name="context">The scenario.</param>
	/// <returns>A task that completes when both are checked.</returns>
	private static async Task ScanSecurelyAsync(ScenarioContext context)
	{
		await using FakeScanner fake = await FakeScanners.StartAsync(context, new FakeScannerOptions { UseTls = true, Profile = FakeScannerProfile.GlassOnly });
		string[] scan = ["scan", "escl:" + fake.ScannerUri.AbsoluteUri, context.GetEvidencePath("secure.pdf"), "--resolution", "75"];
		Dictionary<string, string?> environment = new Dictionary<string, string?> { ["LATIPRIMERE_SCANNERS"] = fake.ScannerUri.AbsoluteUri };

		SampleRun refused = await Samples.RunAsync(context, Samples.Cli, scan, environment);
		context.CheckEqual("an untrusted certificate exits with 1", CliScenarios.PrintFailed, refused.ExitCode);
		context.Check("and says how to trust it", refused.Output.Contains("LATIPRIMERE_SCANNER_FINGERPRINTS=" + fake.CertificateFingerprint, StringComparison.Ordinal), refused.Output);

		environment["LATIPRIMERE_SCANNER_FINGERPRINTS"] = fake.CertificateFingerprint;
		SampleRun trusted = await Samples.RunAsync(context, Samples.Cli, scan, environment);
		context.CheckEqual("with it listed, 'scan' exits with 0", 0, trusted.ExitCode);
	}

	/// <summary>
	/// Counts a PDF's pages.
	/// </summary>
	/// <param name="path">The PDF.</param>
	/// <returns>How many it has.</returns>
	private static int CountPages(string path)
	{
		using FileStream content = File.OpenRead(path);
		using IRasterDocument document = new PdfiumRasterizer().Open(content);

		return document.PageCount;
	}

	private static async Task OutboxAsync(ScenarioContext context)
	{
		// A printer that was there a moment ago, so its port is known to be free now: it is off
		Uri printerUri;

		await using (FakePrinter earlier = await FakePrinters.StartAsync(context))
		{
			printerUri = earlier.PrinterUri;
		}

		string printerId = TestPrinters.GetIppPrinterId(printerUri);
		string document = Samples.GetDocumentPath(TestDocuments.ThreePages);

		Dictionary<string, string?> environment = new Dictionary<string, string?>
		{
			["LATIPRIMERE_IPP_PRINTERS"] = printerUri.AbsoluteUri,
			["LATIPRIMERE_OUTBOX"] = Path.Combine(context.EvidenceDirectory, "outbox"),
		};

		string[] print = ["outbox", "print", printerId, document];
		await using RunningSample queued = Samples.Start(context, Samples.Cli, print, environment);
		bool waits = await queued.WaitForOutputAsync("attempt 1, next at", TimeSpan.FromSeconds(30), context.CancellationToken);
		context.Require("'outbox print' queues the job and waits after the first attempt", waits, queued.Output);
		string jobId = System.Text.RegularExpressions.Regex.Match(queued.Output, @"Queued job (\S+) for").Groups[1].Value;
		context.Note("Job " + jobId);

		SampleRun inUse = await Samples.RunAsync(context, Samples.Cli, ["outbox", "list"], environment);
		context.CheckEqual("a second outbox on the folder exits with 1", CliScenarios.PrintFailed, inUse.ExitCode);
		context.Check("and says it is in use", inUse.Output.Contains("in use", StringComparison.Ordinal), inUse.Output);

		// The printer comes back on its address; the next attempt is 24 to 30 seconds after the first
		await using FakePrinter printer = await FakePrinters.StartAsync(context, new FakePrinterOptions { Port = printerUri.Port });
		SampleRun sent = await queued.WaitForExitAsync(TimeSpan.FromSeconds(60), context.CancellationToken);
		await Samples.SaveOutputAsync(context, Samples.Cli, print, sent);
		await FakePrinters.SaveRequestsAsync(context, printer);

		context.CheckEqual("'outbox print' exits with 0 once the job is sent", 0, sent.ExitCode);
		context.Check("and says it was sent", sent.Output.Contains($"{jobId}  Sent", StringComparison.Ordinal), sent.Output);

		IReadOnlyList<RecordedRequest> jobs = printer.GetRequests(IppOperation.PrintJob);
		byte[] pdf = await File.ReadAllBytesAsync(document, context.CancellationToken);
		context.CheckEqual("the printer gets the job once", 1, jobs.Count);
		context.Check("whole", jobs.Count == 1 && jobs[0].Document.AsSpan().SequenceEqual(pdf));

		SampleRun list = await Samples.RunAsync(context, Samples.Cli, ["outbox", "list"], environment);
		context.CheckEqual("'outbox list' exits with 0", 0, list.ExitCode);
		context.Check("and shows the job sent", list.Output.Contains($"{jobId}  Sent", StringComparison.Ordinal), list.Output);

		SampleRun cancel = await Samples.RunAsync(context, Samples.Cli, ["outbox", "cancel", jobId], environment);
		context.CheckEqual("'outbox cancel' of a sent job exits with 3", CliScenarios.NotChanged, cancel.ExitCode);

		SampleRun run = await Samples.RunAsync(context, Samples.Cli, ["outbox", "run"], environment);
		context.CheckEqual("'outbox run' exits with 0", 0, run.ExitCode);
		context.Check("with nothing to send", run.Output.Contains("Nothing to send", StringComparison.Ordinal), run.Output);

		SampleRun paper = await Samples.RunAsync(context, Samples.Cli, ["outbox", "print", printerId, document, "--paper", "iso_a4_210x297mm"], environment);
		context.CheckEqual("'outbox print --paper' exits with 64", CliScenarios.InvalidArguments, paper.ExitCode);
		context.CheckEqual("and nothing more is printed", 1, printer.GetRequests(IppOperation.PrintJob).Count);
	}

	/// <summary>
	/// Runs <see cref="OfficeAndLabelSettings"/>.
	/// </summary>
	/// <param name="context">The scenario's context.</param>
	/// <returns>A task that completes when the scenario has run.</returns>
	private static async Task OfficeAndLabelSettingsAsync(ScenarioContext context)
	{
		// ippeveprinter's capture lists none of these but job-sheets none and auto optimisation, so they are added, as
		// an office printer and LPrint list them (OL-1)
		FakePrinterProfile profile = (await FakePrinterProfile.LoadIppeveprinterAsync(context.CancellationToken))
			.Set("job-account-id-supported", true)
			.Set("job-password-supported", Tag.Integer, 8)
			.Set("job-sheets-supported", Tag.Keyword, "none", "job-start-sheet")
			.Set("print-content-optimize-supported", Tag.Keyword, "auto", "text")
			.Set("print-darkness-supported", Tag.Integer, 60)
			.SetRange("print-speed-supported", 2540, 30480)
			.Set("media-tracking-supported", Tag.Keyword, "continuous", "gap", "mark");

		await using FakePrinter fake = await FakePrinters.StartAsync(context, new FakePrinterOptions { Profile = profile });
		string printerId = FakePrinters.GetPrinterId(fake);
		string document = Samples.GetDocumentPath(TestDocuments.ThreePages);
		Dictionary<string, string?> environment = new Dictionary<string, string?> { ["LATIPRIMERE_IPP_PRINTERS"] = fake.PrinterUri.AbsoluteUri };

		SampleRun capabilities = await Samples.RunAsync(context, Samples.Cli, ["caps", printerId], environment);
		context.CheckEqual("'caps' exits with 0", 0, capabilities.ExitCode);
		context.Check("'caps' lists the account and banner pages", capabilities.Output.Contains("Account:", StringComparison.Ordinal) && capabilities.Output.Contains("Start", StringComparison.Ordinal), capabilities.Output);
		context.Check("'caps' lists the darkness steps and label tracking", capabilities.Output.Contains("60 steps", StringComparison.Ordinal) && capabilities.Output.Contains("Gap", StringComparison.Ordinal), capabilities.Output);

		string[] print =
		[
			"print", printerId, document, "--account", "sales", "--banner-pages", "start", "--optimize-for", "text",
			"--darkness", "-20", "--print-speed", "101.6", "--media-tracking", "gap"
		];

		SampleRun printed = await Samples.RunAsync(context, Samples.Cli, print, environment);
		context.CheckEqual("'print' exits with 0", 0, printed.ExitCode);

		RecordedRequest? job = fake.GetRequests(IppOperation.PrintJob).LastOrDefault(request => request.StatusCode == IppStatusCode.SuccessfulOk);
		context.CheckEqual("the printer gets the account", "sales", job?.Find("job-account-id")?.Value);
		context.CheckEqual("and the start banner", "job-start-sheet", job?.Find("job-sheets")?.Value);
		context.CheckEqual("and text optimisation", "text", job?.Find("print-content-optimize")?.Value);
		context.CheckEqual("and the darkness", "-20", job?.Find("print-darkness")?.Value);
		context.CheckEqual("and four inches a second, in hundredths of a millimetre", "10160", job?.Find("print-speed")?.Value);
		string mediaCol = job?.Find("media-col")?.Value ?? string.Empty;
		context.Check("and gap tracking inside media-col", mediaCol.Contains("media-tracking=gap", StringComparison.Ordinal), mediaCol);

		// Over plain IPP the PIN would cross the network as it is, so it isn't sent; and it is never shown
		const string pin = "4711";
		Dictionary<string, string?> withPin = new Dictionary<string, string?>(environment) { ["LATIPRIMERE_RELEASE_PIN"] = pin };
		int jobsBefore = fake.GetRequests(IppOperation.PrintJob).Count;
		SampleRun refused = await Samples.RunAsync(context, Samples.Cli, ["print", printerId, document], withPin);
		context.CheckEqual("a PIN over plain IPP exits with 1", CliScenarios.PrintFailed, refused.ExitCode);
		context.Check("and says it isn't sent in the clear", refused.Output.Contains("ReleasePin", StringComparison.Ordinal), refused.Output);
		context.Check("without showing the PIN", !refused.Output.Contains(pin, StringComparison.Ordinal), refused.Output);
		context.CheckEqual("and nothing is printed", jobsBefore, fake.GetRequests(IppOperation.PrintJob).Count);

		SampleRun invalid = await Samples.RunAsync(context, Samples.Cli, ["print", printerId, document, "--darkness", "150"], environment);
		context.CheckEqual("a darkness outside -100 to 100 exits with 64", CliScenarios.InvalidArguments, invalid.ExitCode);
	}

	/// <summary>
	/// Runs <see cref="PrintTemplate"/>.
	/// </summary>
	/// <param name="context">The scenario's context.</param>
	/// <returns>A task that completes when the scenario has run.</returns>
	private static async Task PrintTemplateAsync(ScenarioContext context)
	{
		await using FakePrinter fake = await FakePrinters.StartAsync(context);
		string printerId = FakePrinters.GetPrinterId(fake);
		Dictionary<string, string?> environment = new Dictionary<string, string?> { ["LATIPRIMERE_IPP_PRINTERS"] = fake.PrinterUri.AbsoluteUri };
		string folder = context.GetEvidencePath("cli-print-template");
		Directory.CreateDirectory(folder);
		string template = Path.Combine(folder, "packing-slip.lpdt");
		string json = Path.Combine(HarnessEnvironment.FindRepositoryRoot()!, "samples", "Latiprimere.Examples", "order.json");

		// The Examples save the template, and the slip built in code to compare with
		await Samples.RunAsync(context, Samples.Examples, ["save-template", template]);
		await Samples.RunAsync(context, Samples.Examples, ["documents", folder]);

		SampleRun printed = await Samples.RunAsync(context, Samples.Cli, ["print-template", printerId, template, json], environment);
		context.CheckEqual("'print-template' exits with 0", 0, printed.ExitCode);
		context.Check("it says it filled one page", printed.Output.Contains("Filled packing-slip.lpdt: 1 page(s).", StringComparison.Ordinal), printed.Output);
		context.Check("and reports Completed", printed.Output.Contains("Completed", StringComparison.Ordinal));

		RecordedRequest? job = fake.GetRequests(IppOperation.PrintJob).FirstOrDefault(request => request.StatusCode == IppStatusCode.SuccessfulOk);
		byte[] inCode = File.ReadAllBytes(Path.Combine(folder, "packing-slip.pdf"));
		context.CheckEqual("the printer gets the template's A4", "iso_a4_210x297mm", job?.Find("media")?.Value);
		context.Check("and the PDF the Examples build in code", job is not null && job.Document.AsSpan().SequenceEqual(inCode), $"{job?.Document.Length} bytes received, {inCode.Length} built");

		// On a roll, the paper is as long as the filled template, not as long as the roll may be
		DocumentTemplate receipt = DocumentTemplate.Create(PageSettings.ForRoll(Length.FromMillimeters(80)), document => document.Content(content => content.Text(Placeholder.For("Number"))));
		string receiptPath = Path.Combine(folder, "receipt.lpdt");

		using (FileStream file = File.Create(receiptPath))
		{
			receipt.Save(file);
		}

		SampleRun rolled = await Samples.RunAsync(context, Samples.Cli, ["print-template", printerId, receiptPath, json], environment);
		context.CheckEqual("a template on a roll exits with 0", 0, rolled.ExitCode);

		string paper = fake.GetRequests(IppOperation.PrintJob).LastOrDefault(request => request.StatusCode == IppStatusCode.SuccessfulOk)?.Find("media-col")?.Value ?? string.Empty;
		int length = (int)Math.Round(receipt.Build(DocumentModel.FromDictionary(new Dictionary<string, object?> { ["Number"] = "SO-4711" })).GetPaper().HeightMillimeters * 100);
		context.Check("and the printer gets paper as long as what is on it", paper.Contains("x-dimension=8000", StringComparison.Ordinal) && paper.Contains($"y-dimension={length}", StringComparison.Ordinal) && length < 3000, paper);

		string tightPath = Path.Combine(folder, "tight.lpdt");

		using (FileStream file = File.Create(tightPath))
		{
			DocumentTemplate.Create(PageSettings.For(MediaSize.Custom(80, 21)), document => document.Content(content => content.Text(Placeholder.For("Number")))).Save(file);
		}

		SampleRun tight = await Samples.RunAsync(context, Samples.Cli, ["print-template", printerId, tightPath, json], environment);
		context.CheckEqual("a template that fits on no page exits with 64", 64, tight.ExitCode);
		context.Check("and says what doesn't fit", tight.Output.Contains("tight.lpdt can't be laid out", StringComparison.Ordinal), tight.Output);

		string empty = Path.Combine(folder, "empty.json");
		await File.WriteAllTextAsync(empty, "{}", context.CancellationToken);
		SampleRun refused = await Samples.RunAsync(context, Samples.Cli, ["print-template", printerId, template, empty], environment);
		context.CheckEqual("data without the template's names exits with 64", 64, refused.ExitCode);
		context.Check("and says which path is missing", refused.Output.Contains("Number", StringComparison.Ordinal), refused.Output);
	}

	/// <summary>
	/// Runs <see cref="AgainstFakePrinter"/>.
	/// </summary>
	/// <param name="context">The scenario's context.</param>
	/// <returns>A task that completes when the scenario has run.</returns>
	private static async Task AgainstFakePrinterAsync(ScenarioContext context)
	{
		await using FakePrinter fake = await FakePrinters.StartAsync(context);
		string printerId = FakePrinters.GetPrinterId(fake);
		string document = Samples.GetDocumentPath(TestDocuments.ThreePages);

		// The CLI looks up the printers this variable lists, besides those it discovers
		Dictionary<string, string?> environment = new Dictionary<string, string?> { ["LATIPRIMERE_IPP_PRINTERS"] = fake.PrinterUri.AbsoluteUri };

		SampleRun list = await Samples.RunAsync(context, Samples.Cli, ["list"], environment);
		context.CheckEqual("'list' exits with 0", 0, list.ExitCode);
		context.Check("'list' shows the IPP printer", list.Output.Contains(printerId, StringComparison.Ordinal));
		context.Check("'list' names its print system", list.Output.Contains(", IPP)", StringComparison.Ordinal));

		SampleRun capabilities = await Samples.RunAsync(context, Samples.Cli, ["caps", printerId], environment);
		context.CheckEqual("'caps' exits with 0", 0, capabilities.ExitCode);
		context.Check("'caps' shows the manual tray", capabilities.Output.Contains("(manual)", StringComparison.Ordinal));
		context.Check("'caps' shows the print qualities", capabilities.Output.Contains("Quality:", StringComparison.Ordinal) && capabilities.Output.Contains("High", StringComparison.Ordinal));
		context.Check("'caps' shows the resolutions and pages per sheet", capabilities.Output.Contains("Resolutions (dpi):", StringComparison.Ordinal) && capabilities.Output.Contains("Pages per sheet:", StringComparison.Ordinal), capabilities.Output);

		string[] print = ["print", printerId, document, "--paper", "iso_a4_210x297mm", "--tray", "manual", "--color", "mono", "--pages", "2-3", "--option", "ipp:print-quality=5"];
		SampleRun printed = await Samples.RunAsync(context, Samples.Cli, print, environment);
		context.CheckEqual("'print' exits with 0", 0, printed.ExitCode);
		context.Check("'print' reports Completed", printed.Output.Contains("Completed", StringComparison.Ordinal));

		RecordedRequest? job = fake.GetRequests(IppOperation.PrintJob).FirstOrDefault(request => request.StatusCode == IppStatusCode.SuccessfulOk);
		string mediaCol = job?.Find("media-col")?.Value ?? string.Empty;
		context.Check("the printer gets A4 from the manual tray", mediaCol.Contains("media-source=manual", StringComparison.Ordinal) && mediaCol.Contains("x-dimension=21000", StringComparison.Ordinal), mediaCol);
		context.CheckEqual("the printer gets monochrome", "monochrome", job?.Find("print-color-mode")?.Value);
		context.CheckEqual("the printer gets print-quality 5", "5", job?.Find("print-quality")?.Value);
		context.CheckEqual("the printer gets pages 2 to 3", "2-3", job?.Find("page-ranges")?.Value);

		SampleRun draft = await Samples.RunAsync(context, Samples.Cli, ["print", printerId, document, "--quality", "draft"], environment);
		RecordedRequest? draftJob = fake.GetRequests(IppOperation.PrintJob).LastOrDefault(request => request.StatusCode == IppStatusCode.SuccessfulOk);
		context.CheckEqual("'print --quality draft' exits with 0", 0, draft.ExitCode);
		context.CheckEqual("the printer gets print-quality 3", "3", draftJob?.Find("print-quality")?.Value);

		// A preview writes the pages the job would print, and sends the printer nothing
		int jobsBefore = fake.GetRequests(IppOperation.PrintJob).Count;
		string folder = context.GetEvidencePath("cli-preview");
		SampleRun previewed = await Samples.RunAsync(context, Samples.Cli, ["preview", printerId, document, folder, "--pages", "2-3", "--landscape"], environment);
		context.CheckEqual("'preview' exits with 0", 0, previewed.ExitCode);
		context.Check("'preview' uses the printer's default paper", previewed.Output.Contains("Preview on na_letter_8.5x11in, 3 page(s)", StringComparison.Ordinal), previewed.Output);
		context.Check("and writes the PNGs of pages 2 and 3 only", File.Exists(Path.Combine(folder, "page-2.png")) && File.Exists(Path.Combine(folder, "page-3.png")) && !File.Exists(Path.Combine(folder, "page-1.png")));
		context.Check("at 150 dpi, upright on landscape Letter", previewed.Output.Contains("Page 2: 1650 by 1275 pixels", StringComparison.Ordinal), previewed.Output);
		context.CheckEqual("the printer gets no job from a preview", jobsBefore, fake.GetRequests(IppOperation.PrintJob).Count);

		// A job sent held is released once; a second release has nothing to release, which a script can tell
		SampleRun held = await Samples.RunAsync(context, Samples.Cli, ["print", printerId, document, "--hold"], environment);
		string heldJobId = System.Text.RegularExpressions.Regex.Match(held.Output, @"Job (\S+) is held\.").Groups[1].Value;
		context.CheckEqual("'print --hold' exits with 0", 0, held.ExitCode);
		context.Check("and says how to release the job", held.Output.Contains($"release \"{printerId}\"", StringComparison.Ordinal), held.Output);
		SampleRun released = await Samples.RunAsync(context, Samples.Cli, ["release", printerId, heldJobId], environment);
		context.CheckEqual("'release' exits with 0", 0, released.ExitCode);
		SampleRun releasedAgain = await Samples.RunAsync(context, Samples.Cli, ["release", printerId, heldJobId], environment);
		context.CheckEqual("releasing it again exits with 3", CliScenarios.NotChanged, releasedAgain.ExitCode);

		SampleRun raw = await Samples.RunAsync(context, Samples.Cli, ["preview", printerId, document, folder, "--raw"], environment);
		context.CheckEqual("a raw preview exits with 64", CliScenarios.InvalidArguments, raw.ExitCode);

		SampleRun badPages = await Samples.RunAsync(context, Samples.Cli, ["print", printerId, document, "--pages", "3-2"], environment);
		context.CheckEqual("pages out of order exit with 64", CliScenarios.InvalidArguments, badPages.ExitCode);

		SampleRun refused = await Samples.RunAsync(context, Samples.Cli, ["print", printerId, document, "--option", "ipp:print-quality=99"], environment);
		await FakePrinters.SaveRequestsAsync(context, fake);
		context.CheckEqual("a value the printer refuses exits with 1", CliScenarios.PrintFailed, refused.ExitCode);
		context.Check("and shows the printer's status", refused.Output.Contains("0x040B", StringComparison.Ordinal));

		// A mistyped address in the variable is reported, not a crash
		Dictionary<string, string?> badAddress = new Dictionary<string, string?> { ["LATIPRIMERE_IPP_PRINTERS"] = "192.168.1.20/ipp/print" };
		SampleRun invalid = await Samples.RunAsync(context, Samples.Cli, ["list"], badAddress);
		context.CheckEqual("an address that isn't an ipp:// URI exits with 64", CliScenarios.InvalidArguments, invalid.ExitCode);
		context.Check("and says which value is wrong", invalid.Output.Contains("'192.168.1.20/ipp/print'", StringComparison.Ordinal));
	}

	/// <summary>
	/// Runs <see cref="AgainstSecurePrinter"/>.
	/// </summary>
	/// <param name="context">The scenario's context.</param>
	/// <returns>A task that completes when the scenario has run.</returns>
	private static async Task AgainstSecurePrinterAsync(ScenarioContext context)
	{
		await using FakePrinter fake = await FakePrinters.StartAsync(context, new FakePrinterOptions { UseTls = true });
		string printerId = FakePrinters.GetPrinterId(fake);
		string fingerprint = fake.CertificateFingerprint!;
		string document = Samples.GetDocumentPath(TestDocuments.ThreePages);
		context.CheckEqual("the printer's URI is ipps", "ipps", fake.PrinterUri.Scheme);

		Dictionary<string, string?> untrusted = new Dictionary<string, string?> { ["LATIPRIMERE_IPP_PRINTERS"] = fake.PrinterUri.AbsoluteUri };
		SampleRun refused = await Samples.RunAsync(context, Samples.Cli, ["print", printerId, document], untrusted);
		context.CheckEqual("an untrusted certificate exits with 1", CliScenarios.PrintFailed, refused.ExitCode);
		context.Check("and says to list its fingerprint in LATIPRIMERE_IPP_FINGERPRINTS", refused.Output.Contains("LATIPRIMERE_IPP_FINGERPRINTS=" + fingerprint, StringComparison.Ordinal), refused.Output);

		Dictionary<string, string?> trusted = new Dictionary<string, string?>
		{
			["LATIPRIMERE_IPP_PRINTERS"]     = fake.PrinterUri.AbsoluteUri,
			["LATIPRIMERE_IPP_FINGERPRINTS"] = fingerprint
		};

		SampleRun printed = await Samples.RunAsync(context, Samples.Cli, ["print", printerId, document], trusted);
		await FakePrinters.SaveRequestsAsync(context, fake);
		context.CheckEqual("with it listed, 'print' exits with 0", 0, printed.ExitCode);
		context.Check("and reports Completed", printed.Output.Contains("Completed", StringComparison.Ordinal));
		context.Check("with the job's reasons", printed.Output.Contains("[job-completed-successfully]", StringComparison.Ordinal), printed.Output);
		context.CheckEqual("the printer got the job once", 1, fake.GetRequests(IppOperation.PrintJob).Count);

		Dictionary<string, string?> malformed = new Dictionary<string, string?>
		{
			["LATIPRIMERE_IPP_PRINTERS"]     = fake.PrinterUri.AbsoluteUri,
			["LATIPRIMERE_IPP_FINGERPRINTS"] = "3A:7F"
		};

		SampleRun invalid = await Samples.RunAsync(context, Samples.Cli, ["list"], malformed);
		context.CheckEqual("a fingerprint that isn't one exits with 64", CliScenarios.InvalidArguments, invalid.ExitCode);
		context.Check("and says which value is wrong", invalid.Output.Contains("'3A:7F'", StringComparison.Ordinal), invalid.Output);
	}

	/// <summary>
	/// Runs <see cref="CupsServerThumbprint"/>.
	/// </summary>
	/// <param name="context">The scenario's context.</param>
	/// <returns>A task that completes when the scenario has run.</returns>
	private static async Task CupsServerThumbprintAsync(ScenarioContext context)
	{
		// Read the certificate here, so the CLI's thumbprint is checked against one it didn't give
		string thumbprint = await CliScenarios.ReadServerThumbprintAsync(context.Targets.CupsServer!, context.CancellationToken); // Needed, so set
		context.Note($"The server presents a certificate with thumbprint {thumbprint}.");

		// The CLI uses the process's own ticket, and makes its token before the TLS handshake, so without one it
		// never reaches the certificate. The ticket goes in a cache of the scenario's own
		Directory.CreateDirectory(context.EvidenceDirectory);
		string cache = Path.Combine(context.EvidenceDirectory, "krb5cc");
		await CliScenarios.GetTicketAsync(context, cache);

		// The server is reached by IP address, so its principal is named
		Dictionary<string, string?> untrusted = new Dictionary<string, string?>
		{
			["KRB5CCNAME"]                    = "FILE:" + cache,
			["LATIPRIMERE_KERBEROS"]          = "HTTP/cups.latiprimere.test",
			["LATIPRIMERE_CUPS_FINGERPRINTS"] = null
		};

		SampleRun refused = await Samples.RunAsync(context, Samples.Cli, ["status", "cups:Kerberos"], untrusted);
		context.CheckEqual("an untrusted certificate exits with 1", CliScenarios.PrintFailed, refused.ExitCode);
		context.Check("and says to list its thumbprint in LATIPRIMERE_CUPS_FINGERPRINTS", refused.Output.Contains("LATIPRIMERE_CUPS_FINGERPRINTS=" + thumbprint, StringComparison.Ordinal), refused.Output);

		// Written as openssl shows it, but in lower case
		string withColons = string.Join(':', Enumerable.Range(0, thumbprint.Length / 2).Select(index => thumbprint.Substring(index * 2, 2))).ToLowerInvariant();
		Dictionary<string, string?> trusted = new Dictionary<string, string?>(untrusted) { ["LATIPRIMERE_CUPS_FINGERPRINTS"] = withColons };

		SampleRun listed = await Samples.RunAsync(context, Samples.Cli, ["status", "cups:Kerberos"], trusted);
		context.CheckEqual("with it listed, 'status' exits with 0", 0, listed.ExitCode);
		context.Check("and shows the queue", listed.Output.Contains("cups:Kerberos", StringComparison.Ordinal), listed.Output);

		Dictionary<string, string?> malformed = new Dictionary<string, string?>(untrusted) { ["LATIPRIMERE_CUPS_FINGERPRINTS"] = "3A:7F" };
		SampleRun invalid = await Samples.RunAsync(context, Samples.Cli, ["list"], malformed);
		context.CheckEqual("a thumbprint that isn't one exits with 64", CliScenarios.InvalidArguments, invalid.ExitCode);
		context.Check("and says which value is wrong", invalid.Output.Contains("'3A:7F'", StringComparison.Ordinal), invalid.Output);
	}

	/// <summary>
	/// Gets a ticket for the test realm's user into a cache file with <c>kinit</c>, or skips the scenario where it
	/// isn't installed.
	/// </summary>
	/// <param name="context">The scenario's context.</param>
	/// <param name="cache">The cache file.</param>
	/// <returns>A task that completes when the ticket is in the cache.</returns>
	private static async Task GetTicketAsync(ScenarioContext context, string cache)
	{
		ProcessStartInfo startInfo = new ProcessStartInfo("kinit", ["latiprimere@" + context.Targets.KerberosRealm])
		{
			RedirectStandardInput  = true,
			RedirectStandardOutput = true,
			RedirectStandardError  = true,
			UseShellExecute        = false
		};

		startInfo.Environment["KRB5CCNAME"] = "FILE:" + cache;

		Process? kinit;

		try
		{
			kinit = Process.Start(startInfo);
		}
		catch (Win32Exception)
		{
			kinit = null;
		}

		if (kinit is null)
		{
			context.Skip("kinit isn't installed: install krb5-user on Debian and Ubuntu, or krb5-workstation on Fedora");
		}

		using (kinit)
		{
			await kinit.StandardInput.WriteLineAsync("test-password");
			kinit.StandardInput.Close();
			string errors = await kinit.StandardError.ReadToEndAsync(context.CancellationToken);
			await kinit.WaitForExitAsync(context.CancellationToken);
			context.Require("kinit gets a ticket", kinit.ExitCode == 0, errors);
		}
	}

	/// <summary>
	/// Reads the SHA-256 thumbprint of the certificate a server presents over TLS, trusting it only to read it.
	/// </summary>
	/// <param name="server">The server, as <c>host:port</c>.</param>
	/// <param name="cancellationToken">Stops the read.</param>
	/// <returns>The thumbprint, as 64 upper-case hexadecimal digits.</returns>
	private static async Task<string> ReadServerThumbprintAsync(string server, CancellationToken cancellationToken)
	{
		int colon = server.LastIndexOf(':');
		string host = colon > 0 ? server[..colon] : server;
		int port = colon > 0 ? int.Parse(server[(colon + 1)..], System.Globalization.CultureInfo.InvariantCulture) : 631;
		string? thumbprint = null;

		using TcpClient client = new TcpClient();
		await client.ConnectAsync(host, port, cancellationToken);

		await using SslStream stream = new SslStream
		(
			client.GetStream(),
			leaveInnerStreamOpen: false,
			(_, certificate, _, _) =>
			{
				// Accepted only to read it: nothing is sent over the connection
				thumbprint = certificate?.GetCertHashString(HashAlgorithmName.SHA256);

				return thumbprint is not null;
			}
		);

		await stream.AuthenticateAsClientAsync(new SslClientAuthenticationOptions { TargetHost = host }, cancellationToken);

		return thumbprint ?? throw new InvalidOperationException($"{server} presented no certificate.");
	}
}
