using System.Net;
using System.Net.Http.Headers;
using System.Text;
using Latiprimere.CloudPrinting.Proxy;
using Latiprimere.CloudPrinting.Server;
using Latiprimere.EndToEnd.Support;
using Latiprimere.FakeIppPrinter;
using Latiprimere.Testing.Fixtures;
using SharpIpp.Protocol.Models;

namespace Latiprimere.EndToEnd.Scenarios;

/// <summary>
/// Cloud printing: <c>Latiprimere.CloudPrinting.Server</c> in an application over HTTPS, and
/// <c>Latiprimere.CloudPrinting.Proxy</c> in an office with the scripted IPP printer, so on every runner (ADR 0094).
/// </summary>
public static class CloudPrintingScenarios
{
	/// <summary>
	/// An application prints to an office's printer it can't reach.
	/// </summary>
	public static readonly Scenario PrintToOffice = new Scenario
	{
		Id = "cloud.print-to-office",
		Area = ScenarioArea.Cloud,
		Title = "An application prints two copies on an office's printer through the cloud: the printer gets the document once, byte for byte, the application follows the job to Completed, and neither end keeps the document",
		Needs = TargetNeeds.None,
		RunAsync = CloudPrintingScenarios.PrintToOfficeAsync
	};

	/// <summary>
	/// A job waits in the cloud while the office end is off.
	/// </summary>
	public static readonly Scenario OfficeAway = new Scenario
	{
		Id = "cloud.office-away",
		Area = ScenarioArea.Cloud,
		Title = "A job printed while the office end is off waits in the cloud, one cancelled meanwhile isn't printed, and the other is printed once when the office is back",
		Needs = TargetNeeds.None,
		RunAsync = CloudPrintingScenarios.OfficeAwayAsync
	};

	/// <summary>
	/// A separate program prints to the cloud's printers over IPPS.
	/// </summary>
	public static readonly Scenario PrintServiceOverIpp = new Scenario
	{
		Id = "cloud.print-service-over-ipp",
		Area = ScenarioArea.Cloud,
		Title = "A separate print service prints on an office's printer over IPPS with its own name and secret; a wrong secret is refused, and a printer it may not use doesn't exist for it",
		Needs = TargetNeeds.None,
		RunAsync = CloudPrintingScenarios.PrintServiceOverIppAsync
	};

	/// <summary>
	/// The two samples, run as programs.
	/// </summary>
	public static readonly Scenario Samples = new Scenario
	{
		Id = "samples.cloud-printing",
		Area = ScenarioArea.Samples,
		Title = "The cloud-printing samples, a web app and an office service, make a secret and a hash, connect with them, and print a PDF posted to the web app on the office's printer",
		Needs = TargetNeeds.None,
		RunAsync = CloudPrintingScenarios.SamplesAsync
	};

	private static readonly TimeSpan StartTimeout = TimeSpan.FromSeconds(60); // How long a sample may take to be ready

	/// <summary>
	/// Runs <see cref="PrintToOffice"/>.
	/// </summary>
	/// <param name="context">The scenario's context.</param>
	/// <returns>A task that completes when the scenario has run.</returns>
	private static async Task PrintToOfficeAsync(ScenarioContext context)
	{
		await using FakePrinter fake = await FakePrinters.StartAsync(context);
		await using CatalogFixture office = FakePrinters.CreateCatalog(fake.PrinterUri);
		await using CloudEnd cloud = await CloudEnd.StartAsync(context);
		await using CloudPrintProxy proxy = await cloud.ShareAsync(context, office.Catalog, (CloudEnd.PrinterName, FakePrinters.GetPrinterId(fake)));

		IPrinter printer = await cloud.Catalog.GetPrinterAsync(CloudPrintServer.GetPrinterId(CloudEnd.OfficeId, CloudEnd.PrinterName), context.CancellationToken);
		PrinterCapabilities capabilities = await printer.GetCapabilitiesAsync(context.CancellationToken);
		context.Check("the application sees that the office's printer has A4", capabilities.MediaSizes?.Contains(MediaSize.A4) == true);

		byte[] pdf = await CloudPrintingScenarios.ReadDocumentAsync(context);
		IPrintJob job = await CloudPrintingScenarios.SubmitAsync(printer, pdf, new PrintOptions { JobName = "Cloud scenario", Copies = 2, MediaSize = MediaSize.A4 }, context);
		IReadOnlyList<PrintJobStatus> followed = await JobFollower.FollowAsync(context, job);
		await FakePrinters.SaveRequestsAsync(context, fake);

		context.CheckEqual("the application follows the job to its end", PrintJobState.Completed, followed[^1].State);
		CloudPrintingScenarios.CheckPrintedOnce(context, fake, pdf);
		context.CheckEqual("with two copies", "2", fake.GetRequests(IppOperation.PrintJob) is [RecordedRequest printed, ..] ? printed.Find("copies")?.Value : null);
		await CloudPrintingScenarios.CheckNothingKeptAsync(context, cloud);
	}

