using Latiprimere.Ipp.Testing.Builders;
using Latiprimere.Ipp.Testing.Fakes;
using SharpIpp.Models.Requests;
using SharpIpp.Protocol.Models;
using Xunit;

namespace Latiprimere.Ipp.Tests;

/// <summary>
/// Holding, releasing, restarting and reordering an IPP job (ADR 0077).
/// </summary>
public sealed class IppPrintJobControlTests
{
	private static readonly Uri PrinterUri = new Uri("ipp://localhost:631/printers/Office"); // Printer the job is on

	[Fact]
	public async Task GivenJobWhenHoldThenSendsHoldJobForThatJob()
	{
		// Arrange
		FakeIppClient client = new FakeIppClient();
		IppPrintJob job = IppPrintJobControlTests.CreateJob(client);

		// Act
		bool isHeld = await job.HoldAsync(TestContext.Current.CancellationToken);

		// Assert
		Assert.True(isHeld);
		HoldJobRequest request = Assert.IsType<HoldJobRequest>(Assert.Single(client.JobControlRequests));
		Assert.Equal(9, request.OperationAttributes?.JobId?.Value);
		Assert.Equal(IppPrintJobControlTests.PrinterUri, request.OperationAttributes?.PrinterUri?.Value);
		Assert.Equal("tester", request.OperationAttributes?.RequestingUserName?.Value);
	}

	[Theory]
	[InlineData(JobState.Processing)]
	[InlineData(JobState.ProcessingStopped)]
	public async Task GivenJobPrintingWhenHoldThenReturnsFalseWithoutSendingHoldJob(JobState state)
	{
		// Arrange: CUPS would hold it, and print it again from the start once released (provided by InlineData above)
		FakeIppClient client = new FakeIppClient { JobAttributes = new JobDescriptionAttributes { JobState = state } };
		IppPrintJob job = IppPrintJobControlTests.CreateJob(client);

		// Act
		bool isHeld = await job.HoldAsync(TestContext.Current.CancellationToken);

		// Assert
		Assert.False(isHeld);
		Assert.Empty(client.JobControlRequests);
		Assert.Equal("job-state", Assert.Single(client.LastGetJobAttributesRequest?.OperationAttributes?.RequestedAttributes?.Value ?? []));
	}

	[Theory]
	[InlineData(JobState.Pending)]
	[InlineData(JobState.PendingHeld)]
	public async Task GivenJobWaitingWhenHoldThenSendsHoldJob(JobState state)
	{
		// Arrange (provided by InlineData above)
		FakeIppClient client = new FakeIppClient { JobAttributes = new JobDescriptionAttributes { JobState = state } };
		IppPrintJob job = IppPrintJobControlTests.CreateJob(client);

		// Act
		bool isHeld = await job.HoldAsync(TestContext.Current.CancellationToken);

		// Assert
		Assert.True(isHeld);
		Assert.IsType<HoldJobRequest>(Assert.Single(client.JobControlRequests));
	}

	[Fact]
	public async Task GivenJobForgottenWhenHoldThenReturnsFalse()
	{
		// Arrange: the printer no longer has the job
		FakeIppClient client = new FakeIppClient
		{
			JobFailureToThrow = new PrintException("Not found.") { NativeErrorCode = (int)IppStatusCode.ClientErrorNotFound },
			JobControlFailureToThrow = new PrintException("Not found.") { NativeErrorCode = (int)IppStatusCode.ClientErrorNotFound }
		};

		IppPrintJob job = IppPrintJobControlTests.CreateJob(client);

		// Act
		bool isHeld = await job.HoldAsync(TestContext.Current.CancellationToken);

		// Assert
		Assert.False(isHeld);
	}

	[Fact]
	public async Task GivenJobWhenReleaseThenSendsReleaseJobForThatJob()
	{
		// Arrange
		FakeIppClient client = new FakeIppClient();
		IppPrintJob job = IppPrintJobControlTests.CreateJob(client);

		// Act
		bool isReleased = await job.ReleaseAsync(TestContext.Current.CancellationToken);

		// Assert
		Assert.True(isReleased);
		ReleaseJobRequest request = Assert.IsType<ReleaseJobRequest>(Assert.Single(client.JobControlRequests));
		Assert.Equal(9, request.OperationAttributes?.JobId?.Value);
	}

