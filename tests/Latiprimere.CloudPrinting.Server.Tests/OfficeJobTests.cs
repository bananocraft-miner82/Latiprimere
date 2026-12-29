using System.Globalization;
using System.Net.Http.Headers;
using Latiprimere.CloudPrinting.Server.Tests.Fakes;
using Latiprimere.Ipp.Raw;
using Latiprimere.Outbox.Tests.Fakes;
using SharpIpp.Protocol.Models;
using Xunit;

namespace Latiprimere.CloudPrinting.Server.Tests;

/// <summary>
/// Tests for a job's way from the application to an office and back, over HTTP.
/// </summary>
public sealed class OfficeJobTests : IDisposable
{
	private const string Labels = "labels";                          // The office's printer

	private readonly TemporaryFolder folder = new TemporaryFolder(); // The application's folder

	[Fact]
	public async Task GivenAJobWhenTheOfficePrintsItThenTheApplicationSeesEachStateAndTheDocumentIsDeleted()
	{
		// Arrange
		await using CloudTestHost host = await CloudTestHost.StartAsync(this.folder);
		OfficeClient office = host.Connect();
		await office.ShareAsync(OfficeJobTests.Labels, TestContext.Current.CancellationToken);

		// Act
		IPrintJob job = await host.PrintAsync(options: new PrintOptions { JobName = "Order 7", Copies = 2, Duplex = DuplexMode.LongEdge }, cancellationToken: TestContext.Current.CancellationToken);
		PrintJobStatus waiting = await job.GetStatusAsync(TestContext.Current.CancellationToken);

		OfficeAnswer events = await office.SendAsync(IppOperation.GetNotifications, OfficeJobTests.Labels, OfficeClient.Events(1, canWait: true), hasDevice: false, cancellationToken: TestContext.Current.CancellationToken);
		int jobId = Assert.Single(events.Events).GetInteger("notify-job-id") ?? 0;
		OfficeAnswer fetched = await office.SendAsync(IppOperation.FetchJob, OfficeJobTests.Labels, OfficeClient.Job(jobId), cancellationToken: TestContext.Current.CancellationToken);
		await office.TakeAsync(OfficeJobTests.Labels, jobId, TestContext.Current.CancellationToken);
		OfficeAnswer document = await office.SendAsync(IppOperation.FetchDocument, OfficeJobTests.Labels, OfficeClient.Job(jobId), cancellationToken: TestContext.Current.CancellationToken);
		OfficeAnswer acknowledged = await office.SendAsync(IppOperation.AcknowledgeDocument, OfficeJobTests.Labels, OfficeClient.Job(jobId), cancellationToken: TestContext.Current.CancellationToken);
		OfficeAnswer again = await office.SendAsync(IppOperation.FetchDocument, OfficeJobTests.Labels, OfficeClient.Job(jobId), cancellationToken: TestContext.Current.CancellationToken);
		await office.ReportAsync(OfficeJobTests.Labels, jobId, 5, TestContext.Current.CancellationToken);
		PrintJobStatus printing = await job.GetStatusAsync(TestContext.Current.CancellationToken);
		int documentsBefore = this.CountFiles("*.document");
		await office.ReportAsync(OfficeJobTests.Labels, jobId, 9, TestContext.Current.CancellationToken);
		PrintJobStatus printed = await job.GetStatusAsync(TestContext.Current.CancellationToken);

		// Assert
		Assert.Equal("cloud:amsterdam/labels", job.PrinterId);
		Assert.Equal(PrintJobState.Pending, waiting.State);
		Assert.Equal("job-fetchable", events.Events[0].GetText("notify-subscribed-event"));

		IppAttributeSet settings = Assert.Single(fetched.Jobs);
		Assert.Equal("Order 7", settings.GetText("job-name"));
		Assert.Equal("webshop", settings.GetText("job-originating-user-name"));
		Assert.Equal(2, settings.GetInteger("copies"));
		Assert.Equal("two-sided-long-edge", settings.GetText("sides"));
		Assert.Equal(1, settings.GetInteger("number-of-documents"));

		Assert.Equal(CloudTestHost.Pdf, document.Document);
		Assert.Equal("none", document.Operation.GetText("compression"));
		Assert.Equal(IppStatusCode.SuccessfulOk, acknowledged.Status);
		Assert.Equal(IppStatusCode.ClientErrorNotPossible, again.Status);
		Assert.Equal(PrintJobState.Processing, printing.State);
		Assert.Equal(1, documentsBefore);
		Assert.Equal(PrintJobState.Completed, printed.State);
		Assert.Equal(0, this.CountFiles("*.document"));
	}

