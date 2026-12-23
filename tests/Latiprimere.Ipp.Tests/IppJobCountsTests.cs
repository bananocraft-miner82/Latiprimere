using System.Net;
using Latiprimere.Ipp.Mapping;
using Latiprimere.Ipp.Testing.Builders;
using Latiprimere.Ipp.Testing.Fakes;
using Latiprimere.Ipp.Tests.Fakes;
using SharpIpp.Models.Requests;
using SharpIpp.Models.Responses;
using SharpIpp.Protocol;
using SharpIpp.Protocol.Models;
using Xunit;

namespace Latiprimere.Ipp.Tests;

/// <summary>
/// What a job used, as IPP printers and CUPS count it: sides, sheets, and sides in colour and in black; kept for a
/// job the printer forgets (ADR 0084).
/// </summary>
public sealed class IppJobCountsTests
{
	private static readonly Uri PrinterUri = new Uri("ipp://localhost:631/printers/Office"); // Printer the job is on

	[Fact]
	public void GivenAJobsCountsWhenItsStatusIsReadThenEachIsGiven()
	{
		// Arrange — five sheets, two-sided, the last side blank
		JobDescriptionAttributes attributes = new JobDescriptionAttributes
		{
			JobState                   = new IppValue<JobState>(JobState.Completed),
			JobImpressionsCompleted    = new IppValue<int>(10),
			JobMediaSheetsCompleted    = new IppValue<int>(5),
			JobImpressionsCompletedCol = new IppValue<JobCounter>(new JobCounter { FullColor = new IppValue<int>(3), Monochrome = new IppValue<int>(6), Blank = new IppValue<int>(1) })
		};

		// Act
		PrintJobStatus status = IppJobStatusMapper.ToPrintJobStatus(attributes, "7", DateTimeOffset.UnixEpoch);

		// Assert — PagesCompleted reads as it always has (D5)
		Assert.Equal(10, status.PagesCompleted);
		Assert.Equal(10, status.ImpressionsCompleted);
		Assert.Equal(5, status.SheetsCompleted);
		Assert.Equal(3, status.ColorImpressionsCompleted);
		Assert.Equal(6, status.MonochromeImpressionsCompleted);
	}

	[Fact]
	public void GivenNoCountsWhenAJobsStatusIsReadThenNoneIsGiven()
	{
		// Arrange
		JobDescriptionAttributes attributes = new JobDescriptionAttributes { JobState = new IppValue<JobState>(JobState.Processing) };

		// Act
		PrintJobStatus status = IppJobStatusMapper.ToPrintJobStatus(attributes, "7", DateTimeOffset.UnixEpoch);

		// Assert
		Assert.Null(status.ImpressionsCompleted);
		Assert.Null(status.SheetsCompleted);
		Assert.Null(status.ColorImpressionsCompleted);
		Assert.Null(status.MonochromeImpressionsCompleted);
	}

	[Theory]
	[InlineData(7, 2, 1, 4, 0, 3, 4)]        // Highlight colour is colour; no two-sided counts, and they sum to the total
	[InlineData(10, 2, 1, 4, 0, null, null)] // No two-sided counts, and they don't sum to it: not guessed
	[InlineData(null, 2, 1, 4, 0, 3, 4)]     // No total to check against, and only one reading
	[InlineData(8, 2, 0, 6, 2, 2, 6)]       // Two-sided counts within the one-sided: those sum to the total
	[InlineData(10, 2, 0, 6, 2, 3, 7)]     // Two-sided counts apart from them: only all of them sum to it
	[InlineData(20, 2, 0, 6, 2, null, null)] // Neither sums to it: not guessed
	[InlineData(null, 2, 0, 6, 2, null, null)] // No total to check two-sided counts against
	public void GivenAColourSplitWhenItsSidesAreCountedThenTheReadingThatAddsUpIsUsed(int? total, int fullColor, int highlight, int black, int twoSided, int? expectedColor, int? expectedBlack)
	{
		// Arrange — two-sided sides, where given, half full colour and half black (provided by InlineData above)
		JobCounter counter = new JobCounter
		{
			FullColor      = new IppValue<int>(fullColor),
			HighlightColor = new IppValue<int>(highlight),
			Monochrome     = new IppValue<int>(black)
		};

		if (twoSided > 0)
		{
			counter.FullColorTwoSided = new IppValue<int>(twoSided / 2);
			counter.MonochromeTwoSided = new IppValue<int>(twoSided / 2);
		}

		// Act
		(int? color, int? monochrome) = IppJobStatusMapper.SplitImpressions(counter, total);

		// Assert
		Assert.Equal(expectedColor, color);
		Assert.Equal(expectedBlack, monochrome);
	}

