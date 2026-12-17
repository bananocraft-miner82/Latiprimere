using System.Diagnostics;
using Latiprimere.Testing.Fakes;
using Latiprimere.Tests.Builders;
using Latiprimere.Tests.Fakes;
using Xunit;

namespace Latiprimere.Tests;

/// <summary>
/// The catalog's spans and metrics (ADR 0065). Each test names its print system uniquely, as tests running at the same
/// time hear each other's telemetry.
/// </summary>
public sealed class CatalogTelemetryTests
{
	[Fact]
	public async Task GivenAListenerWhenAJobIsSubmittedThenItsSpanHasThePrintSystemPrinterFormatAndJob()
	{
		// Arrange
		using TelemetryRecorder recorder = new TelemetryRecorder();
		string system = CatalogTelemetryTests.UniqueName();
		IPrinter printer = await CatalogTelemetryTests.GetPrinterAsync(system, new FakePrinter(new PrinterInfoBuilder().WithId("office").Build()));
		using MemoryStream document = new MemoryStream([0x25, 0x50, 0x44, 0x46]);

		// Act
		IPrintJob job = await printer.SubmitAsync(PrintContent.FromPdf(document), PrintOptions.Default, TestContext.Current.CancellationToken);

		// Assert
		Activity span = Assert.Single(recorder.FindSpans("latiprimere.job.submit", "latiprimere.print_system", system));
		Assert.Equal("office", span.GetTagItem("latiprimere.printer.id"));
		Assert.Equal("pdf", span.GetTagItem("latiprimere.document.format"));
		Assert.Equal(job.Id, span.GetTagItem("latiprimere.job.id"));
		Assert.Equal(ActivityStatusCode.Unset, span.Status);
		Assert.Null(span.GetTagItem("error.type"));
	}

	[Fact]
	public async Task GivenAListenerWhenAJobIsSubmittedThenItsDurationIsRecordedWithoutAnErrorType()
	{
		// Arrange
		using TelemetryRecorder recorder = new TelemetryRecorder();
		string system = CatalogTelemetryTests.UniqueName();
		IPrinter printer = await CatalogTelemetryTests.GetPrinterAsync(system, new FakePrinter(new PrinterInfoBuilder().WithId("office").Build()));

		// Act
		await printer.SubmitAsync(PrintContent.FromText("Hello"), PrintOptions.Default, TestContext.Current.CancellationToken);

		// Assert
		RecordedMeasurement duration = Assert.Single(recorder.FindMeasurements("latiprimere.job.submit.duration", "latiprimere.print_system", system));
		Assert.Equal("text", duration.Tags["latiprimere.document.format"]);
		Assert.False(duration.Tags.ContainsKey("error.type"));
		Assert.True(duration.Value >= 0);
	}

	[Fact]
	public async Task GivenASettingThePrinterDoesntApplyWhenSubmittedThenTheSpanAndDurationRecordTheFailure()
	{
		// Arrange
		using TelemetryRecorder recorder = new TelemetryRecorder();
		string system = CatalogTelemetryTests.UniqueName();
		FakePrinter adapterPrinter = new FakePrinter(new PrinterInfoBuilder().WithId("office").Build()) { AppliedOptions = PrintOptionKinds.JobName };
		IPrinter printer = await CatalogTelemetryTests.GetPrinterAsync(system, adapterPrinter);

		// Act
		Func<Task> submit = () => printer.SubmitAsync(PrintContent.FromText("Hello"), new PrintOptions { Copies = 2 }, TestContext.Current.CancellationToken);

		// Assert
		await Assert.ThrowsAsync<NotSupportedException>(submit);
		Activity span = Assert.Single(recorder.FindSpans("latiprimere.job.submit", "latiprimere.print_system", system));
		Assert.Equal(ActivityStatusCode.Error, span.Status);
		Assert.Null(span.StatusDescription);
		Assert.Equal("System.NotSupportedException", span.GetTagItem("error.type"));
		ActivityEvent exceptionEvent = Assert.Single(span.Events, spanEvent => spanEvent.Name == "exception");
		Assert.Equal([new KeyValuePair<string, object?>("exception.type", "System.NotSupportedException")], exceptionEvent.Tags);
		RecordedMeasurement duration = Assert.Single(recorder.FindMeasurements("latiprimere.job.submit.duration", "latiprimere.print_system", system));
		Assert.Equal("System.NotSupportedException", duration.Tags["error.type"]);
	}