	/// <summary>
	/// Runs <see cref="OfficeAway"/>.
	/// </summary>
	/// <param name="context">The scenario's context.</param>
	/// <returns>A task that completes when the scenario has run.</returns>
	private static async Task OfficeAwayAsync(ScenarioContext context)
	{
		await using FakePrinter fake = await FakePrinters.StartAsync(context);
		await using CatalogFixture office = FakePrinters.CreateCatalog(fake.PrinterUri);
		await using CloudEnd cloud = await CloudEnd.StartAsync(context);

		// Shared once, so the application knows the printer; then the office end is off
		await using (CloudPrintProxy earlier = await cloud.ShareAsync(context, office.Catalog, (CloudEnd.PrinterName, FakePrinters.GetPrinterId(fake))))
		{
			await earlier.StopAsync(context.CancellationToken);
		}

		IPrinter printer = await cloud.Catalog.GetPrinterAsync(CloudPrintServer.GetPrinterId(CloudEnd.OfficeId, CloudEnd.PrinterName), context.CancellationToken);
		byte[] pdf = await CloudPrintingScenarios.ReadDocumentAsync(context);
		IPrintJob waiting = await CloudPrintingScenarios.SubmitAsync(printer, pdf, new PrintOptions { JobName = "Waits" }, context);
		IPrintJob cancelled = await CloudPrintingScenarios.SubmitAsync(printer, pdf, new PrintOptions { JobName = "Cancelled" }, context);
		context.Check("a job can be cancelled while it waits", await cancelled.CancelAsync(context.CancellationToken));

		PrintJobStatus before = await waiting.GetStatusAsync(context.CancellationToken);
		context.CheckEqual("the other waits in the cloud", PrintJobState.Pending, before.State);
		context.CheckEqual("nothing reached the printer", 0, fake.GetRequests(IppOperation.PrintJob).Count);

		await using CloudPrintProxy proxy = await cloud.ShareAsync(context, office.Catalog, (CloudEnd.PrinterName, FakePrinters.GetPrinterId(fake)));
		IReadOnlyList<PrintJobStatus> followed = await JobFollower.FollowAsync(context, waiting);
		await FakePrinters.SaveRequestsAsync(context, fake);

		context.CheckEqual("it is printed once the office is back", PrintJobState.Completed, followed[^1].State);
		context.CheckEqual("the cancelled one stays cancelled", PrintJobState.Canceled, (await cancelled.GetStatusAsync(context.CancellationToken)).State);
		CloudPrintingScenarios.CheckPrintedOnce(context, fake, pdf);
		await CloudPrintingScenarios.CheckNothingKeptAsync(context, cloud);
	}

