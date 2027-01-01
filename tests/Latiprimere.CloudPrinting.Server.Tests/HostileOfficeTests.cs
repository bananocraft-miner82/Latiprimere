using System.Net;
using System.Net.Http.Headers;
using System.Text;
using Latiprimere.CloudPrinting.Server.Tests.Fakes;
using Latiprimere.Ipp.Raw;
using Latiprimere.Outbox.Tests.Fakes;
using SharpIpp.Protocol.Models;
using Xunit;

namespace Latiprimere.CloudPrinting.Server.Tests;

/// <summary>
/// Tests for an office that has signed in and then tries to harm the server, the application or another office.
/// </summary>
public sealed class HostileOfficeTests : IDisposable
{
	private const string Labels = "labels";                          // The office's printer
	private const byte BeginCollection = 0x34;                       // IPP's tags (RFC 8010, 3.5.2)
	private const byte EndCollection = 0x37;
	private const byte MemberName = 0x4A;
	private const byte Integer = 0x21;

	private readonly TemporaryFolder folder = new TemporaryFolder(); // The application's folder

	[Theory]
	[InlineData(8_000, HttpStatusCode.OK, IppStatusCode.SuccessfulOk)]
	[InlineData(16_600, HttpStatusCode.OK, IppStatusCode.ClientErrorBadRequest)]
	[InlineData(24_000, HttpStatusCode.BadRequest, null)]
	[InlineData(150_000, HttpStatusCode.RequestEntityTooLarge, null)]
	public async Task GivenCollectionsInCollectionsWhenSharedThenTheServerGoesOn(int depth, HttpStatusCode httpStatus, IppStatusCode? status)
	{
		// Arrange
		await using CloudTestHost host = await CloudTestHost.StartAsync(this.folder);
		await host.Connect("utrecht").ShareAsync(HostileOfficeTests.Labels, TestContext.Current.CancellationToken);
		byte[] request = HostileOfficeTests.CreateSharing(attributes => HostileOfficeTests.AddNested(attributes, depth));

		// One too large is refused unread, and a client that is still sending then may miss the answer, so this one asks first
		OfficeClient office = host.Connect();
		office.Http.DefaultRequestHeaders.ExpectContinue = true;

		// Act
		OfficeAnswer answer = await office.SendAsync(request, "nested", TestContext.Current.CancellationToken);

		// Assert
		Assert.Equal(httpStatus, answer.HttpStatus);
		Assert.Equal(status, answer.Status);
		Assert.Contains(await host.Catalog.GetPrintersAsync(TestContext.Current.CancellationToken), printer => printer.Id == "cloud:utrecht/labels");
	}

	[Fact]
	public async Task GivenAPrinterThatSaysTooMuchWhenSharedThenItIsRefusedAlsoWhenSaidInParts()
	{
		// Arrange
		await using CloudTestHost host = await CloudTestHost.StartAsync(this.folder);
		OfficeClient office = host.Connect();
		byte[] first = HostileOfficeTests.CreateSharing(attributes => HostileOfficeTests.AddNumbers(attributes, "first-", 15_000));
		byte[] second = HostileOfficeTests.CreateSharing(attributes => HostileOfficeTests.AddNumbers(attributes, "second-", 15_000));

		// Act
		OfficeAnswer taken = await office.SendAsync(first, HostileOfficeTests.Labels, TestContext.Current.CancellationToken);
		OfficeAnswer refused = await office.SendAsync(second, HostileOfficeTests.Labels, TestContext.Current.CancellationToken);
		OfficeAnswer small = await office.ShareAsync(HostileOfficeTests.Labels, TestContext.Current.CancellationToken);

		// Assert
		Assert.Equal(IppStatusCode.SuccessfulOk, taken.Status);
		Assert.Equal(IppStatusCode.ClientErrorBadRequest, refused.Status);
		Assert.Equal(IppStatusCode.SuccessfulOk, small.Status);
	}

	[Fact]
	public async Task GivenManyPrintersWhenSharedAtOnceThenNoMoreAreTakenThanAnOfficeCanHave()
	{
		// Arrange
		await using CloudTestHost host = await CloudTestHost.StartAsync(this.folder, options => options.MaxPrintersPerOffice = 5);
		OfficeClient office = host.Connect();

		// Act
		OfficeAnswer[] answers = await Task.WhenAll(Enumerable.Range(1, 60).Select(number => office.ShareAsync($"printer-{number}", TestContext.Current.CancellationToken)));

		// Assert
		Assert.Equal(5, answers.Count(answer => answer.Status == IppStatusCode.SuccessfulOk));
		Assert.Equal(5, (await host.Catalog.GetPrintersAsync(TestContext.Current.CancellationToken)).Count);
	}