	[Fact]
	public async Task GivenAJobsNameWhenSubmittedThenNoTagOrEventHoldsIt()
	{
		// Arrange — what an application gives in a job beyond its format is never recorded
		using TelemetryRecorder recorder = new TelemetryRecorder();
		string system = CatalogTelemetryTests.UniqueName();
		IPrinter printer = await CatalogTelemetryTests.GetPrinterAsync(system, new FakePrinter(new PrinterInfoBuilder().WithId("office").Build()));
		PrintOptions options = new PrintOptions { JobName = "Payslip for Ann Example" };

		// Act
		await printer.SubmitAsync(PrintContent.FromText("Salary: 1,000"), options, TestContext.Current.CancellationToken);

		// Assert
		Activity span = Assert.Single(recorder.FindSpans("latiprimere.job.submit", "latiprimere.print_system", system));
		IEnumerable<object?> values = span.TagObjects.Select(tag => tag.Value)
			.Concat(span.Events.SelectMany(spanEvent => spanEvent.Tags.Select(tag => tag.Value)));
		Assert.DoesNotContain(values, value => value is string text && (text.Contains("Payslip", StringComparison.Ordinal) || text.Contains("Salary", StringComparison.Ordinal)));
	}

	[Fact]
	public async Task GivenAFinishedJobWhenItsStatusIsReadTwiceThenItIsCountedOnce()
	{
		// Arrange — the fake printer's jobs have completed already
		using TelemetryRecorder recorder = new TelemetryRecorder();
		string system = CatalogTelemetryTests.UniqueName();
		IPrinter printer = await CatalogTelemetryTests.GetPrinterAsync(system, new FakePrinter(new PrinterInfoBuilder().WithId("office").Build()));
		IPrintJob job = await printer.SubmitAsync(PrintContent.FromText("Hello"), PrintOptions.Default, TestContext.Current.CancellationToken);

		// Act
		await job.GetStatusAsync(TestContext.Current.CancellationToken);
		await job.GetStatusAsync(TestContext.Current.CancellationToken);

		// Assert
		RecordedMeasurement finished = Assert.Single(recorder.FindMeasurements("latiprimere.job.finished", "latiprimere.print_system", system));
		Assert.Equal(1, finished.Value);
		Assert.Equal("completed", finished.Tags["latiprimere.job.state"]);
	}

	[Fact]
	public async Task GivenAJobThatIsntFinishedWhenItsStatusIsReadThenItIsntCounted()
	{
		// Arrange
		using TelemetryRecorder recorder = new TelemetryRecorder();
		string system = CatalogTelemetryTests.UniqueName();
		FakePrintJob adapterJob = new FakePrintJob(new PrintJobStatusBuilder().WithState(PrintJobState.Processing).Build());
		IPrintJob job = CatalogPrintJob.Wrap(adapterJob, system, isCountedWhenFinished: true);

		// Act
		await job.GetStatusAsync(TestContext.Current.CancellationToken);

		// Assert
		Assert.Empty(recorder.FindMeasurements("latiprimere.job.finished", "latiprimere.print_system", system));
	}

	[Fact]
	public async Task GivenAFinishedJobLookedUpByItsIdTwiceWhenItsStatusIsReadThenItIsntCounted()
	{
		// Arrange — a web app following a job by its ID looks it up afresh each time, so it would count it each time
		using TelemetryRecorder recorder = new TelemetryRecorder();
		string system = CatalogTelemetryTests.UniqueName();
		PrintJobStatus completed = new PrintJobStatusBuilder().WithState(PrintJobState.Completed).Build();
		IPrintJob firstLookup = CatalogPrintJob.Wrap(new FakePrintJob(completed), system, isCountedWhenFinished: false);
		IPrintJob secondLookup = CatalogPrintJob.Wrap(new FakePrintJob(completed), system, isCountedWhenFinished: false);

		// Act
		await firstLookup.GetStatusAsync(TestContext.Current.CancellationToken);
		await secondLookup.GetStatusAsync(TestContext.Current.CancellationToken);

		// Assert
		Assert.Empty(recorder.FindMeasurements("latiprimere.job.finished", "latiprimere.print_system", system));
	}

