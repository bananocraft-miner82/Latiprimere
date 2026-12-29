using System.Net;
using System.Security.Cryptography.X509Certificates;
using Latiprimere.CloudPrinting.Server.Tests.Fakes;
using Latiprimere.FakeIppPrinter;
using Latiprimere.Ipp.Raw;
using Latiprimere.Outbox.Tests.Fakes;
using Microsoft.Extensions.DependencyInjection;
using SharpIpp.Protocol.Models;
using Xunit;
using IppRange = SharpIpp.Protocol.Models.Range;

namespace Latiprimere.CloudPrinting.Server.Tests;

/// <summary>
/// Tests for software that prints to an office's printers with IPP.
/// </summary>
public sealed class ClientPrintingTests : IDisposable
{
	private const string Labels = "amsterdam/labels";                // The printer

	private readonly TemporaryFolder folder = new TemporaryFolder(); // The application's folder

	[Fact]
	public async Task GivenAClientWhenItPrintsThenTheOfficeGetsTheJobAndTheClientSeesHowItEnds()
	{
		// Arrange
		await using CloudTestHost host = await CloudTestHost.StartAsync(this.folder);
		OfficeClient office = host.Connect();
		await office.ShareAsync("labels", TestContext.Current.CancellationToken);
		PrintClient client = host.ConnectClient("Shop@example.com", ClientPrintingTests.Labels);

		IppAttributeSet more = PrintClient.Format("application/pdf")
			.Add(Tag.NameWithoutLanguage, "job-name", "Order\r\n 7")
			.Add(Tag.NameWithoutLanguage, "requesting-user-name", "the director");

		IppAttributeSet settings = new IppAttributeSet().Add(Tag.Keyword, "sides", "two-sided-long-edge");

		// Act
		OfficeAnswer printed = await client.PrintAsync(more: more, job: settings, cancellationToken: TestContext.Current.CancellationToken);
		IppAttributeSet job = Assert.Single(printed.Jobs);
		int jobId = job.GetInteger("job-id") ?? 0;
		OfficeAnswer fetched = await office.SendAsync(IppOperation.FetchJob, "labels", OfficeClient.Job(jobId), cancellationToken: TestContext.Current.CancellationToken);
		await office.TakeAsync("labels", jobId, TestContext.Current.CancellationToken);
		OfficeAnswer document = await office.SendAsync(IppOperation.FetchDocument, "labels", OfficeClient.Job(jobId).Add(Tag.Integer, "document-number", 1), cancellationToken: TestContext.Current.CancellationToken);
		await office.ReportAsync("labels", jobId, 9, TestContext.Current.CancellationToken);
		OfficeAnswer ended = await client.SendAsync(IppOperation.GetJobAttributes, ClientPrintingTests.Labels, OfficeClient.Job(jobId), cancellationToken: TestContext.Current.CancellationToken);
		OfficeAnswer byAddress = await client.SendAsync(IppOperation.GetJobAttributes, $"{ClientPrintingTests.Labels}/{jobId}", OfficeClient.Job(jobId), cancellationToken: TestContext.Current.CancellationToken);

		// Assert
		Assert.Equal(IppStatusCode.SuccessfulOk, printed.Status);
		Assert.Equal(3, job.GetInteger("job-state"));
		Assert.True(job.HasTag("time-at-processing", Tag.NoValue));
		Assert.Equal($"ipp://127.0.0.1:{host.Address.Port}/ipp/cloud/{ClientPrintingTests.Labels}/{jobId}", job.GetText("job-uri"));
		IppAttributeSet collected = Assert.Single(fetched.Jobs);
		Assert.Equal("Order 7", collected.GetText("job-name"));
		Assert.Equal("Shop@example.com", collected.GetText("job-originating-user-name"));
		Assert.Equal("two-sided-long-edge", collected.GetText("sides"));
		Assert.Equal(CloudTestHost.Pdf, document.Document);
		Assert.Equal(9, Assert.Single(ended.Jobs).GetInteger("job-state"));
		Assert.Equal(job.GetText("job-uri"), Assert.Single(byAddress.Jobs).GetText("job-uri"));
	}