	[Fact]
	public async Task GivenAnotherOfficeWhenItAsksForAnythingThenItFindsNothingAndChangesNothing()
	{
		// Arrange — both offices have a printer called labels, from the same device, and only Amsterdam a job
		await using CloudTestHost host = await CloudTestHost.StartAsync(this.folder);
		OfficeClient amsterdam = host.Connect();
		OfficeClient utrecht = host.Connect("utrecht");
		await amsterdam.ShareAsync(OfficeJobTests.Labels, TestContext.Current.CancellationToken);
		await utrecht.ShareAsync(OfficeJobTests.Labels, TestContext.Current.CancellationToken);
		IPrintJob job = await host.PrintAsync(options: new PrintOptions { JobName = "Secret" }, cancellationToken: TestContext.Current.CancellationToken);
		await amsterdam.TakeAsync(OfficeJobTests.Labels, 1, TestContext.Current.CancellationToken);

		IppAttributeSet completed = new IppAttributeSet().Add(Tag.Enum, "output-device-job-state", 9);

		IppOperation[] aboutAJob =
		[
			IppOperation.GetJobAttributes,
			IppOperation.FetchJob,
			IppOperation.AcknowledgeJob,
			IppOperation.FetchDocument,
			IppOperation.AcknowledgeDocument,
			IppOperation.UpdateJobStatus,
			IppOperation.UpdateDocumentStatus
		];

		// Act
		foreach (IppOperation operation in aboutAJob)
		{
			OfficeAnswer answer = await utrecht.SendAsync(operation, OfficeJobTests.Labels, OfficeClient.Job(1), completed, cancellationToken: TestContext.Current.CancellationToken);
			OfficeAnswer missing = await utrecht.SendAsync(operation, OfficeJobTests.Labels, OfficeClient.Job(99), completed, cancellationToken: TestContext.Current.CancellationToken);

			// Assert — the same as for a job there isn't
			Assert.Equal(IppStatusCode.ClientErrorNotFound, answer.Status);
			Assert.Equal(missing.Operation.GetText("status-message"), answer.Operation.GetText("status-message"));
			Assert.Empty(answer.Jobs);
			Assert.Empty(answer.Document);
		}

		OfficeAnswer jobs = await utrecht.SendAsync(IppOperation.GetJobs, OfficeJobTests.Labels, new IppAttributeSet().Add(Tag.Keyword, "which-jobs", "all"), cancellationToken: TestContext.Current.CancellationToken);
		OfficeAnswer events = await utrecht.SendAsync(IppOperation.GetNotifications, OfficeJobTests.Labels, OfficeClient.Events(1, canWait: false), cancellationToken: TestContext.Current.CancellationToken);

		OfficeAnswer active = await utrecht.SendAsync
		(
			IppOperation.UpdateActiveJobs,
			OfficeJobTests.Labels,
			new IppAttributeSet().Add(Tag.Integer, "job-ids", 1).Add(Tag.Enum, "output-device-job-states", 9),
			cancellationToken: TestContext.Current.CancellationToken
		);

		OfficeAnswer printer = await utrecht.SendAsync(IppOperation.GetPrinterAttributes, OfficeJobTests.Labels, cancellationToken: TestContext.Current.CancellationToken);
		await utrecht.SendAsync(IppOperation.DeregisterOutputDevice, OfficeJobTests.Labels, cancellationToken: TestContext.Current.CancellationToken);

		PrintJobStatus status = await job.GetStatusAsync(TestContext.Current.CancellationToken);
		IReadOnlyList<PrinterInfo> printers = await host.Catalog.GetPrintersAsync(TestContext.Current.CancellationToken);

		Assert.Empty(jobs.Jobs);
		Assert.Empty(events.Events);
		Assert.Equal([1], active.Unsupported.GetIntegers("job-ids"));
		Assert.Equal(0, printer.Printer.GetInteger("queued-job-count"));
		Assert.Equal(PrintJobState.Processing, status.State);
		Assert.Equal(PrinterState.Idle, printers.Single(found => found.Id == "cloud:amsterdam/labels").State);
		Assert.Equal(PrinterState.Stopped, printers.Single(found => found.Id == "cloud:utrecht/labels").State);
	}