	[Fact]
	public async Task GivenJobWhenRestartThenSendsRestartJobForThatJob()
	{
		// Arrange
		FakeIppClient client = new FakeIppClient();
		IppPrintJob job = IppPrintJobControlTests.CreateJob(client);

		// Act
		bool isRestarted = await job.RestartAsync(TestContext.Current.CancellationToken);

		// Assert
		Assert.True(isRestarted);
#pragma warning disable CS0618 // Restart-Job is deprecated by RFC 8011, but CUPS supports it (ADR 0077)
		RestartJobRequest request = Assert.IsType<RestartJobRequest>(Assert.Single(client.JobControlRequests));
#pragma warning restore CS0618
		Assert.Equal(9, request.OperationAttributes?.JobId?.Value);
	}

	[Fact]
	public async Task GivenJobWhenSetPriorityThenSendsSetJobAttributesWithJobPriority()
	{
		// Arrange
		FakeIppClient client = new FakeIppClient();
		IppPrintJob job = IppPrintJobControlTests.CreateJob(client);

		// Act
		bool isSet = await job.SetPriorityAsync(80, TestContext.Current.CancellationToken);

		// Assert
		Assert.True(isSet);
		SetJobAttributesRequest request = Assert.IsType<SetJobAttributesRequest>(Assert.Single(client.JobControlRequests));
		Assert.Equal(9, request.OperationAttributes?.JobId?.Value);
		Assert.Equal(80, request.JobTemplateAttributes?.JobPriority?.Value);
	}

	[Theory]
	[InlineData(IppStatusCode.ClientErrorNotPossible)]
	[InlineData(IppStatusCode.ClientErrorNotFound)]
	public async Task GivenJobStateDoesNotAllowItWhenEachOperationThenReturnsFalse(IppStatusCode status)
	{
		// Arrange: started, not held, not ended, or forgotten (provided by InlineData above)
		FakeIppClient client = new FakeIppClient
		{
			JobControlFailureToThrow = new PrintException("No.") { NativeErrorCode = (int)status }
		};

		IppPrintJob job = IppPrintJobControlTests.CreateJob(client);

		// Act
		bool[] results =
		[
			await job.HoldAsync(TestContext.Current.CancellationToken),
			await job.ReleaseAsync(TestContext.Current.CancellationToken),
			await job.RestartAsync(TestContext.Current.CancellationToken),
			await job.SetPriorityAsync(80, TestContext.Current.CancellationToken)
		];

		// Assert
		Assert.All(results, Assert.False);
	}

	[Fact]
	public async Task GivenPrinterWithoutTheOperationsWhenEachOperationThenThrowsNotSupportedBeforeSending()
	{
		// Arrange: a printer that lists only printing
		FakeIppClient client = new FakeIppClient();
		IppPrintJob job = IppPrintJobControlTests.CreateJob(client, [IppOperation.PrintJob, IppOperation.CancelJob]);

		// Act
		Func<Task>[] operations =
		[
			() => job.HoldAsync(TestContext.Current.CancellationToken),
			() => job.ReleaseAsync(TestContext.Current.CancellationToken),
			() => job.RestartAsync(TestContext.Current.CancellationToken),
			() => job.SetPriorityAsync(80, TestContext.Current.CancellationToken)
		];

		// Assert
		foreach (Func<Task> operation in operations)
		{
			NotSupportedException exception = await Assert.ThrowsAsync<NotSupportedException>(operation);
			Assert.Contains("ipp://localhost:631/printers/Office", exception.Message, StringComparison.Ordinal);
		}

		Assert.Empty(client.JobControlRequests);
		Assert.Null(client.LastGetJobAttributesRequest);
	}

	[Fact]
	public async Task GivenPrinterAnswersOperationNotSupportedWhenHoldThenThrowsNotSupported()
	{
		// Arrange: a printer that doesn't list its operations, so the request is sent
		FakeIppClient client = new FakeIppClient
		{
			JobControlFailureToThrow = new PrintException("No.") { NativeErrorCode = (int)IppStatusCode.ServerErrorOperationNotSupported }
		};

		IppPrintJob job = IppPrintJobControlTests.CreateJob(client);

		// Act
		Func<Task> hold = () => job.HoldAsync(TestContext.Current.CancellationToken);

		// Assert
		NotSupportedException exception = await Assert.ThrowsAsync<NotSupportedException>(hold);
		Assert.Contains("Hold-Job", exception.Message, StringComparison.Ordinal);
		Assert.IsType<PrintException>(exception.InnerException);
	}