	[Theory]
	[InlineData(5, -3, 2)]
	[InlineData(-1, 3, 2)]
	[InlineData(-1, 3, null)]
	public void GivenASplitWithANegativeCountWhenCountedThenNoSplitIsGiven(int fullColor, int black, int? total)
	{
		// Arrange — no side is printed a negative number of times, so the printer's counts can't be trusted
		JobCounter counter = new JobCounter { FullColor = new IppValue<int>(fullColor), Monochrome = new IppValue<int>(black) };

		// Act
		(int? color, int? monochrome) = IppJobStatusMapper.SplitImpressions(counter, total);

		// Assert
		Assert.Null(color);
		Assert.Null(monochrome);
	}

	[Fact]
	public void GivenASplitOfBlankSidesAloneWhenCountedThenNoSplitIsGiven()
	{
		// Arrange
		JobCounter counter = new JobCounter { Blank = new IppValue<int>(2) };

		// Act
		(int? color, int? monochrome) = IppJobStatusMapper.SplitImpressions(counter, 2);

		// Assert
		Assert.Null(color);
		Assert.Null(monochrome);
	}

	[Fact]
	public async Task GivenAJobThePrinterForgetsWhenItsStatusIsReadThenItKeepsTheCountsReadOnceItHadFinished()
	{
		// Arrange — read once it had finished, then the printer forgets it
		FakeIppClient client = new FakeIppClient
		{
			JobAttributes = new JobDescriptionAttributes
			{
				JobState                = new IppValue<JobState>(JobState.Completed),
				JobImpressionsCompleted = new IppValue<int>(4),
				JobMediaSheetsCompleted = new IppValue<int>(2)
			}
		};
		client.AddPrinter(IppJobCountsTests.PrinterUri, new PrinterDescriptionAttributes { PrinterState = new IppValue<SharpIpp.Protocol.Models.PrinterState>(SharpIpp.Protocol.Models.PrinterState.Idle) });
		IppPrintJob job = new IppPrintJob(new IppPrintContextBuilder().WithClient(client).Build(), IppJobCountsTests.PrinterUri, "cups:Office", 9);
		await job.GetStatusAsync(TestContext.Current.CancellationToken);
		client.JobFailureToThrow = new PrintException("Not found.") { NativeErrorCode = (int)IppStatusCode.ClientErrorNotFound };

		// Act
		PrintJobStatus status = await job.GetStatusAsync(TestContext.Current.CancellationToken);

		// Assert
		Assert.Equal(PrintJobState.Completed, status.State);
		Assert.Equal(4, status.ImpressionsCompleted);
		Assert.Equal(4, status.PagesCompleted);
		Assert.Equal(2, status.SheetsCompleted);
	}

	[Fact]
	public async Task GivenTwoReadsAtOnceWhenTheOlderIsAnsweredLastThenTheCountsReadOnceItFinishedStay()
	{
		// Arrange — a watch's read is held back while the job prints; the application's, once it has finished, is
		// answered first; then the printer forgets the job (S-02 of the ADR 0084 audit)
		TaskCompletionSource olderAsked = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
		TaskCompletionSource releaseOlder = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
		int calls = 0;
		FakeIppClient client = new FakeIppClient();
		client.AddPrinter(IppJobCountsTests.PrinterUri, new PrinterDescriptionAttributes { PrinterState = new IppValue<SharpIpp.Protocol.Models.PrinterState>(SharpIpp.Protocol.Models.PrinterState.Idle) });
		client.JobAttributesAnswer = async () =>
		{
			switch (Interlocked.Increment(ref calls))
			{
				case 1:
					olderAsked.SetResult();
					await releaseOlder.Task;
					return IppJobCountsTests.Answer(JobState.Processing, 2);
				case 2:
					return IppJobCountsTests.Answer(JobState.Completed, 6);
				default:
					throw new PrintException("Not found.") { NativeErrorCode = (int)IppStatusCode.ClientErrorNotFound };
			}
		};
		IppPrintJob job = new IppPrintJob(new IppPrintContextBuilder().WithClient(client).Build(), IppJobCountsTests.PrinterUri, "cups:Office", 9);
		Task<PrintJobStatus> older = job.GetStatusAsync(TestContext.Current.CancellationToken);
		await olderAsked.Task;
		await job.GetStatusAsync(TestContext.Current.CancellationToken);
		releaseOlder.SetResult();
		await older;

		// Act
		PrintJobStatus status = await job.GetStatusAsync(TestContext.Current.CancellationToken);

		// Assert
		Assert.Equal(PrintJobState.Completed, status.State);
		Assert.Equal(6, status.ImpressionsCompleted);
	}