	[Fact]
	public async Task GivenLineBreaksAndTerminalCommandsWhenAJobIsReportedThenTheApplicationGetsNone()
	{
		// Arrange
		await using CloudTestHost host = await CloudTestHost.StartAsync(this.folder);
		OfficeClient office = host.Connect();
		await office.ShareAsync(HostileOfficeTests.Labels, TestContext.Current.CancellationToken);
		IPrintJob job = await host.PrintAsync(cancellationToken: TestContext.Current.CancellationToken);
		await office.TakeAsync(HostileOfficeTests.Labels, 1, TestContext.Current.CancellationToken);

		IppAttributeSet report = new IppAttributeSet()
			.Add(Tag.Enum, "output-device-job-state", 8)
			.Add(Tag.TextWithoutLanguage, "output-device-job-state-message", $"No paper\r\nfail: a forged line \u001B[31m\u202E{new string('x', 5000)}")
			.Add(Tag.Keyword, "output-device-job-state-reasons", "media-empty")
			.Add(Tag.Keyword, "output-device-job-state-reasons", "forged\r\nreason");

		// Act
		OfficeAnswer answer = await office.SendAsync(IppOperation.UpdateJobStatus, HostileOfficeTests.Labels, OfficeClient.Job(1), report, cancellationToken: TestContext.Current.CancellationToken);
		PrintJobStatus status = await job.GetStatusAsync(TestContext.Current.CancellationToken);

		// Assert
		Assert.Equal(IppStatusCode.SuccessfulOk, answer.Status);
		Assert.StartsWith("No paper", status.StateMessage, StringComparison.Ordinal);
		Assert.InRange(status.StateMessage!.Length, 1, 1023);
		Assert.DoesNotContain(status.StateMessage, character => char.IsControl(character) || character == '\u202E');
		Assert.Contains("media-empty", status.StateReasons);
		Assert.DoesNotContain(status.StateReasons, reason => reason.Contains("forged", StringComparison.Ordinal));
	}

	[Fact]
	public async Task GivenDocumentsLeftHalfReadWhenMoreAreAskedForThenTheOfficeIsToldToWaitAndAnotherIsnt()
	{
		// Arrange
		await using CloudTestHost host = await CloudTestHost.StartAsync(this.folder, options => options.MaxPrintersPerOffice = 1);
		OfficeClient amsterdam = host.Connect();
		OfficeClient utrecht = host.Connect("utrecht");
		await HostileOfficeTests.CollectAsync(host, amsterdam, "amsterdam", 1);
		await HostileOfficeTests.CollectAsync(host, utrecht, "utrecht", 1);

		// Act
		List<HttpResponseMessage> open = [];

		for (int number = 1; number <= 2; number++)
		{
			open.Add(await HostileOfficeTests.StartFetchingAsync(amsterdam));
		}

		OfficeAnswer third = await amsterdam.SendAsync(IppOperation.FetchDocument, HostileOfficeTests.Labels, OfficeClient.Job(1), cancellationToken: TestContext.Current.CancellationToken);
		OfficeAnswer other = await utrecht.SendAsync(IppOperation.FetchDocument, HostileOfficeTests.Labels, OfficeClient.Job(1), cancellationToken: TestContext.Current.CancellationToken);
		open.ForEach(response => response.Dispose());
		OfficeAnswer after = third;

		// The server notices a lost connection when it next writes
		for (int attempt = 1; attempt <= 100 && after.Status == IppStatusCode.ServerErrorBusy; attempt++)
		{
			await Task.Delay(50, TestContext.Current.CancellationToken);
			after = await amsterdam.SendAsync(IppOperation.FetchDocument, HostileOfficeTests.Labels, OfficeClient.Job(1), cancellationToken: TestContext.Current.CancellationToken);
		}

		// Assert
		Assert.Equal(IppStatusCode.ServerErrorBusy, third.Status);
		Assert.Equal(IppStatusCode.SuccessfulOk, other.Status);
		Assert.Equal(IppStatusCode.SuccessfulOk, after.Status);
	}

