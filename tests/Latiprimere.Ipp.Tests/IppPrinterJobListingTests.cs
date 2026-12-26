using System.Globalization;
using Latiprimere.Ipp.Testing.Builders;
using Latiprimere.Ipp.Testing.Fakes;
using SharpIpp.Models.Requests;
using SharpIpp.Protocol.Models;
using Xunit;

namespace Latiprimere.Ipp.Tests;

/// <summary>
/// Listing a CUPS queue's or network printer's jobs with Get-Jobs (ADR 0070).
/// </summary>
public sealed class IppPrinterJobListingTests
{
	private static readonly Uri PrinterUri = new Uri("ipp://localhost:631/printers/Office"); // Printer under test

	private static readonly DateTimeOffset Morning = new DateTimeOffset(2026, 12, 7, 9, 0, 0, TimeSpan.Zero); // A job's time

	[Fact]
	public async Task GivenUnfinishedJobsWhenGetJobsThenDescribesEachInThePrintersOrder()
	{
		// Arrange
		FakeIppClient client = new FakeIppClient
		{
			UnfinishedJobs =
			[
				IppPrinterJobListingTests.Job(12, JobState.Processing, "Invoice", "alice", IppPrinterJobListingTests.Morning),
				IppPrinterJobListingTests.Job(13, JobState.Pending, "Report", "bob", IppPrinterJobListingTests.Morning.AddMinutes(1))
			]
		};

		IppPrinter printer = IppPrinterJobListingTests.CreatePrinter(client);

		// Act
		IReadOnlyList<PrintJobInfo> jobs = await printer.GetJobsAsync(cancellationToken: TestContext.Current.CancellationToken);

		// Assert
		Assert.Equal(["12", "13"], jobs.Select(job => job.JobId));
		PrintJobInfo first = jobs[0];
		Assert.Equal("cups:Office", first.PrinterId);
		Assert.Equal("Invoice", first.Name);
		Assert.Equal("alice", first.UserName);
		Assert.Equal(IppPrinterJobListingTests.Morning, first.SubmittedAt);
		Assert.Equal(PrintJobState.Processing, first.Status.State);
		Assert.Equal("12", first.Status.JobId);
		Assert.Equal(PrintJobState.Pending, jobs[1].Status.State);
	}

	[Fact]
	public async Task GivenNoQueryWhenGetJobsThenAsksOnceForEveryUsersUnfinishedJobs()
	{
		// Arrange
		FakeIppClient client = new FakeIppClient();
		IppPrinter printer = IppPrinterJobListingTests.CreatePrinter(client);

		// Act
		IReadOnlyList<PrintJobInfo> jobs = await printer.GetJobsAsync(cancellationToken: TestContext.Current.CancellationToken);

		// Assert
		Assert.Empty(jobs);
		GetJobsRequest request = Assert.Single(client.GetJobsRequests);
		GetJobsOperationAttributes? attributes = request.OperationAttributes;
		Assert.Equal(IppPrinterJobListingTests.PrinterUri, attributes?.PrinterUri?.Value);
		Assert.Equal("tester", attributes?.RequestingUserName?.Value);
		Assert.Equal(WhichJobs.NotCompleted.Value, attributes?.WhichJobs?.Value.Value);
		Assert.Null(attributes?.MyJobs);
		Assert.Equal(PrintJobQuery.DefaultLimit, attributes?.Limit?.Value);
		Assert.Contains("job-name", attributes?.RequestedAttributes?.Value ?? []);
		Assert.Contains("job-originating-user-name", attributes?.RequestedAttributes?.Value ?? []);
		Assert.Contains("date-time-at-creation", attributes?.RequestedAttributes?.Value ?? []);
	}

	[Fact]
	public async Task GivenHiddenOrEmptyNamesWhenGetJobsThenTheyAreNull()
	{
		// Arrange — CUPS leaves another user's job name and user out; some printers send them empty
		FakeIppClient client = new FakeIppClient
		{
			UnfinishedJobs =
			[
				IppPrinterJobListingTests.Job(5, JobState.Pending, name: null, user: null, submitted: null),
				IppPrinterJobListingTests.Job(6, JobState.Pending, name: " ", user: "", submitted: null)
			]
		};

		IppPrinter printer = IppPrinterJobListingTests.CreatePrinter(client);

		// Act
		IReadOnlyList<PrintJobInfo> jobs = await printer.GetJobsAsync(cancellationToken: TestContext.Current.CancellationToken);

		// Assert
		Assert.All(jobs, job =>
		{
			Assert.Null(job.Name);
			Assert.Null(job.UserName);
			Assert.Null(job.SubmittedAt);
		});
	}