	[Fact]
	public async Task GivenLatiprimereItselfWhenItPrintsOverTheNetworkThenTheCloudsPrinterWorksAsAnyOther()
	{
		// Arrange
		using X509Certificate2 certificate = SelfSignedCertificate.Create();
		await using CloudTestHost host = await CloudTestHost.StartAsync(this.folder, allowHttp: false, certificate: certificate);
		string officeSecret = host.AmsterdamSecret;
		using HttpClientHandler trusting = new HttpClientHandler { ServerCertificateCustomValidationCallback = HttpClientHandler.DangerousAcceptAnyServerCertificateValidator };
		using OfficeClient office = new OfficeClient(new Uri($"https://127.0.0.1:{host.Address.Port}"), "amsterdam", officeSecret, handler: trusting);
		await office.ShareAsync("labels", TestContext.Current.CancellationToken);

		Uri address = new Uri($"ipps://127.0.0.1:{host.Address.Port}/ipp/cloud/{ClientPrintingTests.Labels}");
		ServiceCollection services = new ServiceCollection();

		services.AddLatiprimere().AddLatiprimereIpp
		(
			options =>
			{
				options.PrinterUris.Add(address);
				options.PrinterCredentials.Add(address, new NetworkCredential("shop", host.PrintClients.Add("shop", ClientPrintingTests.Labels)));
				options.TrustedCertificateFingerprints.Add(certificate.GetCertHashString(System.Security.Cryptography.HashAlgorithmName.SHA256));
			}
		);

		await using ServiceProvider provider = services.BuildServiceProvider();
		using MemoryStream first = new MemoryStream(CloudTestHost.Pdf);
		using MemoryStream second = new MemoryStream(CloudTestHost.Pdf);

		// Act
		IPrinter printer = await provider.GetRequiredService<IPrinterCatalog>().GetPrinterAsync("ipp:" + address.AbsoluteUri, TestContext.Current.CancellationToken);
		PrinterCapabilities capabilities = await printer.GetCapabilitiesAsync(TestContext.Current.CancellationToken);
		IPrintJob printed = await printer.SubmitAsync(PrintContent.FromPdf(first), new PrintOptions { JobName = "Order 7", Duplex = DuplexMode.LongEdge }, TestContext.Current.CancellationToken);
		IPrintJob cancelled = await printer.SubmitAsync(PrintContent.FromPdf(second), new PrintOptions(), TestContext.Current.CancellationToken);
		bool isCancelled = await cancelled.CancelAsync(TestContext.Current.CancellationToken);
		IReadOnlyList<PrintJobInfo> waiting = await printer.GetJobsAsync(cancellationToken: TestContext.Current.CancellationToken);
		int jobId = Assert.Single((await office.SendAsync(IppOperation.GetJobs, "labels", cancellationToken: TestContext.Current.CancellationToken)).Jobs).GetInteger("job-id") ?? 0;
		await office.TakeAsync("labels", jobId, TestContext.Current.CancellationToken);
		await office.SendAsync(IppOperation.FetchDocument, "labels", OfficeClient.Job(jobId).Add(Tag.Integer, "document-number", 1), cancellationToken: TestContext.Current.CancellationToken);
		await office.ReportAsync("labels", jobId, 9, TestContext.Current.CancellationToken);

		// Assert
		Assert.Equal("Example LaserPrinter 9", printer.Info.MakeAndModel);
		Assert.Contains(DuplexMode.LongEdge, capabilities.DuplexModes);
		Assert.True(isCancelled);
		Assert.Equal("Order 7", Assert.Single(waiting).Name);
		Assert.Equal(PrintJobState.Completed, (await printed.GetStatusAsync(TestContext.Current.CancellationToken)).State);
		Assert.Equal(PrintJobState.Canceled, (await cancelled.GetStatusAsync(TestContext.Current.CancellationToken)).State);
	}