	/// <summary>
	/// Runs <see cref="PrintServiceOverIpp"/>.
	/// </summary>
	/// <param name="context">The scenario's context.</param>
	/// <returns>A task that completes when the scenario has run.</returns>
	private static async Task PrintServiceOverIppAsync(ScenarioContext context)
	{
		await using FakePrinter fake = await FakePrinters.StartAsync(context);
		await using CatalogFixture office = FakePrinters.CreateCatalog(fake.PrinterUri);
		await using CloudEnd cloud = await CloudEnd.StartAsync(context);

		await using CloudPrintProxy proxy = await cloud.ShareAsync
		(
			context,
			office.Catalog,
			(CloudEnd.PrinterName, FakePrinters.GetPrinterId(fake)),
			("salaries", FakePrinters.GetPrinterId(fake))
		);

		Uri allowed = cloud.GetClientUri(CloudEnd.PrinterName);
		await using CatalogFixture service = CloudPrintingScenarios.CreateClient(cloud, allowed, cloud.ClientSecret);
		IPrinter printer = await service.Catalog.GetPrinterAsync(TestPrinters.GetIppPrinterId(allowed), context.CancellationToken);
		byte[] pdf = await CloudPrintingScenarios.ReadDocumentAsync(context);
		IPrintJob job = await CloudPrintingScenarios.SubmitAsync(printer, pdf, new PrintOptions { JobName = "Print service" }, context);
		IReadOnlyList<PrintJobStatus> followed = await JobFollower.FollowAsync(context, job);
		await FakePrinters.SaveRequestsAsync(context, fake);

		context.CheckEqual("the print service follows its job to its end", PrintJobState.Completed, followed[^1].State);
		CloudPrintingScenarios.CheckPrintedOnce(context, fake, pdf);

		Uri forbidden = cloud.GetClientUri("salaries");
		await using CatalogFixture other = CloudPrintingScenarios.CreateClient(cloud, forbidden, cloud.ClientSecret);
		PrintException? notFound = await CloudPrintingScenarios.TryPrintAsync(other, forbidden, pdf, context);
		context.Check("a printer it may not use can't be printed to", notFound is not null, notFound?.Message);

		await using CatalogFixture wrong = CloudPrintingScenarios.CreateClient(cloud, allowed, "a wrong secret");
		PrintException? refused = await CloudPrintingScenarios.TryPrintAsync(wrong, allowed, pdf, context);
		context.Check("a wrong secret is refused as one", refused is PrintAuthenticationException, refused?.GetType().Name);
		context.CheckEqual("and neither printed anything", 1, fake.GetRequests(IppOperation.PrintJob).Count);
	}