	[Fact]
	public async Task GivenAJobWatchedToItsEndWhenFollowedThenItIsCountedOnce()
	{
		// Arrange
		using TelemetryRecorder recorder = new TelemetryRecorder();
		string system = CatalogTelemetryTests.UniqueName();
		FakePrintJob adapterJob = new FakePrintJob
		(
			new PrintJobStatusBuilder().WithState(PrintJobState.Processing).Build(),
			new PrintJobStatusBuilder().WithState(PrintJobState.Aborted).Build()
		);

		IPrintJob job = CatalogPrintJob.Wrap(adapterJob, system, isCountedWhenFinished: true);

		// Act
		await foreach (PrintJobStatus status in job.WatchStatusAsync(TimeSpan.FromMilliseconds(1), TestContext.Current.CancellationToken))
		{
			_ = status;
		}

		// Assert
		RecordedMeasurement finished = Assert.Single(recorder.FindMeasurements("latiprimere.job.finished", "latiprimere.print_system", system));
		Assert.Equal("aborted", finished.Tags["latiprimere.job.state"]);
	}

	[Fact]
	public async Task GivenAJobWhenCancelledThenItsSpanSaysWhetherItWasInTime()
	{
		// Arrange
		using TelemetryRecorder recorder = new TelemetryRecorder();
		string system = CatalogTelemetryTests.UniqueName();
		FakePrintJob adapterJob = new FakePrintJob(new PrintJobStatusBuilder().WithState(PrintJobState.Processing).Build()) { PrinterId = "office" };
		IPrintJob job = CatalogPrintJob.Wrap(adapterJob, system, isCountedWhenFinished: false);

		// Act
		bool isCanceled = await job.CancelAsync(TestContext.Current.CancellationToken);

		// Assert
		Activity span = Assert.Single(recorder.FindSpans("latiprimere.job.cancel", "latiprimere.print_system", system));
		Assert.Equal((isCanceled, "office", job.Id), ((bool?)span.GetTagItem("latiprimere.job.canceled"), span.GetTagItem("latiprimere.printer.id"), span.GetTagItem("latiprimere.job.id")));
	}

	[Fact]
	public async Task GivenAJobWhenHeldReleasedRestartedAndReorderedThenEachIsForwardedInASpanOfItsOwn()
	{
		// Arrange
		using TelemetryRecorder recorder = new TelemetryRecorder();
		string system = CatalogTelemetryTests.UniqueName();
		FakePrintJob adapterJob = new FakePrintJob(new PrintJobStatusBuilder().WithState(PrintJobState.Pending).Build()) { PrinterId = "office" };
		IPrintJob job = CatalogPrintJob.Wrap(adapterJob, system, isCountedWhenFinished: false);

		// Act
		await job.HoldAsync(TestContext.Current.CancellationToken);
		await job.SetPriorityAsync(70, TestContext.Current.CancellationToken);
		await job.ReleaseAsync(TestContext.Current.CancellationToken);
		await job.RestartAsync(TestContext.Current.CancellationToken);

		// Assert
		Assert.Equal(["hold", "priority 70", "release", "restart"], adapterJob.Changes);

		foreach (string name in new[] { "latiprimere.job.hold", "latiprimere.job.set_priority", "latiprimere.job.release", "latiprimere.job.restart" })
		{
			Activity span = Assert.Single(recorder.FindSpans(name, "latiprimere.print_system", system));
			Assert.Equal((true, "office", job.Id), ((bool?)span.GetTagItem("latiprimere.job.changed"), span.GetTagItem("latiprimere.printer.id"), span.GetTagItem("latiprimere.job.id")));
		}
	}

	[Fact]
	public async Task GivenAPrintSystemThatCantHoldJobsWhenHeldThenItsSpanRecordsTheFailureAndItIsThrownOn()
	{
		// Arrange
		using TelemetryRecorder recorder = new TelemetryRecorder();
		string system = CatalogTelemetryTests.UniqueName();

		FakePrintJob adapterJob = new FakePrintJob(new PrintJobStatusBuilder().WithState(PrintJobState.Pending).Build())
		{
			ChangeFailure = new NotSupportedException("No holding here.")
		};

		IPrintJob job = CatalogPrintJob.Wrap(adapterJob, system, isCountedWhenFinished: false);

		// Act
		Func<Task> hold = () => job.HoldAsync(TestContext.Current.CancellationToken);

		// Assert
		await Assert.ThrowsAsync<NotSupportedException>(hold);
		Activity span = Assert.Single(recorder.FindSpans("latiprimere.job.hold", "latiprimere.print_system", system));
		Assert.Equal(ActivityStatusCode.Error, span.Status);
	}