	[Fact]
	public async Task GivenSettingsThePrinterHasntWhenPrintedThenTheyAreLeftOutAndNamedUnlessTheyAreNeeded()
	{
		// Arrange
		await using CloudTestHost host = await CloudTestHost.StartAsync(this.folder);
		OfficeClient office = host.Connect();

		await office.SendAsync
		(
			IppOperation.UpdateOutputDeviceAttributes,
			"labels",
			attributes: OfficeClient.CreatePrinterAttributes()
				.Add("copies-supported", new IppRange(1, 20))
				.Add("printer-resolution-supported", new Resolution(300, 300, ResolutionUnit.DotsPerInch))
				.Add(Tag.Enum, "finishings-supported", 3)
				.Add(Tag.Enum, "finishings-supported", 4)
				.Add(Tag.Keyword, "media-supported", "iso_a4_210x297mm")
				.Add(Tag.Keyword, "media-supported", "custom_min_50x50mm")
				.Add("page-ranges-supported", false),
			cancellationToken: TestContext.Current.CancellationToken
		);

		PrintClient client = host.ConnectClient("shop", "amsterdam");
		IppAttributeSet settings = new IppAttributeSet()
			.Add(Tag.Keyword, "sides", "two-sided-short-edge")
			.Add(Tag.Integer, "copies", 3)
			.Add(Tag.Enum, "finishings", 4)
			.Add(Tag.Enum, "finishings", 5)
			.Add("printer-resolution", new Resolution(300, 300, ResolutionUnit.DotsPerInch))
			.Add(Tag.Keyword, "media", "custom_label_60x80mm")
			.Add("page-ranges", new IppRange(1, 2))
			.Add(Tag.Keyword, "job-hold-until", "no-hold")
			.Add(Tag.Keyword, "print-rendering-intent", "auto");

		// Act
		OfficeAnswer checkedFirst = await client.SendAsync(IppOperation.ValidateJob, ClientPrintingTests.Labels, PrintClient.Format("application/pdf"), settings, TestContext.Current.CancellationToken);
		OfficeAnswer printed = await client.PrintAsync(job: settings, cancellationToken: TestContext.Current.CancellationToken);
		OfficeAnswer exact = await client.PrintAsync(more: PrintClient.Format("application/pdf").Add("ipp-attribute-fidelity", true), job: settings, cancellationToken: TestContext.Current.CancellationToken);
		OfficeAnswer needed = await client.PrintAsync(more: PrintClient.Format("application/pdf").Add(Tag.Keyword, "job-mandatory-attributes", "sides"), job: settings, cancellationToken: TestContext.Current.CancellationToken);
		OfficeAnswer jobs = await office.SendAsync(IppOperation.GetJobs, "labels", new IppAttributeSet().Add(Tag.Keyword, "requested-attributes", "all"), cancellationToken: TestContext.Current.CancellationToken);

		// Assert
		Assert.Equal(IppStatusCode.SuccessfulOkIgnoredOrSubstitutedAttributes, checkedFirst.Status);
		Assert.Equal(IppStatusCode.SuccessfulOkIgnoredOrSubstitutedAttributes, printed.Status);
		Assert.Equal(IppStatusCode.ClientErrorAttributesOrValuesNotSupported, exact.Status);
		Assert.Equal(IppStatusCode.ClientErrorAttributesOrValuesNotSupported, needed.Status);
		Assert.All([checkedFirst, printed, exact, needed], answer => Assert.Equal(["sides", "finishings", "page-ranges", "print-rendering-intent"], answer.Unsupported.Names));
		Assert.Equal([5], printed.Unsupported.GetIntegers("finishings"));
		Assert.True(printed.Unsupported.HasTag("print-rendering-intent", Tag.Unsupported));

		IppAttributeSet job = Assert.Single(jobs.Jobs);
		Assert.Equal(3, job.GetInteger("copies"));
		Assert.Equal([4], job.GetIntegers("finishings"));
		Assert.Equal("custom_label_60x80mm", job.GetText("media"));
		Assert.NotNull(job.GetResolution("printer-resolution"));
		Assert.DoesNotContain(job.Names, name => name is "sides" or "page-ranges" or "job-hold-until" or "print-rendering-intent");
	}

	[Fact]
	public async Task GivenWhatCantWaitInTheCloudWhenAClientPrintsThenItIsToldAndNothingIsKept()
	{
		// Arrange
		await using CloudTestHost host = await CloudTestHost.StartAsync(this.folder, options => options.MaxDocumentBytes = 2_000_000);
		await host.Connect().ShareAsync("labels", TestContext.Current.CancellationToken);
		PrintClient client = host.ConnectClient("shop", ClientPrintingTests.Labels);

		// Act
		OfficeAnswer pin = await client.PrintAsync(job: new IppAttributeSet().Add("job-password", new IppAttribute(Tag.OctetStringWithAnUnspecifiedFormat, "job-password", new OctetString("1234"))), cancellationToken: TestContext.Current.CancellationToken);
		OfficeAnswer held = await client.PrintAsync(job: new IppAttributeSet().Add(Tag.Keyword, "job-hold-until", "indefinite"), cancellationToken: TestContext.Current.CancellationToken);
		OfficeAnswer link = await client.PrintAsync(more: PrintClient.Format("application/pdf").Add(Tag.Uri, "document-uri", "file:///etc/passwd"), cancellationToken: TestContext.Current.CancellationToken);
		OfficeAnswer packed = await client.PrintAsync(more: PrintClient.Format("application/pdf").Add(Tag.Keyword, "compression", "gzip"), cancellationToken: TestContext.Current.CancellationToken);
		OfficeAnswer raw = await client.PrintAsync(more: PrintClient.Format("application/octet-stream"), cancellationToken: TestContext.Current.CancellationToken);
		OfficeAnswer empty = await client.PrintAsync(document: [], cancellationToken: TestContext.Current.CancellationToken);
		OfficeAnswer large = await client.PrintAsync(document: new byte[2_000_001], cancellationToken: TestContext.Current.CancellationToken);
		OfficeAnswer larger = await client.PrintAsync(document: new byte[40_000_000], cancellationToken: TestContext.Current.CancellationToken);
		OfficeAnswer untold = await client.SendAsync(IppOperation.CreateJob, ClientPrintingTests.Labels, cancellationToken: TestContext.Current.CancellationToken);

		// Assert
		Assert.Equal(IppStatusCode.ClientErrorAttributesOrValuesNotSupported, pin.Status);
		Assert.Equal(["job-password"], pin.Unsupported.Names);
		Assert.Contains("PIN", pin.Operation.GetText("status-message"), StringComparison.Ordinal);
		Assert.Equal(["job-hold-until"], held.Unsupported.Names);
		Assert.Equal(IppStatusCode.ClientErrorAttributesOrValuesNotSupported, link.Status);
		Assert.Equal(IppStatusCode.ClientErrorCompressionNotSupported, packed.Status);
		Assert.Equal(IppStatusCode.ClientErrorDocumentFormatNotSupported, raw.Status);
		Assert.Equal(IppStatusCode.ClientErrorBadRequest, empty.Status);
		Assert.Equal(IppStatusCode.ClientErrorRequestEntityTooLarge, large.Status);
		Assert.DoesNotContain("Options", large.Operation.GetText("status-message"), StringComparison.Ordinal);
		Assert.Equal(IppStatusCode.ClientErrorRequestEntityTooLarge, larger.Status);
		Assert.Equal(IppStatusCode.ServerErrorOperationNotSupported, untold.Status);
		Assert.Empty(Directory.GetFiles(this.folder.Path, "*.document", SearchOption.AllDirectories));
	}