	[Fact]
	public async Task GivenAFinishedJobRestartedWhenThePrinterForgetsItBeforeItIsReadAgainThenWhatItUsedIsntKnown()
	{
		// Arrange — the first run's counts aren't the second's
		FakeIppClient client = new FakeIppClient { JobAttributes = IppJobCountsTests.Answer(JobState.Completed, 4).JobAttributes };
		client.AddPrinter(IppJobCountsTests.PrinterUri, new PrinterDescriptionAttributes { PrinterState = new IppValue<SharpIpp.Protocol.Models.PrinterState>(SharpIpp.Protocol.Models.PrinterState.Idle) });
		IppPrintJob job = new IppPrintJob(new IppPrintContextBuilder().WithClient(client).Build(), IppJobCountsTests.PrinterUri, "cups:Office", 9);
		await job.GetStatusAsync(TestContext.Current.CancellationToken);
		bool isRestarted = await job.RestartAsync(TestContext.Current.CancellationToken);
		client.JobFailureToThrow = new PrintException("Not found.") { NativeErrorCode = (int)IppStatusCode.ClientErrorNotFound };

		// Act
		PrintJobStatus status = await job.GetStatusAsync(TestContext.Current.CancellationToken);

		// Assert
		Assert.True(isRestarted);
		Assert.Null(status.ImpressionsCompleted);
	}

	[Fact]
	public async Task GivenAReadAnsweredAfterTheJobIsRestartedWhenThePrinterForgetsItThenTheRunBeforesCountsArentKept()
	{
		// Arrange — a watch's read, asked before the restart, is answered after it with the first run's end
		TaskCompletionSource olderAsked = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
		TaskCompletionSource releaseOlder = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
		int calls = 0;
		FakeIppClient client = new FakeIppClient();
		client.AddPrinter(IppJobCountsTests.PrinterUri, new PrinterDescriptionAttributes { PrinterState = new IppValue<SharpIpp.Protocol.Models.PrinterState>(SharpIpp.Protocol.Models.PrinterState.Idle) });
		client.JobAttributesAnswer = async () =>
		{
			switch (Interlocked.Increment(ref calls))
			{
				case 1:
					olderAsked.SetResult();
					await releaseOlder.Task;
					return IppJobCountsTests.Answer(JobState.Completed, 4);
				case 2:
					return IppJobCountsTests.Answer(JobState.Processing, 1);
				default:
					throw new PrintException("Not found.") { NativeErrorCode = (int)IppStatusCode.ClientErrorNotFound };
			}
		};
		IppPrintJob job = new IppPrintJob(new IppPrintContextBuilder().WithClient(client).Build(), IppJobCountsTests.PrinterUri, "cups:Office", 9);
		Task<PrintJobStatus> older = job.GetStatusAsync(TestContext.Current.CancellationToken);
		await olderAsked.Task;
		await job.RestartAsync(TestContext.Current.CancellationToken);
		releaseOlder.SetResult();
		await older;
		await job.GetStatusAsync(TestContext.Current.CancellationToken);

		// Act — forgotten while the second run prints
		PrintJobStatus status = await job.GetStatusAsync(TestContext.Current.CancellationToken);

		// Assert
		Assert.Null(status.ImpressionsCompleted);
	}

	[Fact]
	public async Task GivenAJobThePrinterForgetsMidPrintWhenItsStatusIsReadThenWhatItUsedIsntKnown()
	{
		// Arrange — read once while it prints, then the printer forgets it: the counts then were part of the job's
		FakeIppClient client = new FakeIppClient
		{
			JobAttributes = new JobDescriptionAttributes
			{
				JobState                = new IppValue<JobState>(JobState.Processing),
				JobImpressionsCompleted = new IppValue<int>(4),
				JobMediaSheetsCompleted = new IppValue<int>(2)
			}
		};
		client.AddPrinter(IppJobCountsTests.PrinterUri, new PrinterDescriptionAttributes { PrinterState = new IppValue<SharpIpp.Protocol.Models.PrinterState>(SharpIpp.Protocol.Models.PrinterState.Idle) });
		IppPrintJob job = new IppPrintJob(new IppPrintContextBuilder().WithClient(client).Build(), IppJobCountsTests.PrinterUri, "cups:Office", 9);
		await job.GetStatusAsync(TestContext.Current.CancellationToken);
		client.JobFailureToThrow = new PrintException("Not found.") { NativeErrorCode = (int)IppStatusCode.ClientErrorNotFound };

		// Act
		PrintJobStatus status = await job.GetStatusAsync(TestContext.Current.CancellationToken);

		// Assert
		Assert.Equal(PrintJobState.Completed, status.State);
		Assert.Null(status.ImpressionsCompleted);
		Assert.Null(status.PagesCompleted);
		Assert.Null(status.SheetsCompleted);
	}