	[Fact]
	public async Task GivenFinishedJobsAskedForWhenGetJobsThenTheyFollowTheUnfinishedNewestFirst()
	{
		// Arrange — the printer gives its finished jobs oldest first
		FakeIppClient client = new FakeIppClient
		{
			UnfinishedJobs = [IppPrinterJobListingTests.Job(30, JobState.Pending)],
			FinishedJobs =
			[
				IppPrinterJobListingTests.Finished(10, IppPrinterJobListingTests.Morning),
				IppPrinterJobListingTests.Finished(11, IppPrinterJobListingTests.Morning.AddMinutes(5)),
				IppPrinterJobListingTests.Finished(9, IppPrinterJobListingTests.Morning.AddMinutes(10))
			]
		};

		IppPrinter printer = IppPrinterJobListingTests.CreatePrinter(client);

		// Act
		IReadOnlyList<PrintJobInfo> jobs = await printer.GetJobsAsync
		(
			new PrintJobQuery { IncludeFinished = true },
			TestContext.Current.CancellationToken
		);

		// Assert
		Assert.Equal(["30", "9", "11", "10"], jobs.Select(job => job.JobId));
		Assert.Equal(2, client.GetJobsRequests.Count);
		GetJobsOperationAttributes? finished = client.GetJobsRequests[1].OperationAttributes;
		Assert.Equal(WhichJobs.Completed.Value, finished?.WhichJobs?.Value.Value);
		Assert.Equal(PrintJobQuery.MaximumLimit, finished?.Limit?.Value);
	}

	[Fact]
	public async Task GivenFinishedJobsWithoutTimesWhenGetJobsThenNewestJobIdComesFirst()
	{
		// Arrange
		FakeIppClient client = new FakeIppClient
		{
			FinishedJobs =
			[
				IppPrinterJobListingTests.Job(3, JobState.Completed),
				IppPrinterJobListingTests.Job(5, JobState.Canceled),
				IppPrinterJobListingTests.Job(4, JobState.Aborted)
			]
		};

		IppPrinter printer = IppPrinterJobListingTests.CreatePrinter(client);

		// Act
		IReadOnlyList<PrintJobInfo> jobs = await printer.GetJobsAsync
		(
			new PrintJobQuery { IncludeFinished = true },
			TestContext.Current.CancellationToken
		);

		// Assert
		Assert.Equal(["5", "4", "3"], jobs.Select(job => job.JobId));
	}

	[Fact]
	public async Task GivenUnfinishedJobsFillTheLimitWhenGetJobsThenFinishedJobsAreNotAskedFor()
	{
		// Arrange
		FakeIppClient client = new FakeIppClient
		{
			UnfinishedJobs = [IppPrinterJobListingTests.Job(1, JobState.Pending), IppPrinterJobListingTests.Job(2, JobState.Pending)],
			FinishedJobs   = [IppPrinterJobListingTests.Job(0, JobState.Completed)]
		};

		IppPrinter printer = IppPrinterJobListingTests.CreatePrinter(client);

		// Act
		IReadOnlyList<PrintJobInfo> jobs = await printer.GetJobsAsync
		(
			new PrintJobQuery { IncludeFinished = true, Limit = 2 },
			TestContext.Current.CancellationToken
		);

		// Assert
		Assert.Equal(["1", "2"], jobs.Select(job => job.JobId));
		Assert.Single(client.GetJobsRequests);
		Assert.Equal(2, client.GetJobsRequests[0].OperationAttributes?.Limit?.Value);
	}

	[Fact]
	public async Task GivenRoomLeftWhenGetJobsThenFinishedJobsFillWhatTheUnfinishedLeave()
	{
		// Arrange
		FakeIppClient client = new FakeIppClient
		{
			UnfinishedJobs = [IppPrinterJobListingTests.Job(8, JobState.Pending)],
			FinishedJobs   = [IppPrinterJobListingTests.Job(7, JobState.Completed), IppPrinterJobListingTests.Job(6, JobState.Completed)]
		};

		IppPrinter printer = IppPrinterJobListingTests.CreatePrinter(client);

		// Act
		IReadOnlyList<PrintJobInfo> jobs = await printer.GetJobsAsync
		(
			new PrintJobQuery { IncludeFinished = true, Limit = 2 },
			TestContext.Current.CancellationToken
		);

		// Assert
		Assert.Equal(["8", "7"], jobs.Select(job => job.JobId));
	}