	[Fact]
	public async Task GivenNoFormatWhenPrintedThenItIsThePrintersOwn()
	{
		// Arrange
		await using CloudTestHost host = await CloudTestHost.StartAsync(this.folder);
		OfficeClient office = host.Connect();
		await office.SendAsync(IppOperation.UpdateOutputDeviceAttributes, "labels", attributes: OfficeClient.CreatePrinterAttributes().Add(Tag.MimeMediaType, "document-format-default", "image/jpeg"), cancellationToken: TestContext.Current.CancellationToken);
		await office.SendAsync(IppOperation.UpdateOutputDeviceAttributes, "raw", attributes: OfficeClient.CreatePrinterAttributes().Add(Tag.MimeMediaType, "document-format-default", "application/octet-stream"), cancellationToken: TestContext.Current.CancellationToken);
		PrintClient client = host.ConnectClient("shop", "amsterdam");

		// Act
		OfficeAnswer printed = await client.PrintAsync(more: new IppAttributeSet(), cancellationToken: TestContext.Current.CancellationToken);
		OfficeAnswer refused = await client.PrintAsync("amsterdam/raw", new IppAttributeSet(), cancellationToken: TestContext.Current.CancellationToken);
		OfficeAnswer fetched = await office.SendAsync(IppOperation.FetchJob, "labels", OfficeClient.Job(1), cancellationToken: TestContext.Current.CancellationToken);

		// Assert
		Assert.Equal(IppStatusCode.SuccessfulOk, printed.Status);
		Assert.Equal(IppStatusCode.ClientErrorDocumentFormatNotSupported, refused.Status);
		Assert.Equal(IppStatusCode.SuccessfulOk, fetched.Status);
	}

	[Theory]
	[InlineData("https", "print.example.com", "ipps://print.example.com:443/ipp/cloud/amsterdam/labels")]
	[InlineData("https", "print.example.com:8443", "ipps://print.example.com:8443/ipp/cloud/amsterdam/labels")]
	[InlineData("http", "[::1]", "ipp://[::1]:80/ipp/cloud/amsterdam/labels")]
	public async Task GivenAnAddressWhenAskedThenThePrintersSaysHttpsPortAndHowToSignIn(string scheme, string address, string expected)
	{
		// Arrange
		await using CloudTestHost host = await CloudTestHost.StartAsync(this.folder);
		await host.Connect().ShareAsync("labels", TestContext.Current.CancellationToken);
		PrintClient client = host.ConnectClient("shop", ClientPrintingTests.Labels);
		client.Http.DefaultRequestHeaders.Host = address;
		client.Http.DefaultRequestHeaders.Add("X-Forwarded-Proto", scheme);

		// Act
		OfficeAnswer answer = await client.SendAsync(IppOperation.GetPrinterAttributes, ClientPrintingTests.Labels, cancellationToken: TestContext.Current.CancellationToken);

		// Assert
		Assert.Equal(expected, answer.Printer.GetText("printer-uri-supported"));
		Assert.Equal("basic", answer.Printer.GetText("uri-authentication-supported"));
		Assert.Equal("not-attempted", answer.Printer.GetText("pdl-override-supported"));
		Assert.DoesNotContain(answer.Printer.Names, name => answer.Printer.GetTexts(name).Any(text => text.Contains("10.1.2.3", StringComparison.Ordinal)));
	}

	/// <inheritdoc/>
	public void Dispose()
	{
		this.folder.Dispose();
	}
}