	[Theory]
	[InlineData(IppOperation.PrintJob)]
	[InlineData(IppOperation.ValidateJob)]
	[InlineData(IppOperation.CreateJob)]
	[InlineData(IppOperation.CancelJob)]
	[InlineData(IppOperation.PausePrinter)]
	[InlineData((IppOperation)0x4001)]
	public async Task GivenWhatOnlyTheApplicationCanAskWhenAnOfficeAsksThenItIsRefused(IppOperation operation)
	{
		// Arrange
		await using CloudTestHost host = await CloudTestHost.StartAsync(this.folder);
		OfficeClient office = host.Connect();
		await office.ShareAsync(OfficeJobTests.Labels, TestContext.Current.CancellationToken);
		IPrintJob job = await host.PrintAsync(cancellationToken: TestContext.Current.CancellationToken);

		// Act
		OfficeAnswer answer = await office.SendAsync(operation, OfficeJobTests.Labels, OfficeClient.Job(1), cancellationToken: TestContext.Current.CancellationToken);

		// Assert
		Assert.Equal(IppStatusCode.ServerErrorOperationNotSupported, answer.Status);
		Assert.Equal(PrintJobState.Pending, (await job.GetStatusAsync(TestContext.Current.CancellationToken)).State);
	}

	[Fact]
	public async Task GivenAnotherDeviceWhenItAsksForAJobThenOnlyTheOneThatSharesThePrinterGetsIt()
	{
		// Arrange
		ManualTimeProvider clock = new ManualTimeProvider(DateTimeOffset.UtcNow);
		await using CloudTestHost host = await CloudTestHost.StartAsync(this.folder, clock: clock);
		OfficeClient first = host.Connect();
		OfficeClient second = host.Connect(device: "urn:uuid:another");
		await first.ShareAsync(OfficeJobTests.Labels, TestContext.Current.CancellationToken);
		IPrintJob collected = await host.PrintAsync(cancellationToken: TestContext.Current.CancellationToken);
		IPrintJob taken = await host.PrintAsync(cancellationToken: TestContext.Current.CancellationToken);
		await first.TakeAsync(OfficeJobTests.Labels, 1, TestContext.Current.CancellationToken);
		await first.TakeAsync(OfficeJobTests.Labels, 2, TestContext.Current.CancellationToken);
		await first.SendAsync(IppOperation.FetchDocument, OfficeJobTests.Labels, OfficeClient.Job(1), cancellationToken: TestContext.Current.CancellationToken);

		// Act — while the first is there, then once it hasn't been heard of for long enough
		OfficeAnswer early = await second.ShareAsync(OfficeJobTests.Labels, TestContext.Current.CancellationToken);
		OfficeAnswer fetch = await second.SendAsync(IppOperation.FetchJob, OfficeJobTests.Labels, OfficeClient.Job(1), cancellationToken: TestContext.Current.CancellationToken);
		clock.Advance(TimeSpan.FromMinutes(3));
		OfficeAnswer late = await second.ShareAsync(OfficeJobTests.Labels, TestContext.Current.CancellationToken);
		OfficeAnswer replaced = await first.SendAsync(IppOperation.FetchDocument, OfficeJobTests.Labels, OfficeClient.Job(2), cancellationToken: TestContext.Current.CancellationToken);

		// Assert — the job whose document was collected may have printed; the other can't have
		Assert.Equal(IppStatusCode.ClientErrorNotPossible, early.Status);
		Assert.Equal(IppStatusCode.ClientErrorNotPossible, fetch.Status);
		Assert.Equal(IppStatusCode.SuccessfulOk, late.Status);
		Assert.Equal(IppStatusCode.ClientErrorNotPossible, replaced.Status);
		PrintJobStatus lost = await collected.GetStatusAsync(TestContext.Current.CancellationToken);
		Assert.Equal(PrintJobState.Unknown, lost.State);
		Assert.Contains("isn't printed again", lost.StateMessage, StringComparison.Ordinal);
		Assert.Equal(PrintJobState.Pending, (await taken.GetStatusAsync(TestContext.Current.CancellationToken)).State);
		await second.TakeAsync(OfficeJobTests.Labels, 2, TestContext.Current.CancellationToken);
	}