	/// <summary>
	/// Runs <see cref="Samples"/>.
	/// </summary>
	/// <param name="context">The scenario's context.</param>
	/// <returns>A task that completes when the scenario has run.</returns>
	private static async Task SamplesAsync(ScenarioContext context)
	{
		await using FakePrinter fake = await FakePrinters.StartAsync(context);
		(string officeSecret, string officeHash) = await CloudPrintingScenarios.MakeSecretAsync(context);
		(string shopSecret, string shopHash) = await CloudPrintingScenarios.MakeSecretAsync(context);
		Uri address = new Uri($"http://127.0.0.1:{WebServiceScenarios.GetFreePort()}/");
		string folder = context.GetEvidencePath("samples");

		// Unencrypted, as both are on this computer
		string[] webArguments = ["--urls", address.AbsoluteUri.TrimEnd('/')];

		await using RunningSample web = Support.Samples.Start
		(
			context,
			Support.Samples.CloudWeb,
			webArguments,
			new Dictionary<string, string?>
			{
				["CloudPrinting__AllowHttp"]            = "true",
				["CloudPrinting__Directory"]            = Path.Combine(folder, "web"),
				["Offices__amsterdam__SecretHashes__0"] = officeHash,
				["Clients__shop__SecretHashes__0"]      = shopHash,
				["Clients__shop__Printers__0"]          = CloudPrintServer.GetPrinterId(CloudEnd.OfficeId, CloudEnd.PrinterName)
			}
		);

		bool isListening = await web.WaitForOutputAsync("Now listening on", CloudPrintingScenarios.StartTimeout, context.CancellationToken);

		string[] officeArguments = [];

		await using RunningSample office = Support.Samples.Start
		(
			context,
			Support.Samples.CloudOffice,
			officeArguments,
			new Dictionary<string, string?>
			{
				["CloudPrinting__Server"]             = new Uri(address, "ipp/print").AbsoluteUri,
				["CloudPrinting__Secret"]             = officeSecret,
				["CloudPrinting__Directory"]          = Path.Combine(folder, "office"),
				["CloudPrinting__Printers__invoices"] = FakePrinters.GetPrinterId(fake),
				["NetworkPrinters__0"]                = fake.PrinterUri.AbsoluteUri
			}
		);

		try
		{
			context.Require("the web app starts", isListening);
			context.Require("the office connects", await office.WaitForOutputAsync("invoices is connected", CloudPrintingScenarios.StartTimeout, context.CancellationToken));

			byte[] pdf = await CloudPrintingScenarios.ReadDocumentAsync(context);
			using HttpClient client = new HttpClient { BaseAddress = address, Timeout = TimeSpan.FromSeconds(30) };
			context.CheckEqual("the web app refuses a PDF without a sign-in", HttpStatusCode.Unauthorized, await CloudPrintingScenarios.PostAsync(client, "print/amsterdam/invoices", null, pdf, context));
			context.CheckEqual("and one for an office the client may not use", HttpStatusCode.NotFound, await CloudPrintingScenarios.PostAsync(client, "print/utrecht/invoices", shopSecret, pdf, context));
			context.CheckEqual("it takes one for the office's printer (202)", HttpStatusCode.Accepted, await CloudPrintingScenarios.PostAsync(client, "print/amsterdam/invoices", shopSecret, pdf, context));

			context.Check("the office prints it", await office.WaitForOutputAsync("ended as Completed", CloudPrintingScenarios.StartTimeout, context.CancellationToken));
			await FakePrinters.SaveRequestsAsync(context, fake);
			CloudPrintingScenarios.CheckPrintedOnce(context, fake, pdf);
			context.Check("no secret is in either's output", new[] { officeSecret, shopSecret }.All(secret => !web.Output.Contains(secret, StringComparison.Ordinal) && !office.Output.Contains(secret, StringComparison.Ordinal)));
		}
		finally
		{
			await Support.Samples.SaveOutputAsync(context, Support.Samples.CloudWeb, webArguments, new SampleRun(web.HasExited ? -1 : 0, web.Output));
			await Support.Samples.SaveOutputAsync(context, Support.Samples.CloudOffice, officeArguments, new SampleRun(office.HasExited ? -1 : 0, office.Output));
		}
	}

	/// <summary>
	/// Makes a secret with the web sample. Its output isn't kept as evidence, as it is a secret.
	/// </summary>
	/// <param name="context">The scenario.</param>
	/// <returns>The secret and its hash.</returns>
	private static async Task<(string Secret, string Hash)> MakeSecretAsync(ScenarioContext context)
	{
		await using RunningSample sample = Support.Samples.Start(context, Support.Samples.CloudWeb, ["new-secret"]);
		SampleRun run = await sample.WaitForExitAsync(CloudPrintingScenarios.StartTimeout, context.CancellationToken);
		string[] values = run.Output.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Select(line => line[(line.LastIndexOf(' ') + 1)..]).ToArray();
		context.Require("the web app makes a secret and its hash", run.ExitCode == 0 && values.Length == 2);

		return (values[0], values[1]);
	}

	/// <summary>
	/// Posts a PDF to the web sample.
	/// </summary>
	/// <param name="client">The HTTP client.</param>
	/// <param name="path">Where to.</param>
	/// <param name="secret">The client's secret, or <see langword="null"/> to not sign in.</param>
	/// <param name="pdf">The PDF.</param>
	/// <param name="context">The scenario.</param>
	/// <returns>The answer's status.</returns>
	private static async Task<HttpStatusCode> PostAsync(HttpClient client, string path, string? secret, byte[] pdf, ScenarioContext context)
	{
		using HttpRequestMessage request = new HttpRequestMessage(HttpMethod.Post, path) { Content = new ByteArrayContent(pdf) };
		request.Content.Headers.ContentType = new MediaTypeHeaderValue("application/pdf");

		if (secret is not null)
		{
			request.Headers.Authorization = new AuthenticationHeaderValue("Basic", Convert.ToBase64String(Encoding.UTF8.GetBytes($"{CloudEnd.ClientName}:{secret}")));
		}

		using HttpResponseMessage response = await client.SendAsync(request, context.CancellationToken);

		return response.StatusCode;
	}