	[Fact]
	public async Task GivenAJobFromStartToEndWhenEverythingIsLoggedThenNoDocumentNameOrSecretIs()
	{
		// Arrange
		await using CloudTestHost host = await CloudTestHost.StartAsync(this.folder);
		OfficeClient office = host.Connect();
		await office.ShareAsync(HostileOfficeTests.Labels, TestContext.Current.CancellationToken);

		// Act
		await host.PrintAsync(options: new PrintOptions { JobName = "Merger with Example BV" }, cancellationToken: TestContext.Current.CancellationToken);
		await office.TakeAsync(HostileOfficeTests.Labels, 1, TestContext.Current.CancellationToken);
		await office.SendAsync(IppOperation.FetchDocument, HostileOfficeTests.Labels, OfficeClient.Job(1), cancellationToken: TestContext.Current.CancellationToken);
		await office.SendAsync(IppOperation.AcknowledgeDocument, HostileOfficeTests.Labels, OfficeClient.Job(1), cancellationToken: TestContext.Current.CancellationToken);
		await office.ReportAsync(HostileOfficeTests.Labels, 1, 9, TestContext.Current.CancellationToken);
		string log = string.Join('\n', host.Log.Entries.Select(entry => $"{entry.Message} {entry.Exception}"));

		// Assert
		Assert.Contains("Job 1", log, StringComparison.Ordinal);
		Assert.DoesNotContain("Merger", log, StringComparison.Ordinal);
		Assert.DoesNotContain("about nothing much", log, StringComparison.Ordinal);
		Assert.DoesNotContain(host.AmsterdamSecret, log, StringComparison.Ordinal);
		Assert.DoesNotContain(office.Http.DefaultRequestHeaders.Authorization!.Parameter!, log, StringComparison.Ordinal);
	}

	[Fact]
	public async Task GivenAValueThatIsntTakenWhenSentThenTheAnswerNamesIt()
	{
		// Arrange
		await using CloudTestHost host = await CloudTestHost.StartAsync(this.folder);
		OfficeClient office = host.Connect();
		await office.ShareAsync(HostileOfficeTests.Labels, TestContext.Current.CancellationToken);
		await host.PrintAsync(cancellationToken: TestContext.Current.CancellationToken);
		await office.TakeAsync(HostileOfficeTests.Labels, 1, TestContext.Current.CancellationToken);

		// Act
		OfficeAnswer state = await office.ReportAsync(HostileOfficeTests.Labels, 1, 99, TestContext.Current.CancellationToken);
		OfficeAnswer pushed = await office.SendAsync(IppOperation.CreatePrinterSubscriptions, HostileOfficeTests.Labels, subscription: new IppAttributeSet().Add(Tag.Uri, "notify-recipient-uri", "mailto:x@example.com"), cancellationToken: TestContext.Current.CancellationToken);
		OfficeAnswer pulled = await office.SendAsync(IppOperation.CreatePrinterSubscriptions, HostileOfficeTests.Labels, subscription: new IppAttributeSet().Add(Tag.Keyword, "notify-pull-method", "other"), cancellationToken: TestContext.Current.CancellationToken);

		// Assert
		Assert.All([state, pushed, pulled], answer => Assert.Equal(IppStatusCode.ClientErrorAttributesOrValuesNotSupported, answer.Status));
		Assert.Equal(["output-device-job-state"], state.Unsupported.Names);
		Assert.Equal(["notify-recipient-uri"], pushed.Unsupported.Names);
		Assert.Equal(["notify-pull-method"], pulled.Unsupported.Names);
	}

	[Theory]
	[InlineData(IppOperation.GetPrinterAttributes)]
	[InlineData(IppOperation.GetJobAttributes)]
	[InlineData(IppOperation.GetJobs)]
	public async Task GivenOnlyAttributesThatDontExistWhenAskedForThenTheAnswerIsEmpty(IppOperation operation)
	{
		// Arrange
		await using CloudTestHost host = await CloudTestHost.StartAsync(this.folder);
		OfficeClient office = host.Connect();
		await office.ShareAsync(HostileOfficeTests.Labels, TestContext.Current.CancellationToken);
		PrintClient client = host.ConnectClient("shop", "amsterdam");
		await client.PrintAsync(cancellationToken: TestContext.Current.CancellationToken);
		IppAttributeSet asked = OfficeClient.Job(1).Add(Tag.Keyword, "requested-attributes", "no-such-attribute");

		// Act
		OfficeAnswer toOffice = await office.SendAsync(operation, HostileOfficeTests.Labels, asked, cancellationToken: TestContext.Current.CancellationToken);
		OfficeAnswer toClient = await client.SendAsync(operation, "amsterdam/labels", asked, cancellationToken: TestContext.Current.CancellationToken);

		// Assert
		Assert.Equal(IppStatusCode.SuccessfulOk, toOffice.Status);
		Assert.Equal(IppStatusCode.SuccessfulOk, toClient.Status);
	}

	/// <inheritdoc/>
	public void Dispose()
	{
		this.folder.Dispose();
	}

