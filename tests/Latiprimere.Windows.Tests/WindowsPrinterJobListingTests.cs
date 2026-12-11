using Latiprimere.Ipp;
using Latiprimere.Ipp.Testing.Builders;
using Latiprimere.Ipp.Testing.Fakes;
using Latiprimere.Testing.Fakes;
using Latiprimere.Windows.DirectIpp;
using Latiprimere.Windows.Interop;
using Latiprimere.Windows.Spooler;
using Latiprimere.Windows.Tests.Builders;
using Latiprimere.Windows.Tests.Fakes;
using Microsoft.Extensions.Logging;
using SharpIpp.Protocol.Models;
using Xunit;

namespace Latiprimere.Windows.Tests;

/// <summary>
/// Listing a Windows queue's jobs: the spooler's, and its IPP printer's with the route on (ADR 0070).
/// </summary>
public sealed class WindowsPrinterJobListingTests : IDisposable
{
	private const string PrinterName = "Office";                                          // The queue's name
	private const string PortName = "http://printer.local:631/ipp/print";                  // A queue added by URL
	private static readonly Uri PrinterUri = new Uri("ipp://printer.local:631/ipp/print"); // Its IPP printer

	private static readonly DateTimeOffset Morning = new DateTimeOffset(2026, 12, 7, 9, 0, 0, TimeSpan.Zero); // A job's time

	private readonly FakeWinSpool spool = new FakeWinSpool();      // The spooler
	private readonly FakeIppClient client = new FakeIppClient();   // The queue's IPP printer
	private readonly RecordingLogger logger = new RecordingLogger(); // What the printer logs
	private WindowsIppRoute? route;                                  // The route, when on

	/// <summary>
	/// Releases the route and the fake IPP client.
	/// </summary>
	public void Dispose()
	{
		this.route?.Dispose();
		this.client.Dispose();
	}

	[Fact]
	public async Task GivenSpooledJobsWhenGetJobsThenDescribesTheUnfinishedInQueueOrder()
	{
		// Arrange
		this.spool.SetJob(9, WindowsPrinterJobListingTests.Spooled(9, 2, JobStatusFlags.Spooling, "Report", "bob", WindowsPrinterJobListingTests.Morning.AddMinutes(1)));
		this.spool.SetJob(8, WindowsPrinterJobListingTests.Spooled(8, 1, JobStatusFlags.Printing, "Invoice", "alice", WindowsPrinterJobListingTests.Morning));
		this.spool.SetJob(7, WindowsPrinterJobListingTests.Spooled(7, 3, JobStatusFlags.Printed, "Old", "alice", WindowsPrinterJobListingTests.Morning.AddMinutes(-5)));
		WindowsPrinter printer = this.CreatePrinter(withRoute: false);

		// Act
		IReadOnlyList<PrintJobInfo> jobs = await printer.GetJobsAsync(cancellationToken: TestContext.Current.CancellationToken);

		// Assert
		Assert.Equal(["8", "9"], jobs.Select(job => job.JobId));
		PrintJobInfo first = jobs[0];
		Assert.Equal("windows:Office", first.PrinterId);
		Assert.Equal("Invoice", first.Name);
		Assert.Equal("alice", first.UserName);
		Assert.Equal(WindowsPrinterJobListingTests.Morning, first.SubmittedAt);
		Assert.Equal(PrintJobState.Processing, first.Status.State);
		Assert.Equal(PrintJobQuery.MaximumLimit, this.spool.LastEnumerateJobsCount);
	}