	/// <summary>
	/// Builds the catalog of a separate print service, which prints over IPPS.
	/// </summary>
	/// <param name="cloud">The cloud end.</param>
	/// <param name="printerUri">The printer's address there.</param>
	/// <param name="secret">The secret to sign in with.</param>
	/// <returns>The catalog fixture, which the caller disposes.</returns>
	private static CatalogFixture CreateClient(CloudEnd cloud, Uri printerUri, string secret)
	{
		return FakePrinters.CreateCatalog
		(
			printerUri,
			options =>
			{
				options.TrustedCertificateFingerprints.Add(cloud.Fingerprint);
				options.Credentials = new NetworkCredential(CloudEnd.ClientName, secret);
			}
		);
	}

	/// <summary>
	/// Tries to print, expecting not to be let in.
	/// </summary>
	/// <param name="service">The print service's catalog.</param>
	/// <param name="printerUri">The printer's address.</param>
	/// <param name="pdf">The PDF.</param>
	/// <param name="context">The scenario.</param>
	/// <returns>Why it failed, or <see langword="null"/> if it printed.</returns>
	private static async Task<PrintException?> TryPrintAsync(CatalogFixture service, Uri printerUri, byte[] pdf, ScenarioContext context)
	{
		try
		{
			IPrinter printer = await service.Catalog.GetPrinterAsync(TestPrinters.GetIppPrinterId(printerUri), context.CancellationToken);
			await CloudPrintingScenarios.SubmitAsync(printer, pdf, new PrintOptions(), context);

			return null;
		}
		catch (PrintException exception)
		{
			context.Note($"{exception.GetType().Name}: {exception.Message}");

			return exception;
		}
	}

	/// <summary>
	/// Reads the document the scenarios print.
	/// </summary>
	/// <param name="context">The scenario.</param>
	/// <returns>The PDF.</returns>
	private static Task<byte[]> ReadDocumentAsync(ScenarioContext context)
	{
		return File.ReadAllBytesAsync(Support.Samples.GetDocumentPath(TestDocuments.ThreePages), context.CancellationToken);
	}

	/// <summary>
	/// Submits a PDF.
	/// </summary>
	/// <param name="printer">The printer.</param>
	/// <param name="pdf">The PDF.</param>
	/// <param name="options">The options.</param>
	/// <param name="context">The scenario.</param>
	/// <returns>The job.</returns>
	private static async Task<IPrintJob> SubmitAsync(IPrinter printer, byte[] pdf, PrintOptions options, ScenarioContext context)
	{
		using MemoryStream document = new MemoryStream(pdf);

		return await printer.SubmitAsync(PrintContent.FromPdf(document), options, context.CancellationToken);
	}

	/// <summary>
	/// Checks that the office's printer got the document once, as it was.
	/// </summary>
	/// <param name="context">The scenario.</param>
	/// <param name="fake">The printer.</param>
	/// <param name="pdf">The document.</param>
	private static void CheckPrintedOnce(ScenarioContext context, FakePrinter fake, byte[] pdf)
	{
		IReadOnlyList<RecordedRequest> printed = fake.GetRequests(IppOperation.PrintJob);
		context.CheckEqual("the office's printer gets it once", 1, printed.Count);
		context.Check("byte for byte", printed.Count == 1 && printed[0].Document.AsSpan().SequenceEqual(pdf));
	}

	/// <summary>
	/// Checks that neither end keeps a document once its job has ended. The office deletes its own just after it reports.
	/// </summary>
	/// <param name="context">The scenario.</param>
	/// <param name="cloud">The cloud end.</param>
	/// <returns>A task that completes once checked.</returns>
	private static async Task CheckNothingKeptAsync(ScenarioContext context, CloudEnd cloud)
	{
		for (int attempt = 0; attempt < 50 && cloud.CountDocuments() > 0; attempt++)
		{
			await Task.Delay(TimeSpan.FromMilliseconds(100), context.CancellationToken);
		}

		context.CheckEqual("neither end keeps a document", 0, cloud.CountDocuments());
	}
}