	[Fact]
	public async Task GivenPrinterIgnoresTheLimitWhenGetJobsThenListsNoMoreThanIt()
	{
		// Arrange
		FakeIppClient client = new FakeIppClient
		{
			IgnoresJobLimit = true,
			UnfinishedJobs  = Enumerable.Range(1, 5).Select(number => IppPrinterJobListingTests.Job(number, JobState.Pending)).ToArray()
		};

		IppPrinter printer = IppPrinterJobListingTests.CreatePrinter(client);

		// Act
		IReadOnlyList<PrintJobInfo> jobs = await printer.GetJobsAsync
		(
			new PrintJobQuery { Limit = 3 },
			TestContext.Current.CancellationToken
		);

		// Assert
		Assert.Equal(["1", "2", "3"], jobs.Select(job => job.JobId));
	}

	[Fact]
	public async Task GivenOnlyOwnJobsWhenGetJobsThenSendsMyJobs()
	{
		// Arrange
		FakeIppClient client = new FakeIppClient();
		IppPrinter printer = IppPrinterJobListingTests.CreatePrinter(client);

		// Act
		await printer.GetJobsAsync(new PrintJobQuery { OnlyOwnJobs = true }, TestContext.Current.CancellationToken);

		// Assert
		GetJobsRequest request = Assert.Single(client.GetJobsRequests);
		Assert.True(request.OperationAttributes?.MyJobs?.Value);
	}

	[Fact]
	public async Task GivenPrinterIgnoresMyJobsWhenGetJobsThenOtherUsersJobsAreLeftOut()
	{
		// Arrange — the printer takes my-jobs and answers with every user's jobs, as the scripted printer does; one
		// it gives without an owner is kept, as it may be the user's
		FakeIppClient client = new FakeIppClient
		{
			UnfinishedJobs =
			[
				IppPrinterJobListingTests.Job(1, JobState.Pending, "Mine", "TESTER", submitted: null),
				IppPrinterJobListingTests.Job(2, JobState.Pending, "Payslip", "alice", submitted: null),
				IppPrinterJobListingTests.Job(3, JobState.Pending, "Unnamed", user: null, submitted: null)
			]
		};

		IppPrinter printer = IppPrinterJobListingTests.CreatePrinter(client);

		// Act
		IReadOnlyList<PrintJobInfo> jobs = await printer.GetJobsAsync
		(
			new PrintJobQuery { OnlyOwnJobs = true },
			TestContext.Current.CancellationToken
		);

		// Assert — my-jobs was sent once, and accepted
		Assert.Equal(["1", "3"], jobs.Select(job => job.JobId));
		GetJobsRequest request = Assert.Single(client.GetJobsRequests);
		Assert.True(request.OperationAttributes?.MyJobs?.Value);
	}

	[Theory]
	[InlineData(true, null, new[] { "1", "2", "3", "7" })]
	[InlineData(true, "EXAMPLE.COM", new[] { "1", "2", "3" })]
	[InlineData(false, null, new[] { "1" })]
	public async Task GivenOwnersWithRealmWhenOwnJobsListedThenKeepsTheUsersOnlyWithKerberos(bool kerberos, string? realm, string[] expected)
	{
		// Arrange — kerberos is whether requests carry a token, realm the credentials' domain, null for the process's
		// own ticket, and expected the jobs kept (provided by InlineData above). CUPS records a Kerberos job's owner
		// as the whole principal (ADR 0086); with the realm known, only that realm's are the user's
		FakeIppClient client = new FakeIppClient
		{
			UnfinishedJobs =
			[
				IppPrinterJobListingTests.Job(1, JobState.Pending, "Plain", "tester", submitted: null),
				IppPrinterJobListingTests.Job(2, JobState.Pending, "Realm", "tester@EXAMPLE.COM", submitted: null),
				IppPrinterJobListingTests.Job(3, JobState.Pending, "Case", "Tester@example.com", submitted: null),
				IppPrinterJobListingTests.Job(4, JobState.Pending, "Longer", "testers@EXAMPLE.COM", submitted: null),
				IppPrinterJobListingTests.Job(5, JobState.Pending, "Bare", "tester@", submitted: null),
				IppPrinterJobListingTests.Job(6, JobState.Pending, "Theirs", "alice@EXAMPLE.COM", submitted: null),
				IppPrinterJobListingTests.Job(7, JobState.Pending, "Other realm", "tester@OTHER.TEST", submitted: null)
			]
		};

		System.Net.NetworkCredential? credentials = realm is null ? null : new System.Net.NetworkCredential("tester", "secret", realm);

		Latiprimere.Ipp.Connections.IppConnectionSecurity? security = kerberos
			? new Latiprimere.Ipp.Connections.IppConnectionSecurity
			{
				Kerberos = new Latiprimere.Ipp.Connections.KerberosAuthentication(servicePrincipalName: null, credentials, new Latiprimere.Ipp.Tests.Fakes.FakeKerberosTokenMaker())
			}
			: null;

		IppPrintContext context = new IppPrintContextBuilder().WithClient(client).Build() with { Security = security };
		IppPrinter printer = new IppPrinter(context, IppPrinterJobListingTests.PrinterUri, new PrinterInfo { Id = "cups:Office", Name = "Office" });

		// Act
		IReadOnlyList<PrintJobInfo> jobs = await printer.GetJobsAsync
		(
			new PrintJobQuery { OnlyOwnJobs = true },
			TestContext.Current.CancellationToken
		);

		// Assert
		Assert.Equal(expected, jobs.Select(job => job.JobId));
	}