	[Fact]
	public async Task GivenPrintedJobsKeptWhenGetJobsIncludingFinishedThenTheyFollowNewestFirst()
	{
		// Arrange — a queue that keeps printed documents
		this.spool.SetJob(1, WindowsPrinterJobListingTests.Spooled(1, 1, JobStatusFlags.Printed, "First", "alice", WindowsPrinterJobListingTests.Morning));
		this.spool.SetJob(2, WindowsPrinterJobListingTests.Spooled(2, 2, JobStatusFlags.Printed, "Second", "alice", WindowsPrinterJobListingTests.Morning.AddMinutes(1)));
		this.spool.SetJob(3, WindowsPrinterJobListingTests.Spooled(3, 3, JobStatusFlags.Spooling, "Third", "alice", WindowsPrinterJobListingTests.Morning.AddMinutes(2)));
		WindowsPrinter printer = this.CreatePrinter(withRoute: false);

		// Act
		IReadOnlyList<PrintJobInfo> jobs = await printer.GetJobsAsync
		(
			new PrintJobQuery { IncludeFinished = true },
			TestContext.Current.CancellationToken
		);

		// Assert
		Assert.Equal(["3", "2", "1"], jobs.Select(job => job.JobId));
		Assert.Equal(PrintJobState.Completed, jobs[1].Status.State);
	}

	[Fact]
	public async Task GivenOnlyOwnJobsWhenGetJobsThenListsTheSignedInUsersAlone()
	{
		// Arrange
		string me = Environment.UserName;
		this.spool.SetJob(1, WindowsPrinterJobListingTests.Spooled(1, 1, JobStatusFlags.Spooling, "Mine", me.ToUpperInvariant(), submitted: null));
		this.spool.SetJob(2, WindowsPrinterJobListingTests.Spooled(2, 2, JobStatusFlags.Spooling, "Theirs", me + "-not", submitted: null));
		WindowsPrinter printer = this.CreatePrinter(withRoute: false);

		// Act
		IReadOnlyList<PrintJobInfo> jobs = await printer.GetJobsAsync
		(
			new PrintJobQuery { OnlyOwnJobs = true },
			TestContext.Current.CancellationToken
		);

		// Assert
		Assert.Equal("1", Assert.Single(jobs).JobId);
	}

	[Fact]
	public async Task GivenMoreJobsThanTheLimitWhenGetJobsThenListsTheFirstOnes()
	{
		// Arrange
		for (int number = 1; number <= 5; number++)
		{
			this.spool.SetJob(number, WindowsPrinterJobListingTests.Spooled(number, number, JobStatusFlags.Spooling, "Job", "alice", submitted: null));
		}

		WindowsPrinter printer = this.CreatePrinter(withRoute: false);

		// Act
		IReadOnlyList<PrintJobInfo> jobs = await printer.GetJobsAsync
		(
			new PrintJobQuery { Limit = 2 },
			TestContext.Current.CancellationToken
		);

		// Assert
		Assert.Equal(["1", "2"], jobs.Select(job => job.JobId));
	}

	[Fact]
	public async Task GivenEmptyNamesWhenGetJobsThenTheyAreNull()
	{
		// Arrange
		this.spool.SetJob(4, WindowsPrinterJobListingTests.Spooled(4, 1, JobStatusFlags.None, name: "", user: null, submitted: null));
		WindowsPrinter printer = this.CreatePrinter(withRoute: false);

		// Act
		PrintJobInfo job = Assert.Single(await printer.GetJobsAsync(cancellationToken: TestContext.Current.CancellationToken));

		// Assert
		Assert.Null(job.Name);
		Assert.Null(job.UserName);
		Assert.Null(job.SubmittedAt);
	}

	[Fact]
	public async Task GivenRouteOnWhenGetJobsThenTheIppPrintersJobsFollowTheSpoolersWithTheirOwnIds()
	{
		// Arrange
		this.AddIppPrinter();
		this.spool.SetJob(5, WindowsPrinterJobListingTests.Spooled(5, 1, JobStatusFlags.Spooling, "Raw", "alice", submitted: null));
		this.client.UnfinishedJobs = [WindowsPrinterJobListingTests.Sent(77, JobState.Processing, "Invoice.pdf")];
		WindowsPrinter printer = this.CreatePrinter();

		// Act
		IReadOnlyList<PrintJobInfo> jobs = await printer.GetJobsAsync(cancellationToken: TestContext.Current.CancellationToken);

		// Assert
		Assert.Equal(["5", "ipp:77"], jobs.Select(job => job.JobId));
		Assert.Equal("windows:Office", jobs[1].PrinterId);
		Assert.Equal("Invoice.pdf", jobs[1].Name);
		Assert.Equal(WindowsPrinterJobListingTests.PrinterUri, this.client.GetJobsRequests[0].OperationAttributes?.PrinterUri?.Value);
	}