	[Fact]
	public void GivenTheAttributesAStatusAndAListingAskForWhenReadThenTheCountsAreAmongThem()
	{
		// Arrange
		string[] counts = ["job-impressions-completed", "job-media-sheets-completed", "job-impressions-completed-col"];

		// Act
		(string[] status, string[] listing) = (IppRequestedAttributes.JobStatusAttributes, IppRequestedAttributes.JobListingAttributes);

		// Assert
		Assert.All(counts, count => Assert.Contains(count, status));
		Assert.All(counts, count => Assert.Contains(count, listing));
	}

	[Fact]
	public async Task GivenAPrintersAnswerWithAColourSplitWhenReadThroughTheAdapterThenTheSplitIsRead()
	{
		// Arrange — the split as a collection, encoded as a printer sends it
		IppResponseMessage answer = new IppResponseMessage { Version = new IppVersion(1, 1), RequestId = 1, StatusCode = IppStatusCode.SuccessfulOk };
		answer.OperationAttributes.Add([new IppAttribute(Tag.Charset, "attributes-charset", "utf-8"), new IppAttribute(Tag.NaturalLanguage, "attributes-natural-language", "en")]);
		answer.JobAttributes.Add(
		[
			new IppAttribute(Tag.Integer, "job-id", 2),
			new IppAttribute(Tag.Enum, "job-state", 9),
			new IppAttribute(Tag.Integer, "job-impressions-completed", 7),
			new IppAttribute(Tag.Integer, "job-media-sheets-completed", 4),
			new IppAttribute(Tag.BegCollection, "job-impressions-completed-col", NoValue.Instance),
			new IppAttribute(Tag.MemberAttrName, string.Empty, "full-color"),
			new IppAttribute(Tag.Integer, string.Empty, 2),
			new IppAttribute(Tag.MemberAttrName, string.Empty, "monochrome"),
			new IppAttribute(Tag.Integer, string.Empty, 5),
			new IppAttribute(Tag.EndCollection, string.Empty, NoValue.Instance),
		]);
		using MemoryStream bytes = new MemoryStream();
		await new IppProtocol().WriteIppResponseAsync(answer, bytes, TestContext.Current.CancellationToken);
		StubHttpMessageHandler stub = new StubHttpMessageHandler(HttpStatusCode.OK, "application/ipp", bytes.ToArray());
		using SharpIppClientAdapter client = new SharpIppClientAdapter(new HttpClient(stub, disposeHandler: true));
		GetJobAttributesRequest request = new GetJobAttributesRequest
		{
			OperationAttributes = new GetJobAttributesOperationAttributes
			{
				PrinterUri          = new IppValue<Uri>(IppJobCountsTests.PrinterUri),
				JobId               = new IppValue<int>(2),
				RequestingUserName  = new StringWithLanguage("ann"),
				RequestedAttributes = new IppValue<string[]>(IppRequestedAttributes.JobStatusAttributes)
			}
		};

		// Act
		GetJobAttributesResponse response = await client.GetJobAttributesAsync(request, TestContext.Current.CancellationToken);
		PrintJobStatus status = IppJobStatusMapper.ToPrintJobStatus(response.JobAttributes, "2", DateTimeOffset.UnixEpoch);

		// Assert
		Assert.Equal((7, 4, 2, 5), (status.ImpressionsCompleted, status.SheetsCompleted, status.ColorImpressionsCompleted, status.MonochromeImpressionsCompleted));
	}

	/// <summary>
	/// Makes a job's status answer.
	/// </summary>
	/// <param name="state">The job's state.</param>
	/// <param name="impressions">The sides it has printed.</param>
	/// <returns>The answer.</returns>
	private static GetJobAttributesResponse Answer(JobState state, int impressions)
	{
		return new GetJobAttributesResponse
		{
			JobAttributes = new JobDescriptionAttributes { JobState = new IppValue<JobState>(state), JobImpressionsCompleted = new IppValue<int>(impressions) }
		};
	}
}