	/// <summary>
	/// Shares a printer and takes its first job, which has a document too large to be sent before it is read.
	/// </summary>
	/// <param name="host">The server.</param>
	/// <param name="office">The office.</param>
	/// <param name="officeId">Its name.</param>
	/// <param name="jobId">The job's number.</param>
	/// <returns>A task that completes when the document can be fetched.</returns>
	private static async Task CollectAsync(CloudTestHost host, OfficeClient office, string officeId, int jobId)
	{
		await office.ShareAsync(HostileOfficeTests.Labels, TestContext.Current.CancellationToken);
		IPrinter printer = await host.Catalog.GetPrinterAsync($"cloud:{officeId}/labels", TestContext.Current.CancellationToken);
		using MemoryStream document = new MemoryStream(new byte[30_000_000]);
		await printer.SubmitAsync(PrintContent.FromPdf(document), new PrintOptions(), TestContext.Current.CancellationToken);
		await office.TakeAsync(HostileOfficeTests.Labels, jobId, TestContext.Current.CancellationToken);
	}

	/// <summary>
	/// Asks for the first job's document, and doesn't read it.
	/// </summary>
	/// <param name="office">The office.</param>
	/// <returns>The answer, still open.</returns>
	private static async Task<HttpResponseMessage> StartFetchingAsync(OfficeClient office)
	{
		using ByteArrayContent content = new ByteArrayContent(await office.CreateAsync(IppOperation.FetchDocument, HostileOfficeTests.Labels, OfficeClient.Job(1)));
		content.Headers.ContentType = new MediaTypeHeaderValue("application/ipp");
		using HttpRequestMessage request = new HttpRequestMessage(HttpMethod.Post, new Uri("ipp/print/labels", UriKind.Relative)) { Content = content };

		return await office.Http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, TestContext.Current.CancellationToken);
	}

	/// <summary>
	/// Makes a request that shares a printer, byte by byte, as an IPP library wouldn't make these.
	/// </summary>
	/// <param name="addAttributes">Adds the printer's attributes.</param>
	/// <returns>The request.</returns>
	private static byte[] CreateSharing(Action<List<byte>> addAttributes)
	{
		// Version 2.0, Update-Output-Device-Attributes, request 1, operation attributes
		List<byte> request = [2, 0, 0, (byte)IppOperation.UpdateOutputDeviceAttributes, 0, 0, 0, 1, 1];
		HostileOfficeTests.Add(request, 0x47, "attributes-charset", "utf-8"u8);
		HostileOfficeTests.Add(request, 0x48, "attributes-natural-language", "en"u8);
		HostileOfficeTests.Add(request, 0x45, "printer-uri", "ipp://127.0.0.1/ipp/print/labels"u8);
		HostileOfficeTests.Add(request, 0x45, "output-device-uuid", Encoding.ASCII.GetBytes(OfficeClient.DeviceId));
		request.Add(4);
		addAttributes(request);
		request.Add(3);

		return [.. request];
	}

	/// <summary>
	/// Adds a collection in a collection, and so on.
	/// </summary>
	/// <param name="request">The request to add it to.</param>
	/// <param name="depth">How deep.</param>
	private static void AddNested(List<byte> request, int depth)
	{
		HostileOfficeTests.Add(request, HostileOfficeTests.BeginCollection, "nested", []);

		for (int level = 1; level < depth; level++)
		{
			HostileOfficeTests.Add(request, HostileOfficeTests.MemberName, string.Empty, "m"u8);
			HostileOfficeTests.Add(request, HostileOfficeTests.BeginCollection, string.Empty, []);
		}

		for (int level = 1; level <= depth; level++)
		{
			HostileOfficeTests.Add(request, HostileOfficeTests.EndCollection, string.Empty, []);
		}
	}

	/// <summary>
	/// Adds many attributes.
	/// </summary>
	/// <param name="request">The request to add them to.</param>
	/// <param name="prefix">How their names begin.</param>
	/// <param name="count">How many.</param>
	private static void AddNumbers(List<byte> request, string prefix, int count)
	{
		for (int number = 1; number <= count; number++)
		{
			HostileOfficeTests.Add(request, HostileOfficeTests.Integer, $"{prefix}{number}", [0, 0, 0, 1]);
		}
	}

	/// <summary>
	/// Adds an attribute.
	/// </summary>
	/// <param name="request">The request to add it to.</param>
	/// <param name="tag">Its tag.</param>
	/// <param name="name">Its name.</param>
	/// <param name="value">Its value.</param>
	private static void Add(List<byte> request, byte tag, string name, ReadOnlySpan<byte> value)
	{
		request.AddRange([tag, (byte)(name.Length >> 8), (byte)name.Length]);
		request.AddRange(Encoding.ASCII.GetBytes(name));
		request.AddRange([(byte)(value.Length >> 8), (byte)value.Length]);
		request.AddRange(value);
	}
}