	[Fact]
	public async Task GivenRouteOnWhenAJobListedFromTheIppPrinterIsLookedUpThenItIsFound()
	{
		// Arrange
		this.AddIppPrinter();
		this.client.UnfinishedJobs = [WindowsPrinterJobListingTests.Sent(77, JobState.Pending, "Invoice.pdf")];
		this.client.JobAttributes = new JobDescriptionAttributes { JobState = new IppValue<JobState>(JobState.Pending) };
		WindowsPrinter printer = this.CreatePrinter();
		PrintJobInfo listed = Assert.Single(await printer.GetJobsAsync(cancellationToken: TestContext.Current.CancellationToken));

		// Act
		IPrintJob? job = await printer.GetJobAsync(listed.JobId, TestContext.Current.CancellationToken);

		// Assert
		Assert.NotNull(job);
		Assert.Equal("ipp:77", job.Id);
	}

	[Fact]
	public async Task GivenFinishedJobsFromBothWhenGetJobsThenTheyArePutTogetherNewestSubmittedFirst()
	{
		// Arrange
		this.AddIppPrinter();
		this.spool.SetJob(1, WindowsPrinterJobListingTests.Spooled(1, 1, JobStatusFlags.Printed, "Spooled", "alice", WindowsPrinterJobListingTests.Morning));
		this.client.FinishedJobs =
		[
			WindowsPrinterJobListingTests.Sent(70, JobState.Completed, "Newer", WindowsPrinterJobListingTests.Morning.AddMinutes(1)),
			WindowsPrinterJobListingTests.Sent(60, JobState.Completed, "Older", WindowsPrinterJobListingTests.Morning.AddMinutes(-1))
		];

		WindowsPrinter printer = this.CreatePrinter();

		// Act
		IReadOnlyList<PrintJobInfo> jobs = await printer.GetJobsAsync
		(
			new PrintJobQuery { IncludeFinished = true },
			TestContext.Current.CancellationToken
		);

		// Assert
		Assert.Equal(["ipp:70", "1", "ipp:60"], jobs.Select(job => job.JobId));
	}

	[Fact]
	public async Task GivenIppPrinterUnreachableWhenGetJobsThenListsTheSpoolersAndLogsAWarning()
	{
		// Arrange
		this.AddIppPrinter();
		this.spool.SetJob(5, WindowsPrinterJobListingTests.Spooled(5, 1, JobStatusFlags.Spooling, "Raw", "alice", submitted: null));
		this.client.GetJobsFailureFor = _ => new PrintException("Could not communicate.");
		WindowsPrinter printer = this.CreatePrinter();

		// Act
		IReadOnlyList<PrintJobInfo> jobs = await printer.GetJobsAsync(cancellationToken: TestContext.Current.CancellationToken);

		// Assert
		Assert.Equal("5", Assert.Single(jobs).JobId);
		Assert.Contains(this.logger.Entries, entry => entry.Level == LogLevel.Warning && entry.Message.Contains("couldn't be asked for its jobs", StringComparison.Ordinal));
	}

	[Fact]
	public async Task GivenRouteOffWhenGetJobsThenTheIppPrinterIsNotAsked()
	{
		// Arrange
		this.AddIppPrinter();
		WindowsPrinter printer = this.CreatePrinter(withRoute: false);

		// Act
		await printer.GetJobsAsync(cancellationToken: TestContext.Current.CancellationToken);

		// Assert
		Assert.Empty(this.client.GetJobsRequests);
	}