	[Fact]
	public async Task GivenPrinterRefusesMyJobsWhenGetJobsThenFiltersEveryUsersJobsByTheUserName()
	{
		// Arrange
		FakeIppClient client = new FakeIppClient
		{
			UnfinishedJobs =
			[
				IppPrinterJobListingTests.Job(1, JobState.Pending, "Mine", "Tester", submitted: null),
				IppPrinterJobListingTests.Job(2, JobState.Pending, "Theirs", "someone", submitted: null),
				IppPrinterJobListingTests.Job(3, JobState.Pending, "Hidden", user: null, submitted: null)
			],
			GetJobsFailureFor = request => request.OperationAttributes?.MyJobs is not null
				? new PrintException("Unsupported.") { NativeErrorCode = (int)IppStatusCode.ClientErrorAttributesOrValuesNotSupported }
				: null
		};

		IppPrinter printer = IppPrinterJobListingTests.CreatePrinter(client);

		// Act
		IReadOnlyList<PrintJobInfo> jobs = await printer.GetJobsAsync
		(
			new PrintJobQuery { OnlyOwnJobs = true },
			TestContext.Current.CancellationToken
		);

		// Assert
		PrintJobInfo job = Assert.Single(jobs);
		Assert.Equal("1", job.JobId);
		Assert.Equal(2, client.GetJobsRequests.Count);
		Assert.Null(client.GetJobsRequests[1].OperationAttributes?.MyJobs);
	}

	[Fact]
	public async Task GivenPrinterRefusedMyJobsWhenGetJobsWithFinishedThenDoesNotSendItAgain()
	{
		// Arrange
		FakeIppClient client = new FakeIppClient
		{
			UnfinishedJobs    = [IppPrinterJobListingTests.Job(1, JobState.Pending, "Mine", "tester", submitted: null)],
			FinishedJobs      =
			[
				IppPrinterJobListingTests.Job(2, JobState.Completed, "Theirs", "someone", submitted: null),
				IppPrinterJobListingTests.Job(3, JobState.Completed, "Mine too", "tester", submitted: null)
			],
			GetJobsFailureFor = request => request.OperationAttributes?.MyJobs is not null
				? new PrintException("Unsupported.") { NativeErrorCode = (int)IppStatusCode.ClientErrorAttributesOrValuesNotSupported }
				: null
		};

		IppPrinter printer = IppPrinterJobListingTests.CreatePrinter(client);

		// Act
		IReadOnlyList<PrintJobInfo> jobs = await printer.GetJobsAsync
		(
			new PrintJobQuery { OnlyOwnJobs = true, IncludeFinished = true },
			TestContext.Current.CancellationToken
		);

		// Assert — my-jobs refused once, then every user's unfinished and finished jobs
		Assert.Equal(["1", "3"], jobs.Select(job => job.JobId));
		Assert.Equal(3, client.GetJobsRequests.Count);
		Assert.Null(client.GetJobsRequests[2].OperationAttributes?.MyJobs);
		Assert.Equal(WhichJobs.Completed.Value, client.GetJobsRequests[2].OperationAttributes?.WhichJobs?.Value.Value);
	}