	[Fact]
	public async Task GivenAnOfficeThatRestartedWhenItSaysWhichJobsItHasThenTheRestAreSortedOut()
	{
		// Arrange — five jobs: printed meanwhile, collected and lost, taken and lost, cancelled meanwhile, still waiting
		await using CloudTestHost host = await CloudTestHost.StartAsync(this.folder);
		OfficeClient office = host.Connect();
		await office.ShareAsync(OfficeJobTests.Labels, TestContext.Current.CancellationToken);
		List<IPrintJob> jobs = [];
		List<int> ids = [];

		for (int number = 1; number <= 5; number++)
		{
			jobs.Add(await host.PrintAsync(cancellationToken: TestContext.Current.CancellationToken));
			ids.Add(int.Parse(jobs[^1].Id, CultureInfo.InvariantCulture));

			if (number <= 4)
			{
				await office.TakeAsync(OfficeJobTests.Labels, ids[^1], TestContext.Current.CancellationToken);
			}

			if (number is 1 or 2 or 4)
			{
				await office.SendAsync(IppOperation.FetchDocument, OfficeJobTests.Labels, OfficeClient.Job(ids[^1]), cancellationToken: TestContext.Current.CancellationToken);
			}
		}

		Assert.True(await jobs[3].CancelAsync(TestContext.Current.CancellationToken));
		PrintJobStatus cancelling = await jobs[3].GetStatusAsync(TestContext.Current.CancellationToken);

		// Act
		OfficeAnswer answer = await office.SendAsync
		(
			IppOperation.UpdateActiveJobs,
			OfficeJobTests.Labels,
			new IppAttributeSet()
				.Add(Tag.Integer, "job-ids", ids[0]).Add(Tag.Integer, "job-ids", ids[3]).Add(Tag.Integer, "job-ids", 777)
				.Add(Tag.Enum, "output-device-job-states", 9).Add(Tag.Enum, "output-device-job-states", 5).Add(Tag.Enum, "output-device-job-states", 5),
			cancellationToken: TestContext.Current.CancellationToken
		);
		await office.ReportAsync(OfficeJobTests.Labels, ids[3], 7, TestContext.Current.CancellationToken);

		// Assert
		Assert.Equal(IppStatusCode.SuccessfulOkIgnoredOrSubstitutedAttributes, answer.Status);
		Assert.Equal([777], answer.Unsupported.GetIntegers("job-ids"));
		Assert.Equal([ids[3]], answer.Operation.GetIntegers("job-ids"));
		Assert.Equal([7], answer.Operation.GetIntegers("output-device-job-states"));
		Assert.Equal(PrintJobState.Stopped, cancelling.State);

		PrintJobState[] states = await Task.WhenAll(jobs.Select(async job => (await job.GetStatusAsync(TestContext.Current.CancellationToken)).State));
		Assert.Equal([PrintJobState.Completed, PrintJobState.Unknown, PrintJobState.Pending, PrintJobState.Canceled, PrintJobState.Pending], states);
	}