	[Fact]
	public async Task GivenAFinishedJobRestartedWhenItFinishesAgainThenThatEndIsCountedToo()
	{
		// Arrange
		using TelemetryRecorder recorder = new TelemetryRecorder();
		string system = CatalogTelemetryTests.UniqueName();
		FakePrintJob adapterJob = new FakePrintJob(new PrintJobStatusBuilder().WithState(PrintJobState.Completed).Build());
		IPrintJob job = CatalogPrintJob.Wrap(adapterJob, system, isCountedWhenFinished: true);
		await job.GetStatusAsync(TestContext.Current.CancellationToken);

		// Act
		await job.RestartAsync(TestContext.Current.CancellationToken);
		await job.GetStatusAsync(TestContext.Current.CancellationToken);

		// Assert
		Assert.Equal(2, recorder.FindMeasurements("latiprimere.job.finished", "latiprimere.print_system", system).Count);
	}

	[Fact]
	public async Task GivenAFinalStateReadBeforeARestartWhenItsAnswerComesAfterThenItIsntCountedAsTheRestartsEnd()
	{
		// Arrange: counted once; then a read of that same end is answered only after the restart is accepted
		using TelemetryRecorder recorder = new TelemetryRecorder();
		string system = CatalogTelemetryTests.UniqueName();
		FakePrintJob adapterJob = new FakePrintJob(new PrintJobStatusBuilder().WithState(PrintJobState.Completed).Build());
		IPrintJob job = CatalogPrintJob.Wrap(adapterJob, system, isCountedWhenFinished: true);
		await job.GetStatusAsync(TestContext.Current.CancellationToken);
		TaskCompletionSource answer = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
		adapterJob.StatusAnswerGate = answer.Task;

		// Act
		Task<PrintJobStatus> staleRead = job.GetStatusAsync(TestContext.Current.CancellationToken);
		await job.RestartAsync(TestContext.Current.CancellationToken);
		answer.SetResult();
		await staleRead;
		int countedBeforeTheRestartEnds = recorder.FindMeasurements("latiprimere.job.finished", "latiprimere.print_system", system).Count;
		adapterJob.StatusAnswerGate = null;
		await job.GetStatusAsync(TestContext.Current.CancellationToken);

		// Assert: the first end once; the restart's end once it's read after it
		Assert.Equal(1, countedBeforeTheRestartEnds);
		Assert.Equal(2, recorder.FindMeasurements("latiprimere.job.finished", "latiprimere.print_system", system).Count);
	}

	[Theory]
	[InlineData(0)]
	[InlineData(101)]
	public async Task GivenPriorityOutOfRangeWhenSetThroughTheCatalogThenThrowsWithoutAskingThePrintSystem(int priority)
	{
		// Arrange (provided by InlineData above)
		FakePrintJob adapterJob = new FakePrintJob(new PrintJobStatusBuilder().WithState(PrintJobState.Pending).Build());
		IPrintJob job = CatalogPrintJob.Wrap(adapterJob, CatalogTelemetryTests.UniqueName(), isCountedWhenFinished: false);

		// Act
		Func<Task> setPriority = () => job.SetPriorityAsync(priority, TestContext.Current.CancellationToken);

		// Assert
		await Assert.ThrowsAsync<ArgumentOutOfRangeException>(setPriority);
		Assert.Empty(adapterJob.Changes);
	}

	[Fact]
	public async Task GivenAListenerWhenCapabilitiesAreReadThenTheyHaveASpan()
	{
		// Arrange
		using TelemetryRecorder recorder = new TelemetryRecorder();
		string system = CatalogTelemetryTests.UniqueName();
		IPrinter printer = await CatalogTelemetryTests.GetPrinterAsync(system, new FakePrinter(new PrinterInfoBuilder().WithId("office").Build()));

		// Act
		await printer.GetCapabilitiesAsync(TestContext.Current.CancellationToken);

		// Assert
		Activity span = Assert.Single(recorder.FindSpans("latiprimere.printer.get_capabilities", "latiprimere.print_system", system));
		Assert.Equal("office", span.GetTagItem("latiprimere.printer.id"));
	}