	[Theory]
	[InlineData(IppStatusCode.ClientErrorAttributesNotSettable)]
	[InlineData(IppStatusCode.ClientErrorAttributesOrValuesNotSupported)]
	public async Task GivenPrinterWontSetJobPriorityWhenSetPriorityThenThrowsNotSupported(IppStatusCode status)
	{
		// Arrange (provided by InlineData above)
		FakeIppClient client = new FakeIppClient
		{
			JobControlFailureToThrow = new PrintException("No.") { NativeErrorCode = (int)status }
		};

		IppPrintJob job = IppPrintJobControlTests.CreateJob(client);

		// Act
		Func<Task> setPriority = () => job.SetPriorityAsync(80, TestContext.Current.CancellationToken);

		// Assert
		await Assert.ThrowsAsync<NotSupportedException>(setPriority);
	}

	[Theory]
	[InlineData(0)]
	[InlineData(101)]
	public async Task GivenPriorityOutOfRangeWhenSetPriorityThenThrowsBeforeSending(int priority)
	{
		// Arrange (provided by InlineData above)
		FakeIppClient client = new FakeIppClient();
		IppPrintJob job = IppPrintJobControlTests.CreateJob(client);

		// Act
		Func<Task> setPriority = () => job.SetPriorityAsync(priority, TestContext.Current.CancellationToken);

		// Assert
		await Assert.ThrowsAsync<ArgumentOutOfRangeException>(setPriority);
		Assert.Empty(client.JobControlRequests);
	}

	[Fact]
	public async Task GivenCancelledJobRestartedWhenPrinterForgetsItThenReportsItCompletedNotCancelled()
	{
		// Arrange: cancelled, then printed again, then forgotten by a printer that still answers
		FakeIppClient client = new FakeIppClient();
		client.AddPrinter(IppPrintJobControlTests.PrinterUri, new PrinterAttributesBuilder().WithName("Office").Build());
		IppPrintJob job = IppPrintJobControlTests.CreateJob(client);
		await job.CancelAsync(TestContext.Current.CancellationToken);
		await job.RestartAsync(TestContext.Current.CancellationToken);
		client.JobFailureToThrow = new PrintException("Not found.") { NativeErrorCode = (int)IppStatusCode.ClientErrorNotFound };

		// Act
		PrintJobStatus status = await job.GetStatusAsync(TestContext.Current.CancellationToken);

		// Assert
		Assert.Equal(PrintJobState.Completed, status.State);
	}

	[Fact]
	public async Task GivenJobCancelledWhileItsRestartIsOnItsWayWhenPrinterForgetsItThenReportsItCancelled()
	{
		// Arrange: the cancel is accepted while Restart-Job waits for its answer
		FakeIppClient client = new FakeIppClient();
		client.AddPrinter(IppPrintJobControlTests.PrinterUri, new PrinterAttributesBuilder().WithName("Office").Build());
		IppPrintJob job = IppPrintJobControlTests.CreateJob(client);
		TaskCompletionSource answer = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
		client.RestartAnswerGate = answer.Task;

		// Act
		Task<bool> restart = job.RestartAsync(TestContext.Current.CancellationToken);
		bool isCancelled = await job.CancelAsync(TestContext.Current.CancellationToken);
		answer.SetResult();
		bool isRestarted = await restart;
		client.JobFailureToThrow = new PrintException("Not found.") { NativeErrorCode = (int)IppStatusCode.ClientErrorNotFound };
		PrintJobStatus status = await job.GetStatusAsync(TestContext.Current.CancellationToken);

		// Assert: the restart doesn't make the later cancel forgotten
		Assert.True(isCancelled);
		Assert.True(isRestarted);
		Assert.Equal(PrintJobState.Canceled, status.State);
	}

	/// <summary>
	/// Creates job 9 on the test printer, using the fake client.
	/// </summary>
	/// <param name="client">The fake IPP client.</param>
	/// <param name="supportedOperations">The operations the printer lists, or <see langword="null"/> if unknown.</param>
	/// <returns>The job.</returns>
	private static IppPrintJob CreateJob(FakeIppClient client, IReadOnlyCollection<IppOperation>? supportedOperations = null)
	{
		IppPrintContext context = new IppPrintContextBuilder().WithClient(client).Build();

		return new IppPrintJob(context, IppPrintJobControlTests.PrinterUri, "cups:Office", 9, supportedOperations: supportedOperations);
	}
}