	[Fact]
	public async Task GivenJobFinishedBetweenTheRequestsWhenGetJobsThenListsItOnce()
	{
		// Arrange — job 7 was printing when the unfinished jobs were asked for, and done when the finished were
		FakeIppClient client = new FakeIppClient
		{
			UnfinishedJobs = [IppPrinterJobListingTests.Job(7, JobState.Processing)],
			FinishedJobs   =
			[
				IppPrinterJobListingTests.Finished(7, IppPrinterJobListingTests.Morning.AddMinutes(1)),
				IppPrinterJobListingTests.Finished(6, IppPrinterJobListingTests.Morning)
			]
		};

		IppPrinter printer = IppPrinterJobListingTests.CreatePrinter(client);

		// Act
		IReadOnlyList<PrintJobInfo> jobs = await printer.GetJobsAsync
		(
			new PrintJobQuery { IncludeFinished = true },
			TestContext.Current.CancellationToken
		);

		// Assert
		Assert.Equal(["7", "6"], jobs.Select(job => job.JobId));
		Assert.Equal(PrintJobState.Processing, jobs[0].Status.State);
	}

	[Fact]
	public async Task GivenPrinterIgnoresTheLimitAndListsOldestFirstWhenGetJobsThenKeepsTheNewestFinished()
	{
		// Arrange — more finished jobs than the most asked for, oldest first
		FakeIppClient client = new FakeIppClient
		{
			IgnoresJobLimit = true,
			FinishedJobs    = Enumerable.Range(1, PrintJobQuery.MaximumLimit + 5)
				.Select(number => IppPrinterJobListingTests.Finished(number, IppPrinterJobListingTests.Morning.AddMinutes(number)))
				.ToArray()
		};

		IppPrinter printer = IppPrinterJobListingTests.CreatePrinter(client);

		// Act
		IReadOnlyList<PrintJobInfo> jobs = await printer.GetJobsAsync
		(
			new PrintJobQuery { IncludeFinished = true, Limit = 2 },
			TestContext.Current.CancellationToken
		);

		// Assert
		string newest = (PrintJobQuery.MaximumLimit + 5).ToString(CultureInfo.InvariantCulture);
		string next = (PrintJobQuery.MaximumLimit + 4).ToString(CultureInfo.InvariantCulture);
		Assert.Equal([newest, next], jobs.Select(job => job.JobId));
	}

	[Theory]
	[InlineData((int)IppStatusCode.ClientErrorAttributesOrValuesNotSupported)]
	[InlineData((int)IppStatusCode.ClientErrorBadRequest)]
	[InlineData((int)IppStatusCode.ServerErrorOperationNotSupported)]
	public async Task GivenPrinterRefusesFinishedJobsWhenGetJobsThenListsTheUnfinishedAlone(int status)
	{
		// Arrange — a printer that keeps no history may refuse to be asked for it
		FakeIppClient client = new FakeIppClient
		{
			UnfinishedJobs    = [IppPrinterJobListingTests.Job(4, JobState.Pending)],
			GetJobsFailureFor = request => request.OperationAttributes?.WhichJobs?.Value.Value == WhichJobs.Completed.Value
				? new PrintException("Refused.") { NativeErrorCode = status }
				: null
		};

		IppPrinter printer = IppPrinterJobListingTests.CreatePrinter(client);

		// Act
		IReadOnlyList<PrintJobInfo> jobs = await printer.GetJobsAsync
		(
			new PrintJobQuery { IncludeFinished = true },
			TestContext.Current.CancellationToken
		);

		// Assert
		Assert.Equal("4", Assert.Single(jobs).JobId);
	}

	[Fact]
	public async Task GivenPrinterWithoutGetJobsWhenGetJobsThenThrowsNotSupported()
	{
		// Arrange
		FakeIppClient client = new FakeIppClient
		{
			GetJobsFailureFor = _ => new PrintException("No.") { NativeErrorCode = (int)IppStatusCode.ServerErrorOperationNotSupported }
		};

		IppPrinter printer = IppPrinterJobListingTests.CreatePrinter(client);

		// Act
		NotSupportedException exception = await Assert.ThrowsAsync<NotSupportedException>
		(
			() => printer.GetJobsAsync(cancellationToken: TestContext.Current.CancellationToken)
		);

		// Assert
		Assert.Contains("Get-Jobs", exception.Message, StringComparison.Ordinal);
		Assert.IsType<PrintException>(exception.InnerException);
	}