	[Fact]
	public async Task GivenAnOfficeWaitingForJobsWhenOneIsPrintedThenItIsToldAtOnceAndOfACancelToo()
	{
		// Arrange
		await using CloudTestHost host = await CloudTestHost.StartAsync(this.folder);
		OfficeClient office = host.Connect();
		await office.ShareAsync(OfficeJobTests.Labels, TestContext.Current.CancellationToken);
		Task<OfficeAnswer> first = office.SendAsync(IppOperation.GetNotifications, OfficeJobTests.Labels, OfficeClient.Events(1, canWait: true), hasDevice: false, cancellationToken: TestContext.Current.CancellationToken);
		await Task.Delay(300, TestContext.Current.CancellationToken);
		bool wasWaiting = !first.IsCompleted;

		// Act
		IPrintJob job = await host.PrintAsync(cancellationToken: TestContext.Current.CancellationToken);
		IppAttributeSet fetchable = Assert.Single((await first.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken)).Events);
		await office.TakeAsync(OfficeJobTests.Labels, 1, TestContext.Current.CancellationToken);
		await office.SendAsync(IppOperation.FetchDocument, OfficeJobTests.Labels, OfficeClient.Job(1), cancellationToken: TestContext.Current.CancellationToken);
		OfficeAnswer own = await office.SendAsync(IppOperation.GetNotifications, OfficeJobTests.Labels, OfficeClient.Events((fetchable.GetInteger("notify-sequence-number") ?? 0) + 1, canWait: false), cancellationToken: TestContext.Current.CancellationToken);
		int next = (Assert.Single(own.Events).GetInteger("notify-sequence-number") ?? 0) + 1;
		Task<OfficeAnswer> second = office.SendAsync(IppOperation.GetNotifications, OfficeJobTests.Labels, OfficeClient.Events(next, canWait: true), cancellationToken: TestContext.Current.CancellationToken);
		await job.CancelAsync(TestContext.Current.CancellationToken);
		IppAttributeSet cancelled = Assert.Single((await second.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken)).Events);

		// Assert
		Assert.True(wasWaiting);
		Assert.Equal(1, fetchable.GetInteger("notify-job-id"));
		Assert.Equal("job-state-changed", cancelled.GetText("notify-subscribed-event"));
		Assert.Equal(7, cancelled.GetInteger("job-state"));
		Assert.Contains("job-canceled-by-user", cancelled.GetTexts("job-state-reasons"));
	}

	[Fact]
	public async Task GivenNoJobsWhenTheOfficeWaitsThenItIsAnsweredInTimeAndOnesOverTheLimitAtOnce()
	{
		// Arrange
		ManualTimeProvider clock = new ManualTimeProvider(DateTimeOffset.UtcNow);
		await using CloudTestHost host = await CloudTestHost.StartAsync(this.folder, options => options.MaxWaitsPerOffice = 1, clock);
		OfficeClient office = host.Connect();
		await office.ShareAsync(OfficeJobTests.Labels, TestContext.Current.CancellationToken);
		int before = clock.PendingTimers;
		Task<OfficeAnswer> waiting = office.SendAsync(IppOperation.GetNotifications, OfficeJobTests.Labels, OfficeClient.Events(1, canWait: true), cancellationToken: TestContext.Current.CancellationToken);
		await clock.WaitForTimersAsync(before + 1);

		// Act
		OfficeAnswer over = await office.SendAsync(IppOperation.GetNotifications, OfficeJobTests.Labels, OfficeClient.Events(1, canWait: true), cancellationToken: TestContext.Current.CancellationToken);
		clock.Advance(TimeSpan.FromSeconds(30));
		OfficeAnswer ended = await waiting;

		// Assert
		Assert.Equal(30, over.Operation.GetInteger("notify-get-interval"));
		Assert.Equal(IppStatusCode.SuccessfulOk, ended.Status);
		Assert.Empty(ended.Events);
		Assert.Equal(0, ended.Operation.GetInteger("notify-get-interval"));
	}

	[Theory]
	[InlineData((int)IppStatusCode.ClientErrorAttributesOrValuesNotSupported, PrintJobState.Aborted)]
	[InlineData((int)IppStatusCode.ServerErrorBusy, PrintJobState.Pending)]
	public async Task GivenAJobTheOfficeCantTakeWhenItSaysSoThenTheJobEndsOnlyIfThatWontPass(int status, PrintJobState expected)
	{
		// Arrange
		await using CloudTestHost host = await CloudTestHost.StartAsync(this.folder);
		OfficeClient office = host.Connect();
		await office.ShareAsync(OfficeJobTests.Labels, TestContext.Current.CancellationToken);
		IPrintJob job = await host.PrintAsync(cancellationToken: TestContext.Current.CancellationToken);
		IppAttributeSet refusal = OfficeClient.Job(1).Add(Tag.Enum, "fetch-status-code", status).Add(Tag.TextWithoutLanguage, "fetch-status-message", "No A3 here");

		// Act
		OfficeAnswer answer = await office.SendAsync(IppOperation.AcknowledgeJob, OfficeJobTests.Labels, refusal, cancellationToken: TestContext.Current.CancellationToken);
		PrintJobStatus result = await job.GetStatusAsync(TestContext.Current.CancellationToken);

		// Assert
		Assert.Equal(IppStatusCode.SuccessfulOk, answer.Status);
		Assert.Equal(expected, result.State);
		Assert.Equal(expected == PrintJobState.Aborted, result.StateMessage?.Contains("No A3 here", StringComparison.Ordinal) == true);
	}

	[Fact]
	public async Task GivenAPrinterNoLongerSharedWhenSharedAgainThenItsJobIsStillThere()
	{
		// Arrange — ippsample's proxy says this whenever it stops
		await using CloudTestHost host = await CloudTestHost.StartAsync(this.folder);
		OfficeClient office = host.Connect();
		await office.ShareAsync(OfficeJobTests.Labels, TestContext.Current.CancellationToken);
		await office.SendAsync(IppOperation.DeregisterOutputDevice, OfficeJobTests.Labels, cancellationToken: TestContext.Current.CancellationToken);

		// Act
		IPrintJob job = await host.PrintAsync(cancellationToken: TestContext.Current.CancellationToken);
		OfficeAnswer refused = await office.SendAsync(IppOperation.FetchJob, OfficeJobTests.Labels, OfficeClient.Job(1), cancellationToken: TestContext.Current.CancellationToken);
		await office.ShareAsync(OfficeJobTests.Labels, TestContext.Current.CancellationToken);
		OfficeAnswer fetchable = await office.SendAsync(IppOperation.GetJobs, OfficeJobTests.Labels, new IppAttributeSet().Add(Tag.Keyword, "which-jobs", "fetchable"), cancellationToken: TestContext.Current.CancellationToken);

		// Assert
		Assert.Equal(PrintJobState.Pending, (await job.GetStatusAsync(TestContext.Current.CancellationToken)).State);
		Assert.Equal(IppStatusCode.ClientErrorNotPossible, refused.Status);
		Assert.Equal(1, Assert.Single(fetchable.Jobs).GetInteger("job-id"));
	}

	[Fact]
	public async Task GivenAsManyPrintersAsAnOfficeCanHaveWhenItSharesAnotherThenItIsRefused()
	{
		// Arrange
		await using CloudTestHost host = await CloudTestHost.StartAsync(this.folder, options => options.MaxPrintersPerOffice = 1);
		OfficeClient office = host.Connect();
		await office.ShareAsync(OfficeJobTests.Labels, TestContext.Current.CancellationToken);

		// Act
		OfficeAnswer another = await office.ShareAsync("invoices", TestContext.Current.CancellationToken);
		OfficeAnswer same = await office.ShareAsync("Labels", TestContext.Current.CancellationToken);
		OfficeAnswer other = await host.Connect("utrecht").ShareAsync(OfficeJobTests.Labels, TestContext.Current.CancellationToken);

		// Assert
		Assert.Equal(IppStatusCode.ClientErrorNotPossible, another.Status);
		Assert.Equal(IppStatusCode.SuccessfulOk, same.Status);
		Assert.Equal(IppStatusCode.SuccessfulOk, other.Status);
	}

	[Fact]
	public async Task GivenARequestThatCantBeReadWhenAskedThenItIsRefusedAndTheServerGoesOn()
	{
		// Arrange
		await using CloudTestHost host = await CloudTestHost.StartAsync(this.folder);
		OfficeClient office = host.Connect();
		byte[] whole = await office.CreateAsync(IppOperation.GetPrinterAttributes, OfficeJobTests.Labels);
		byte[] unnumbered = [.. whole[..4], 0, 0, 0, 0, .. whole[8..]];
		byte[] version9 = [9, .. whole[1..]];
		byte[] tooLarge = [.. whole[..8], .. new byte[3 * 1024 * 1024]];
		Random random = new Random(5100);

		// Act
		foreach (int length in new[] { 0, 1, 7, 8, 9, 20, whole.Length - 1 })
		{
			Assert.Equal(400, (int)(await office.SendAsync(whole[..length], OfficeJobTests.Labels, TestContext.Current.CancellationToken)).HttpStatus);
		}

		for (int round = 0; round < 300; round++)
		{
			byte[] broken = [.. whole];
			broken[random.Next(broken.Length)] = (byte)random.Next(256);
			broken[random.Next(broken.Length)] = (byte)random.Next(256);
			int status = (int)(await office.SendAsync(broken, OfficeJobTests.Labels, TestContext.Current.CancellationToken)).HttpStatus;
			Assert.True(status is 200 or 400, $"round {round} gave {status}: {Convert.ToHexString(broken)} {string.Join(" | ", host.Log.Entries.Where(entry => entry.Exception is not null).TakeLast(2).Select(entry => entry.Exception))}");
		}

		OfficeAnswer without = await office.SendAsync(unnumbered, OfficeJobTests.Labels, TestContext.Current.CancellationToken);
		OfficeAnswer late = await office.SendAsync(version9, OfficeJobTests.Labels, TestContext.Current.CancellationToken);

		// It is refused unread, and a client that is still sending then may miss the answer, so this one asks first
		using HttpRequestMessage asking = new HttpRequestMessage(HttpMethod.Post, new Uri("ipp/print/labels", UriKind.Relative)) { Content = new ByteArrayContent(tooLarge) };
		asking.Content.Headers.ContentType = new MediaTypeHeaderValue("application/ipp");
		asking.Headers.ExpectContinue = true;
		using HttpResponseMessage large = await office.Http.SendAsync(asking, TestContext.Current.CancellationToken);
		OfficeAnswer elsewhere = await office.SendAsync(whole, "a%2Fb", TestContext.Current.CancellationToken);
		using StringContent text = new StringContent("hello");
		using HttpResponseMessage notIpp = await office.Http.PostAsync(new Uri("ipp/print/labels", UriKind.Relative), text, TestContext.Current.CancellationToken);
		OfficeAnswer after = await office.SendAsync(whole, OfficeJobTests.Labels, TestContext.Current.CancellationToken);

		// Assert
		Assert.Equal(IppStatusCode.ClientErrorBadRequest, without.Status);
		Assert.Equal(IppStatusCode.ServerErrorVersionNotSupported, late.Status);
		Assert.Equal(413, (int)large.StatusCode);
		Assert.Equal(404, (int)elsewhere.HttpStatus);
		Assert.Equal(415, (int)notIpp.StatusCode);
		Assert.Equal(IppStatusCode.SuccessfulOk, after.Status);
		Assert.DoesNotContain(host.Log.Entries, entry => entry.Level >= Microsoft.Extensions.Logging.LogLevel.Error);
	}

	[Fact]
	public async Task GivenAPrinterDescribedWithNonsenseWhenListedThenTheOthersAreStillThere()
	{
		// Arrange
		await using CloudTestHost host = await CloudTestHost.StartAsync(this.folder);
		OfficeClient utrecht = host.Connect("utrecht");
		OfficeClient amsterdam = host.Connect();
		await utrecht.ShareAsync(OfficeJobTests.Labels, TestContext.Current.CancellationToken);
		byte[] whole = await amsterdam.CreateAsync(IppOperation.UpdateOutputDeviceAttributes, OfficeJobTests.Labels, attributes: OfficeClient.CreatePrinterAttributes());
		int start = whole.AsSpan().IndexOf("document-format-supported"u8);
		Random random = new Random(5101);
		int taken = 0;

		for (int round = 0; round < 300; round++)
		{
			byte[] broken = [.. whole];
			broken[random.Next(start, broken.Length)] = (byte)random.Next(256);
			broken[random.Next(start, broken.Length)] = (byte)random.Next(256);

			// Act
			OfficeAnswer answer = await amsterdam.SendAsync(broken, OfficeJobTests.Labels, TestContext.Current.CancellationToken);
			OfficeAnswer described = await amsterdam.SendAsync(IppOperation.GetPrinterAttributes, OfficeJobTests.Labels, cancellationToken: TestContext.Current.CancellationToken);
			IReadOnlyList<PrinterInfo> printers = await host.Catalog.GetPrintersAsync(TestContext.Current.CancellationToken);

			// Assert
			Assert.True((int)answer.HttpStatus is 200 or 400, $"round {round} gave {answer.HttpStatus}: {Convert.ToHexString(broken)}");
			Assert.True((int)described.HttpStatus == 200, $"round {round} can't be described: {Convert.ToHexString(broken)}");
			Assert.True(printers.Count(printer => printer.Id.StartsWith("cloud:", StringComparison.Ordinal)) == 2, $"round {round} hides the others: {Convert.ToHexString(broken)}");
			taken += answer.Status == IppStatusCode.SuccessfulOk ? 1 : 0;
		}

		Assert.InRange(taken, 30, 300);
		Assert.DoesNotContain(host.Log.Entries, entry => entry.Level >= Microsoft.Extensions.Logging.LogLevel.Error);
	}

	[Fact]
	public async Task GivenAJobHeldUpWhenItsOfficeConnectsAgainThenTheReasonStaysUntilItsStateChanges()
	{
		// Arrange
		await using CloudTestHost host = await CloudTestHost.StartAsync(this.folder);
		OfficeClient office = host.Connect();
		await office.ShareAsync(OfficeJobTests.Labels, TestContext.Current.CancellationToken);
		IPrintJob job = await host.PrintAsync(cancellationToken: TestContext.Current.CancellationToken);
		await office.TakeAsync(OfficeJobTests.Labels, 1, TestContext.Current.CancellationToken);

		await office.SendAsync
		(
			IppOperation.UpdateJobStatus,
			OfficeJobTests.Labels,
			OfficeClient.Job(1),
			new IppAttributeSet()
				.Add(Tag.Enum, "output-device-job-state", 6)
				.Add(Tag.Keyword, "output-device-job-state-reasons", "media-empty")
				.Add(Tag.TextWithoutLanguage, "output-device-job-state-message", "Out of paper"),
			cancellationToken: TestContext.Current.CancellationToken
		);

		PrintJobStatus before = await job.GetStatusAsync(TestContext.Current.CancellationToken);

		// Act
		await OfficeJobTests.UpdateActiveAsync(office, state: 6);
		PrintJobStatus same = await job.GetStatusAsync(TestContext.Current.CancellationToken);
		await OfficeJobTests.UpdateActiveAsync(office, state: 5);
		PrintJobStatus changed = await job.GetStatusAsync(TestContext.Current.CancellationToken);

		// Assert
		Assert.Equal("Out of paper", before.StateMessage);
		Assert.Equal("Out of paper", same.StateMessage);
		Assert.Equal(before.StateReasons, same.StateReasons);
		Assert.Equal(PrintJobState.Processing, changed.State);
		Assert.Null(changed.StateMessage);
	}

	/// <inheritdoc/>
	public void Dispose()
	{
		this.folder.Dispose();
	}

	private int CountFiles(string pattern)
	{
		return Directory.GetFiles(this.folder.Path, pattern, SearchOption.AllDirectories).Length;
	}

	private static Task<OfficeAnswer> UpdateActiveAsync(OfficeClient office, int state)
	{
		return office.SendAsync
		(
			IppOperation.UpdateActiveJobs,
			OfficeJobTests.Labels,
			new IppAttributeSet().Add(Tag.Integer, "job-ids", 1).Add(Tag.Enum, "output-device-job-states", state),
			cancellationToken: TestContext.Current.CancellationToken
		);
	}
}