	[Fact]
	public async Task GivenAListenerWhenJobsAreListedThenTheirSpanCountsThemWithoutNamesOrUsers()
	{
		// Arrange
		using TelemetryRecorder recorder = new TelemetryRecorder();
		string system = CatalogTelemetryTests.UniqueName();
		FakePrinter adapterPrinter = new FakePrinter(new PrinterInfoBuilder().WithId("office").Build())
		{
			Jobs =
			[
				CatalogTelemetryTests.ListedJob("1", "Payroll for Ann", "ann"),
				CatalogTelemetryTests.ListedJob("2", "Payroll for Bob", "bob")
			]
		};

		IPrinter printer = await CatalogTelemetryTests.GetPrinterAsync(system, adapterPrinter);

		// Act
		await printer.GetJobsAsync(cancellationToken: TestContext.Current.CancellationToken);

		// Assert — a trace mustn't record what the jobs are called or who sent them (ADR 0070)
		Activity span = Assert.Single(recorder.FindSpans("latiprimere.printer.get_jobs", "latiprimere.print_system", system));
		Assert.Equal("office", span.GetTagItem("latiprimere.printer.id"));
		Assert.Equal(2, span.GetTagItem("latiprimere.job.count"));
		Assert.DoesNotContain(span.TagObjects, tag => tag.Value is string text && (text.Contains("Payroll", StringComparison.Ordinal) || text is "ann" or "bob"));
		Assert.Empty(recorder.FindMeasurements("latiprimere.job.submit.duration", "latiprimere.print_system", system));
	}

	[Fact]
	public async Task GivenAListenerWhenListingJobsFailsThenTheSpanRecordsTheFailure()
	{
		// Arrange
		using TelemetryRecorder recorder = new TelemetryRecorder();
		string system = CatalogTelemetryTests.UniqueName();
		FakePrinter adapterPrinter = new FakePrinter(new PrinterInfoBuilder().WithId("office").Build())
		{
			JobsFailureToThrow = new PrintException("Unreachable.")
		};

		IPrinter printer = await CatalogTelemetryTests.GetPrinterAsync(system, adapterPrinter);

		// Act
		await Assert.ThrowsAsync<PrintException>(() => printer.GetJobsAsync(cancellationToken: TestContext.Current.CancellationToken));

		// Assert
		Activity span = Assert.Single(recorder.FindSpans("latiprimere.printer.get_jobs", "latiprimere.print_system", system));
		Assert.Equal(ActivityStatusCode.Error, span.Status);
		Assert.Equal(typeof(PrintException).FullName, span.GetTagItem("error.type"));
		Assert.Null(span.GetTagItem("latiprimere.job.count"));
	}

	[Fact]
	public async Task GivenAListenerWhenAPrinterIsFoundThenTheLookupsSpanNamesItsPrintSystem()
	{
		// Arrange
		using TelemetryRecorder recorder = new TelemetryRecorder();
		string system = CatalogTelemetryTests.UniqueName();
		PrinterCatalog catalog = new PrinterCatalog([new FakePrintSystem(system, isSupported: true, new FakePrinter(new PrinterInfoBuilder().WithId(system + ":office").Build()))]);

		// Act
		await catalog.GetPrinterAsync(system + ":office", TestContext.Current.CancellationToken);

		// Assert
		Activity span = Assert.Single(recorder.FindSpans("latiprimere.catalog.get_printer", "latiprimere.printer.id", system + ":office"));
		Assert.Equal(system, span.GetTagItem("latiprimere.print_system"));
	}

	[Theory]
	[InlineData("ipp:ipps://alice:s3cret@printer.local:443/ipp/print", "ipp:ipps://printer.local:443/ipp/print")]
	[InlineData("ipp:ipp://alice@10.0.0.5/ipp/print?x=a@b", "ipp:ipp://10.0.0.5/ipp/print?x=a@b")]
	[InlineData("socket://user:p@ss@10.0.0.7:9100", "socket://10.0.0.7:9100")]
	[InlineData("ipp:ipps://printer.local/ipp/print", "ipp:ipps://printer.local/ipp/print")]
	[InlineData("windows:Office@Floor 2", "windows:Office@Floor 2")]
	public async Task GivenAnIdWithCredentialsWhenLookedUpThenTheSpanLeavesThemOut(string printerId, string recorded)
	{
		// Arrange — the lookup is refused, as no print system has the printer, after its span has started (provided by
		// InlineData above)
		using TelemetryRecorder recorder = new TelemetryRecorder();
		string system = CatalogTelemetryTests.UniqueName();
		PrinterCatalog catalog = new PrinterCatalog([new FakePrintSystem(system, isSupported: true)]);

		// Act
		await Assert.ThrowsAnyAsync<Exception>(() => catalog.GetPrinterAsync(printerId, TestContext.Current.CancellationToken));

		// Assert
		Assert.NotEmpty(recorder.FindSpans("latiprimere.catalog.get_printer", "latiprimere.printer.id", recorded));
		Assert.DoesNotContain(recorder.Spans, span => (span.GetTagItem("latiprimere.printer.id") as string)?.Contains("alice", StringComparison.Ordinal) == true);
	}