	[Fact]
	public async Task GivenSpoolerFailsWhenGetJobsThenThrowsItsPrintException()
	{
		// Arrange
		this.spool.JobListFailureToThrow = new PrintException("The printer name is invalid.");
		WindowsPrinter printer = this.CreatePrinter(withRoute: false);

		// Act
		Func<Task> list = () => printer.GetJobsAsync(cancellationToken: TestContext.Current.CancellationToken);

		// Assert
		await Assert.ThrowsAsync<PrintException>(list);
	}

	/// <summary>
	/// Creates the spooler's record of a job.
	/// </summary>
	/// <param name="number">The job ID.</param>
	/// <param name="position">Its position in the queue.</param>
	/// <param name="status">Its status flags.</param>
	/// <param name="name">Its document name.</param>
	/// <param name="user">Its owner.</param>
	/// <param name="submitted">When it was submitted.</param>
	/// <returns>The record.</returns>
	private static WindowsJobRecord Spooled
	(
		int             number,
		int             position,
		JobStatusFlags  status,
		string?         name,
		string?         user,
		DateTimeOffset? submitted
	)
	{
		return new WindowsJobRecord
		{
			JobId        = number,
			Position     = position,
			Status       = status,
			DocumentName = name,
			UserName     = user,
			Submitted    = submitted
		};
	}

	/// <summary>
	/// Creates a job of the queue's IPP printer, as Get-Jobs gives it.
	/// </summary>
	/// <param name="number">The <c>job-id</c>.</param>
	/// <param name="state">The <c>job-state</c>.</param>
	/// <param name="name">The <c>job-name</c>.</param>
	/// <param name="submitted">The <c>date-time-at-creation</c>, or <see langword="null"/>.</param>
	/// <returns>The attributes.</returns>
	private static JobDescriptionAttributes Sent(int number, JobState state, string name, DateTimeOffset? submitted = null)
	{
		return new JobDescriptionAttributes
		{
			JobId              = new IppValue<int>(number),
			JobState           = new IppValue<JobState>(state),
			JobName            = new StringWithLanguage(name),
			DateTimeAtCreation = submitted is { } time ? new IppValue<DateTimeOffset>(time) : null
		};
	}

	/// <summary>
	/// Adds the queue's IPP printer to the fake client, taking PDF.
	/// </summary>
	private void AddIppPrinter()
	{
		this.client.AddPrinter
		(
			WindowsPrinterJobListingTests.PrinterUri,
			new PrinterAttributesBuilder().WithDocumentFormats("application/pdf").Build()
		);
	}

	/// <summary>
	/// Creates the queue under test, added by URL, so it has an IPP printer when the route is on.
	/// </summary>
	/// <param name="withRoute">Whether <c>WindowsOptions.PrintPdfOverIpp</c> is on.</param>
	/// <returns>The printer.</returns>
	private WindowsPrinter CreatePrinter(bool withRoute = true)
	{
		this.spool.AddPrinter(new WindowsPrinterRecord { Name = WindowsPrinterJobListingTests.PrinterName, PortName = WindowsPrinterJobListingTests.PortName });

		WindowsPrintContextBuilder builder = new WindowsPrintContextBuilder()
			.WithSpool(this.spool)
			.WithLogger(this.logger);

		if (withRoute)
		{
			IppPrintContext context = new IppPrintContextBuilder()
				.WithClient(this.client)
				.WithDocumentFormats(IppDocumentFormats.Standard)
				.Build();

			this.route = new WindowsIppRoute(context, []);
			builder.WithIppRoute(this.route);
		}

		PrinterInfo info = new PrinterInfo { Id = "windows:" + WindowsPrinterJobListingTests.PrinterName, Name = WindowsPrinterJobListingTests.PrinterName };

		return new WindowsPrinter(builder.Build(), WindowsPrinterJobListingTests.PrinterName, driverName: null, WindowsPrinterJobListingTests.PortName, info);
	}
}