	[Fact]
	public async Task GivenPrinterFailsWhenGetJobsThenThrowsItsPrintException()
	{
		// Arrange
		PrintException failure = new PrintException("Unreachable.");
		FakeIppClient client = new FakeIppClient { GetJobsFailureFor = _ => failure };
		IppPrinter printer = IppPrinterJobListingTests.CreatePrinter(client);

		// Act
		PrintException exception = await Assert.ThrowsAsync<PrintException>
		(
			() => printer.GetJobsAsync(cancellationToken: TestContext.Current.CancellationToken)
		);

		// Assert
		Assert.Same(failure, exception);
	}

	[Fact]
	public async Task GivenJobWithoutAnIdWhenGetJobsThenItIsLeftOut()
	{
		// Arrange
		FakeIppClient client = new FakeIppClient
		{
			UnfinishedJobs = [new JobDescriptionAttributes { JobState = new IppValue<JobState>(JobState.Pending) }, IppPrinterJobListingTests.Job(2, JobState.Pending)]
		};

		IppPrinter printer = IppPrinterJobListingTests.CreatePrinter(client);

		// Act
		IReadOnlyList<PrintJobInfo> jobs = await printer.GetJobsAsync(cancellationToken: TestContext.Current.CancellationToken);

		// Assert
		Assert.Equal("2", Assert.Single(jobs).JobId);
	}

	[Fact]
	public async Task GivenJobListedWhenGetJobWithItsIdThenFindsIt()
	{
		// Arrange
		FakeIppClient client = new FakeIppClient
		{
			UnfinishedJobs = [IppPrinterJobListingTests.Job(21, JobState.Pending)],
			JobAttributes  = new JobDescriptionAttributes { JobState = new IppValue<JobState>(JobState.Pending) }
		};

		IppPrinter printer = IppPrinterJobListingTests.CreatePrinter(client);
		PrintJobInfo listed = Assert.Single(await printer.GetJobsAsync(cancellationToken: TestContext.Current.CancellationToken));

		// Act
		IPrintJob? job = await printer.GetJobAsync(listed.JobId, TestContext.Current.CancellationToken);

		// Assert
		Assert.NotNull(job);
		Assert.Equal(listed.JobId, job.Id);
	}

	/// <summary>
	/// Creates a job's attributes as Get-Jobs gives them.
	/// </summary>
	/// <param name="number">The <c>job-id</c>.</param>
	/// <param name="state">The <c>job-state</c>.</param>
	/// <param name="name">The <c>job-name</c>, or <see langword="null"/> to leave it out.</param>
	/// <param name="user">The <c>job-originating-user-name</c>, or <see langword="null"/> to leave it out.</param>
	/// <param name="submitted">The <c>date-time-at-creation</c>, or <see langword="null"/> to leave it out.</param>
	/// <returns>The attributes.</returns>
	private static JobDescriptionAttributes Job
	(
		int             number,
		JobState        state,
		string?         name      = null,
		string?         user      = null,
		DateTimeOffset? submitted = null
	)
	{
		return new JobDescriptionAttributes
		{
			JobId                  = new IppValue<int>(number),
			JobState               = new IppValue<JobState>(state),
			JobName                = name is null ? null : new StringWithLanguage(name),
			JobOriginatingUserName = user is null ? null : new StringWithLanguage(user),
			DateTimeAtCreation     = submitted is { } time ? new IppValue<DateTimeOffset>(time) : null
		};
	}

	/// <summary>
	/// Creates a completed job's attributes, with when it finished.
	/// </summary>
	/// <param name="number">The <c>job-id</c>.</param>
	/// <param name="completed">The <c>date-time-at-completed</c>.</param>
	/// <returns>The attributes.</returns>
	private static JobDescriptionAttributes Finished(int number, DateTimeOffset completed)
	{
		JobDescriptionAttributes job = IppPrinterJobListingTests.Job(number, JobState.Completed);
		job.DateTimeAtCompleted = new IppValue<DateTimeOffset>(completed);

		return job;
	}

	/// <summary>
	/// Creates a CUPS queue's printer over the fake client.
	/// </summary>
	/// <param name="client">The fake client.</param>
	/// <returns>The printer.</returns>
	private static IppPrinter CreatePrinter(FakeIppClient client)
	{
		IppPrintContext context = new IppPrintContextBuilder().WithClient(client).Build();
		PrinterInfo info = new PrinterInfo { Id = "cups:Office", Name = "Office" };

		return new IppPrinter(context, IppPrinterJobListingTests.PrinterUri, info);
	}
}