	[Fact]
	public async Task GivenADefaultPrinterWhoseIdHasCredentialsWhenFoundThenTheSpanLeavesThemOut()
	{
		// Arrange — a print system of an application's own, as Latiprimere's never give an ID with credentials
		using TelemetryRecorder recorder = new TelemetryRecorder();
		string system = CatalogTelemetryTests.UniqueName();
		FakePrinter printer = new FakePrinter(new PrinterInfoBuilder().WithId(system + ":ipps://alice:s3cret@printer.local/ipp/print").AsDefault().Build());
		PrinterCatalog catalog = new PrinterCatalog([new FakePrintSystem(system, isSupported: true, printer)]);

		// Act
		await catalog.GetDefaultPrinterAsync(TestContext.Current.CancellationToken);

		// Assert
		Activity span = Assert.Single(recorder.FindSpans("latiprimere.catalog.get_printer", "latiprimere.print_system", system));
		Assert.Equal(system + ":ipps://printer.local/ipp/print", span.GetTagItem("latiprimere.printer.id"));
	}

	[Fact]
	public async Task GivenAFailingPrintSystemWhenPrintersAreListedThenItIsCountedAndAnEventOnTheListsSpan()
	{
		// Arrange
		using TelemetryRecorder recorder = new TelemetryRecorder();
		string failing = CatalogTelemetryTests.UniqueName();
		PrinterCatalog catalog = new PrinterCatalog(
		[
			new FakePrintSystem(failing, isSupported: true) { FailureToThrow = new PrintException("CUPS unreachable.") },
			new FakePrintSystem(CatalogTelemetryTests.UniqueName(), isSupported: true),
		]);

		// Act
		await catalog.GetPrintersAsync(TestContext.Current.CancellationToken);

		// Assert
		RecordedMeasurement skipped = Assert.Single(recorder.FindMeasurements("latiprimere.catalog.print_system.skipped", "latiprimere.print_system", failing));
		Assert.Equal("Latiprimere.PrintException", skipped.Tags["error.type"]);
		Activity span = Assert.Single(recorder.Spans, span => span.OperationName == "latiprimere.catalog.list" && span.Events.Any(spanEvent => CatalogTelemetryTests.IsSkippedEventOf(spanEvent, failing)));
		Assert.Equal(ActivityStatusCode.Unset, span.Status);
	}

	[Fact]
	public async Task GivenEveryPrintSystemFailingWhenPrintersAreListedThenTheListsSpanIsAFailure()
	{
		// Arrange
		using TelemetryRecorder recorder = new TelemetryRecorder();
		string failing = CatalogTelemetryTests.UniqueName();
		PrinterCatalog catalog = new PrinterCatalog([new FakePrintSystem(failing, isSupported: true) { FailureToThrow = new PrintException("CUPS unreachable.") }]);

		// Act
		Func<Task> list = () => catalog.GetPrintersAsync(TestContext.Current.CancellationToken);

		// Assert
		await Assert.ThrowsAsync<PrintException>(list);
		Activity span = Assert.Single(recorder.Spans, span => span.OperationName == "latiprimere.catalog.list" && span.Events.Any(spanEvent => CatalogTelemetryTests.IsSkippedEventOf(spanEvent, failing)));
		Assert.Equal(ActivityStatusCode.Error, span.Status);
	}

	[Fact]
	public async Task GivenAFailureWhoseMessageHoldsAValueWhenListingFailsThenTheMessageIsntRecorded()
	{
		// Arrange — a message repeating a value the application gave, as some vendor option refusals do
		using TelemetryRecorder recorder = new TelemetryRecorder();
		string failing = CatalogTelemetryTests.UniqueName();
		PrintException failure = new PrintException("The vendor option 'ipp:job-password' has the value 'integer:4321x', which isn't a value of that type.");
		PrinterCatalog catalog = new PrinterCatalog([new FakePrintSystem(failing, isSupported: true) { FailureToThrow = failure }]);

		// Act
		Func<Task> list = () => catalog.GetPrintersAsync(TestContext.Current.CancellationToken);

		// Assert
		await Assert.ThrowsAsync<PrintException>(list);
		Activity span = Assert.Single(recorder.Spans, span => span.OperationName == "latiprimere.catalog.list" && span.Events.Any(spanEvent => CatalogTelemetryTests.IsSkippedEventOf(spanEvent, failing)));
		IEnumerable<object?> values = span.TagObjects.Select(tag => tag.Value)
			.Concat(span.Events.SelectMany(spanEvent => spanEvent.Tags.Select(tag => tag.Value)))
			.Append(span.StatusDescription);
		Assert.DoesNotContain(values, value => value is string text && text.Contains("4321", StringComparison.Ordinal));
	}

	[Fact]
	public async Task GivenTheCallerCancelsWhileListingWhenTheSpanEndsThenItIsntAFailure()
	{
		// Arrange — the listing's span is beneath one of the test's own, to find it among other tests'
		using TelemetryRecorder recorder = new TelemetryRecorder();
		TaskCompletionSource neverReleased = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
		FakePrintSystem system = new FakePrintSystem(CatalogTelemetryTests.UniqueName(), isSupported: true) { ListingGate = neverReleased.Task };
		PrinterCatalog catalog = new PrinterCatalog([system]);
		using CancellationTokenSource cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
		using Activity parent = TelemetryRecorder.StartCatalogSpan("test.parent");

		// Act
		Task<IReadOnlyList<PrinterInfo>> listing = catalog.GetPrintersAsync(cancellation.Token);
		await system.ListingStarted.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
		await cancellation.CancelAsync();
		await Assert.ThrowsAnyAsync<OperationCanceledException>(() => listing);

		// Assert
		Activity span = Assert.Single(recorder.Spans, span => span.OperationName == "latiprimere.catalog.list" && span.ParentSpanId == parent.SpanId);
		Assert.Equal(ActivityStatusCode.Unset, span.Status);
		Assert.Equal(true, span.GetTagItem("latiprimere.caller_canceled"));
		Assert.Null(span.GetTagItem("error.type"));
	}

	/// <summary>
	/// Creates a job as a printer lists it.
	/// </summary>
	/// <param name="id">The job's ID.</param>
	/// <param name="name">Its name.</param>
	/// <param name="user">Its user.</param>
	/// <returns>The description.</returns>
	private static PrintJobInfo ListedJob(string id, string name, string user)
	{
		return new PrintJobInfo
		{
			JobId     = id,
			PrinterId = "office",
			Name      = name,
			UserName  = user,
			Status    = new PrintJobStatus { JobId = id, State = PrintJobState.Pending, Timestamp = DateTimeOffset.UnixEpoch }
		};
	}

	/// <summary>
	/// Makes a print system name no other test uses.
	/// </summary>
	/// <returns>The name.</returns>
	private static string UniqueName()
	{
		return "Fake " + Guid.NewGuid().ToString("N");
	}

	/// <summary>
	/// Gets a printer from a catalog with one print system.
	/// </summary>
	/// <param name="system">The print system's name.</param>
	/// <param name="printer">Its one printer.</param>
	/// <returns>The catalog's printer.</returns>
	private static Task<IPrinter> GetPrinterAsync(string system, FakePrinter printer)
	{
		PrinterCatalog catalog = new PrinterCatalog([new FakePrintSystem(system, isSupported: true, printer)]);

		return catalog.GetPrinterAsync(printer.Info.Id, TestContext.Current.CancellationToken);
	}

	/// <summary>
	/// Checks whether a span's event says a print system was skipped.
	/// </summary>
	/// <param name="spanEvent">The event.</param>
	/// <param name="system">The print system's name.</param>
	/// <returns>Whether it does.</returns>
	private static bool IsSkippedEventOf(ActivityEvent spanEvent, string system)
	{
		return spanEvent.Name == "latiprimere.print_system.skipped"
			&& spanEvent.Tags.Any(tag => tag.Key == "latiprimere.print_system" && tag.Value as string == system);
	}
}
