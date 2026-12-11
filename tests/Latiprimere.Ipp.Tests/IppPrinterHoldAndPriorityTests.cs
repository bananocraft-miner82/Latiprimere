using Latiprimere.Ipp.Mapping;
using Latiprimere.Ipp.Testing.Builders;
using Latiprimere.Ipp.Testing.Fakes;
using SharpIpp.Models.Requests;
using SharpIpp.Protocol.Models;
using Xunit;

namespace Latiprimere.Ipp.Tests;

/// <summary>
/// Jobs submitted held, or with a priority, to IPP printers and CUPS queues, and what printers say they can do
/// (ADR 0077).
/// </summary>
public sealed class IppPrinterHoldAndPriorityTests
{
	private static readonly Uri PrinterUri = new Uri("ipp://office.local:631/ipp/print");

	[Fact]
	public async Task GivenPrinterThatHoldsJobsWhenSubmittedHeldThenJobHoldUntilIsIndefinite()
	{
		// Arrange
		FakeIppClient client = IppPrinterHoldAndPriorityTests.CreateClient(IppPrinterHoldAndPriorityTests.CreateAbleAttributes());
		IppPrinter printer = IppPrinterHoldAndPriorityTests.CreatePrinter(client);
		using MemoryStream document = new MemoryStream([0x25, 0x50, 0x44, 0x46]);

		// Act
		await printer.SubmitAsync(PrintContent.FromPdf(document), new PrintOptions { Hold = true }, TestContext.Current.CancellationToken);

		// Assert
		PrintJobRequest request = Assert.IsType<PrintJobRequest>(client.LastPrintJobRequest);
		Assert.Equal(JobHoldUntil.Indefinite.Value, request.JobTemplateAttributes?.JobHoldUntil?.Value.Value);
		Assert.Null(request.JobTemplateAttributes?.JobPriority);
	}

	[Fact]
	public async Task GivenPrinterWithPrioritiesWhenSubmittedWithPriorityThenJobPriorityIsSent()
	{
		// Arrange
		FakeIppClient client = IppPrinterHoldAndPriorityTests.CreateClient(IppPrinterHoldAndPriorityTests.CreateAbleAttributes());
		IppPrinter printer = IppPrinterHoldAndPriorityTests.CreatePrinter(client);
		using MemoryStream document = new MemoryStream([0x25, 0x50, 0x44, 0x46]);

		// Act
		await printer.SubmitAsync(PrintContent.FromPdf(document), new PrintOptions { Priority = 90 }, TestContext.Current.CancellationToken);

		// Assert
		PrintJobRequest request = Assert.IsType<PrintJobRequest>(client.LastPrintJobRequest);
		Assert.Equal(90, request.JobTemplateAttributes?.JobPriority?.Value);
		Assert.Null(request.JobTemplateAttributes?.JobHoldUntil);
	}

	[Fact]
	public async Task GivenNeitherWhenSubmittedThenThePrinterIsNotAskedAboutThem()
	{
		// Arrange
		FakeIppClient client = IppPrinterHoldAndPriorityTests.CreateClient(new PrinterDescriptionAttributes());
		IppPrinter printer = IppPrinterHoldAndPriorityTests.CreatePrinter(client);
		using MemoryStream document = new MemoryStream([0x25, 0x50, 0x44, 0x46]);

		// Act
		await printer.SubmitAsync(PrintContent.FromPdf(document), PrintOptions.Default, TestContext.Current.CancellationToken);

		// Assert
		Assert.DoesNotContain
		(
			client.GetPrinterAttributesRequests,
			request => request.OperationAttributes?.RequestedAttributes?.Value?.Contains("job-hold-until-supported") == true
		);
	}

	[Fact]
	public async Task GivenABatchOfHeldJobsWhenSubmittedThenThePrinterIsAskedOnceUntilFiveMinutesHavePassed()
	{
		// Arrange: a batch held to check, then released (ADR 0077); what the printer lists is kept a few minutes
		ManualTimeProvider clock = new ManualTimeProvider();
		FakeIppClient client = IppPrinterHoldAndPriorityTests.CreateClient(IppPrinterHoldAndPriorityTests.CreateAbleAttributes());
		IppPrintContext context = new IppPrintContextBuilder().WithClient(client).WithTimeProvider(clock).Build();
		IppPrinter printer = new IppPrinter(context, IppPrinterHoldAndPriorityTests.PrinterUri, new PrinterInfo { Id = "ipp:office", Name = "Office" }, supportedFormats: null);

		// Act
		for (int index = 0; index < 5; index++)
		{
			using MemoryStream document = new MemoryStream([0x25, 0x50, 0x44, 0x46]);
			await printer.SubmitAsync(PrintContent.FromPdf(document), new PrintOptions { Hold = true, Priority = 60 }, TestContext.Current.CancellationToken);
		}

		int askedForTheBatch = IppPrinterHoldAndPriorityTests.CountJobControlQuestions(client);
		clock.Advance(TimeSpan.FromMinutes(5));
		using MemoryStream later = new MemoryStream([0x25, 0x50, 0x44, 0x46]);
		await printer.SubmitAsync(PrintContent.FromPdf(later), new PrintOptions { Hold = true }, TestContext.Current.CancellationToken);

		// Assert
		Assert.Equal(1, askedForTheBatch);
		Assert.Equal(2, IppPrinterHoldAndPriorityTests.CountJobControlQuestions(client));
	}

	[Fact]
	public async Task GivenCapabilitiesReadWhenAHeldJobIsSubmittedThenThePrinterIsntAskedAgain()
	{
		// Arrange: the capabilities' answer lists what it holds and orders
		FakeIppClient client = IppPrinterHoldAndPriorityTests.CreateClient(IppPrinterHoldAndPriorityTests.CreateAbleAttributes());
		IppPrinter printer = IppPrinterHoldAndPriorityTests.CreatePrinter(client);
		await printer.GetCapabilitiesAsync(TestContext.Current.CancellationToken);
		using MemoryStream document = new MemoryStream([0x25, 0x50, 0x44, 0x46]);

		// Act
		await printer.SubmitAsync(PrintContent.FromPdf(document), new PrintOptions { Hold = true }, TestContext.Current.CancellationToken);

		// Assert
		Assert.Equal(0, IppPrinterHoldAndPriorityTests.CountJobControlQuestions(client));
		Assert.NotNull(client.LastPrintJobRequest);
	}

	[Fact]
	public async Task GivenPrinterWithoutIndefiniteHoldWhenSubmittedHeldThenThrowsNotSupportedBeforeSending()
	{
		// Arrange: Release-Job, but no job-hold-until-supported, so the hold would be ignored and the job printed
		PrinterDescriptionAttributes attributes = IppPrinterHoldAndPriorityTests.CreateAbleAttributes();
		attributes.JobHoldUntilSupported = null;
		FakeIppClient client = IppPrinterHoldAndPriorityTests.CreateClient(attributes);
		IppPrinter printer = IppPrinterHoldAndPriorityTests.CreatePrinter(client);
		using MemoryStream document = new MemoryStream([0x25, 0x50, 0x44, 0x46]);

		// Act
		Func<Task> submit = () => printer.SubmitAsync(PrintContent.FromPdf(document), new PrintOptions { Hold = true }, TestContext.Current.CancellationToken);

		// Assert
		NotSupportedException exception = await Assert.ThrowsAsync<NotSupportedException>(submit);
		Assert.Contains("ipp://office.local:631/ipp/print", exception.Message, StringComparison.Ordinal);
		Assert.Null(client.LastPrintJobRequest);
	}

	[Fact]
	public async Task GivenPrinterWithoutReleaseJobWhenSubmittedHeldThenThrowsNotSupportedBeforeSending()
	{
		// Arrange: it would hold the job for good
		PrinterDescriptionAttributes attributes = IppPrinterHoldAndPriorityTests.CreateAbleAttributes();
		attributes.OperationsSupported = new IppValue<IppOperation[]>([IppOperation.PrintJob, IppOperation.HoldJob]);
		FakeIppClient client = IppPrinterHoldAndPriorityTests.CreateClient(attributes);
		IppPrinter printer = IppPrinterHoldAndPriorityTests.CreatePrinter(client);
		using MemoryStream document = new MemoryStream([0x25, 0x50, 0x44, 0x46]);

		// Act
		Func<Task> submit = () => printer.SubmitAsync(PrintContent.FromPdf(document), new PrintOptions { Hold = true }, TestContext.Current.CancellationToken);

		// Assert
		await Assert.ThrowsAsync<NotSupportedException>(submit);
		Assert.Null(client.LastPrintJobRequest);
	}

	[Theory]
	[InlineData(null)]
	[InlineData(0)]
	[InlineData(1)]
	public async Task GivenPrinterWithoutPrioritiesWhenSubmittedWithPriorityThenThrowsNotSupportedBeforeSending(int? levels)
	{
		// Arrange: one level, as ippeveprinter lists, gives every job the same priority (provided by InlineData above)
		PrinterDescriptionAttributes attributes = IppPrinterHoldAndPriorityTests.CreateAbleAttributes();
		attributes.JobPrioritySupported = levels is null ? null : new IppValue<int>(levels.Value);
		FakeIppClient client = IppPrinterHoldAndPriorityTests.CreateClient(attributes);
		IppPrinter printer = IppPrinterHoldAndPriorityTests.CreatePrinter(client);
		using MemoryStream document = new MemoryStream([0x25, 0x50, 0x44, 0x46]);

		// Act
		Func<Task> submit = () => printer.SubmitAsync(PrintContent.FromPdf(document), new PrintOptions { Priority = 90 }, TestContext.Current.CancellationToken);

		// Assert
		NotSupportedException exception = await Assert.ThrowsAsync<NotSupportedException>(submit);
		Assert.Contains("priorit", exception.Message, StringComparison.OrdinalIgnoreCase);
		Assert.Null(client.LastPrintJobRequest);
	}

	[Theory]
	[InlineData("ipp:job-hold-until")]
	[InlineData("ipp:job-priority")]
	public async Task GivenVendorKeyForTheSameAttributeWhenSubmittedHeldWithPriorityThenThrowsBeforeSending(string key)
	{
		// Arrange: the typed options send these attributes (provided by InlineData above)
		FakeIppClient client = IppPrinterHoldAndPriorityTests.CreateClient(IppPrinterHoldAndPriorityTests.CreateAbleAttributes());
		IppPrinter printer = IppPrinterHoldAndPriorityTests.CreatePrinter(client);
		using MemoryStream document = new MemoryStream([0x25, 0x50, 0x44, 0x46]);

		PrintOptions options = new PrintOptions
		{
			Hold          = true,
			Priority      = 90,
			VendorOptions = new Dictionary<string, string> { [key] = "1" }
		};

		// Act
		Func<Task> submit = () => printer.SubmitAsync(PrintContent.FromPdf(document), options, TestContext.Current.CancellationToken);

		// Assert
		await Assert.ThrowsAnyAsync<ArgumentException>(submit);
		Assert.Null(client.LastPrintJobRequest);
	}

	[Theory]
	[InlineData("indefinite", true, true, null)]
	[InlineData("keyword:indefinite", true, true, null)]
	[InlineData("night", true, false, null)]
	[InlineData("no-hold", false, false, null)]
	[InlineData("indefinite", false, true, "it would print at once")]
	[InlineData("night", false, true, "it would print at once")]
	[InlineData("weekend", true, true, "it would print at once")]
	[InlineData("indefinite", true, false, "it would never print")]
	public async Task GivenVendorHoldWhenSubmittedThenItIsRefusedBeforeSendingWhereThePrinterCantHoldAndReleaseIt
	(
		string  value,
		bool    listsHolds,
		bool    listsReleaseJob,
		string? refusal
	)
	{
		// Arrange: as Hold is, as the printer would ignore a value it doesn't list and print the job at once, and keep
		// a job held indefinitely without Release-Job for good; a time of day releases itself (provided by InlineData
		// above)
		PrinterDescriptionAttributes attributes = IppPrinterHoldAndPriorityTests.CreateAbleAttributes();
		attributes.JobHoldUntilSupported = listsHolds ? new IppValue<JobHoldUntil[]>([JobHoldUntil.NoHold, JobHoldUntil.Indefinite, new JobHoldUntil("night")]) : null;

		if (!listsReleaseJob)
		{
			attributes.OperationsSupported = new IppValue<IppOperation[]>([IppOperation.PrintJob]);
		}

		FakeIppClient client = IppPrinterHoldAndPriorityTests.CreateClient(attributes);
		IppPrinter printer = IppPrinterHoldAndPriorityTests.CreatePrinter(client);
		using MemoryStream document = new MemoryStream([0x25, 0x50, 0x44, 0x46]);
		PrintOptions options = new PrintOptions { VendorOptions = new Dictionary<string, string> { ["ipp:job-hold-until"] = value } };

		// Act
		Exception? exception = await Record.ExceptionAsync(() => printer.SubmitAsync(PrintContent.FromPdf(document), options, TestContext.Current.CancellationToken));

		// Assert
		if (refusal is null)
		{
			Assert.Null(exception);
			Assert.NotNull(client.LastPrintJobRequest);
			Assert.Equal("job-hold-until", Assert.Single(client.LastVendorAttributes?.Job ?? []).Name);
		}
		else
		{
			// Its own type, so a Windows queue's IPP route refuses the job rather than leaving it to the queue
			VendorHoldNotSupportedException notSupported = Assert.IsType<VendorHoldNotSupportedException>(exception);
			Assert.Contains(refusal, notSupported.Message, StringComparison.Ordinal);
			Assert.Contains("ipp:job-hold-until", notSupported.Message, StringComparison.Ordinal);
			Assert.Null(client.LastPrintJobRequest);
		}
	}

	[Fact]
	public async Task GivenCupsVendorHoldWhenTheQueueDoesntListItThenItIsRefusedBeforeSending()
	{
		// Arrange: CUPS reads its own cups: keys too
		PrinterDescriptionAttributes attributes = IppPrinterHoldAndPriorityTests.CreateAbleAttributes();
		attributes.JobHoldUntilSupported = null;
		FakeIppClient client = IppPrinterHoldAndPriorityTests.CreateClient(attributes);
		IppPrintContext context = new IppPrintContextBuilder().WithClient(client).WithVendorOptionPrefixes(IppVendorAttributeMapper.CupsPrefixes).Build();
		IppPrinter printer = new IppPrinter(context, IppPrinterHoldAndPriorityTests.PrinterUri, new PrinterInfo { Id = "cups:office", Name = "Office" }, supportedFormats: null);
		using MemoryStream document = new MemoryStream([0x25, 0x50, 0x44, 0x46]);
		PrintOptions options = new PrintOptions { VendorOptions = new Dictionary<string, string> { ["cups:job-hold-until"] = "indefinite" } };

		// Act
		Func<Task> submit = () => printer.SubmitAsync(PrintContent.FromPdf(document), options, TestContext.Current.CancellationToken);

		// Assert
		VendorHoldNotSupportedException exception = await Assert.ThrowsAsync<VendorHoldNotSupportedException>(submit);
		Assert.Contains("cups:job-hold-until", exception.Message, StringComparison.Ordinal);
		Assert.Null(client.LastPrintJobRequest);
	}

	[Fact]
	public async Task GivenPrinterListingItsOperationsWhenJobSubmittedThenTheJobRefusesWhatItLacks()
	{
		// Arrange: found with its operations, which have no Restart-Job
		FakeIppClient client = IppPrinterHoldAndPriorityTests.CreateClient(IppPrinterHoldAndPriorityTests.CreateAbleAttributes());
		IppPrintContext context = new IppPrintContextBuilder().WithClient(client).Build();
		PrinterInfo info = new PrinterInfo { Id = "ipp:office", Name = "Office" };
		IppPrinter printer = new IppPrinter(context, IppPrinterHoldAndPriorityTests.PrinterUri, info, null, [IppOperation.PrintJob, IppOperation.HoldJob, IppOperation.ReleaseJob]);
		using MemoryStream document = new MemoryStream([0x25, 0x50, 0x44, 0x46]);
		IPrintJob job = await printer.SubmitAsync(PrintContent.FromPdf(document), PrintOptions.Default, TestContext.Current.CancellationToken);

		// Act
		bool isHeld = await job.HoldAsync(TestContext.Current.CancellationToken);
		Func<Task> restart = () => job.RestartAsync(TestContext.Current.CancellationToken);

		// Assert
		Assert.True(isHeld);
		await Assert.ThrowsAsync<NotSupportedException>(restart);
		Assert.Single(client.JobControlRequests);
	}

	[Fact]
	public void GivenAnyIppPrinterWhenItsAppliedOptionsAreReadThenTheyIncludeHoldAndPriority()
	{
		// Arrange: the catalog would refuse them otherwise
		IppPrinter printer = IppPrinterHoldAndPriorityTests.CreatePrinter(new FakeIppClient());

		// Act
		PrintOptionKinds applied = printer.AppliedOptions;

		// Assert
		Assert.True(applied.HasFlag(PrintOptionKinds.Hold));
		Assert.True(applied.HasFlag(PrintOptionKinds.Priority));
		Assert.True(applied.HasFlag(PrintOptionKinds.Borderless));
	}

	[Fact]
	public void GivenPrinterListingEverythingWhenMappedThenItHoldsRestartsAndOrdersJobs()
	{
		// Arrange
		PrinterDescriptionAttributes attributes = IppPrinterHoldAndPriorityTests.CreateAbleAttributes();

		// Act
		PrinterCapabilities capabilities = IppCapabilitiesMapper.ToCapabilities(attributes);

		// Assert
		Assert.True(capabilities.SupportsHoldingJobs);
		Assert.True(capabilities.SupportsJobPriority);
		Assert.True(capabilities.SupportsRestartingJobs);
	}

	[Theory]
	[InlineData(null, false)]
	[InlineData(0, false)]
	[InlineData(1, false)]
	[InlineData(2, true)]
	[InlineData(100, true)]
	public void GivenNumberOfPriorityLevelsWhenMappedThenOnlyMoreThanOneOrdersJobs(int? levels, bool ordersJobs)
	{
		// Arrange: job-priority-supported is the number of levels (RFC 8011 section 5.2.2.1) (provided by InlineData above)
		PrinterDescriptionAttributes attributes = IppPrinterHoldAndPriorityTests.CreateAbleAttributes();
		attributes.JobPrioritySupported = levels is null ? null : new IppValue<int>(levels.Value);

		// Act
		PrinterCapabilities capabilities = IppCapabilitiesMapper.ToCapabilities(attributes);

		// Assert
		Assert.Equal(ordersJobs, capabilities.SupportsJobPriority);
	}

	[Fact]
	public void GivenPrinterWithoutHoldJobWhenMappedThenItDoesntHoldJobs()
	{
		// Arrange: it can hold a job submitted held, but not one already queued
		PrinterDescriptionAttributes attributes = IppPrinterHoldAndPriorityTests.CreateAbleAttributes();
		attributes.OperationsSupported = new IppValue<IppOperation[]>([IppOperation.PrintJob, IppOperation.ReleaseJob]);

		// Act
		PrinterCapabilities capabilities = IppCapabilitiesMapper.ToCapabilities(attributes);

		// Assert
		Assert.False(capabilities.SupportsHoldingJobs);
		Assert.False(capabilities.SupportsRestartingJobs);
		Assert.True(capabilities.SupportsJobPriority);
	}

	[Fact]
	public void GivenPrinterThatDoesntListItsOperationsWhenMappedThenHoldingAndRestartingAreUnknown()
	{
		// Arrange
		PrinterDescriptionAttributes attributes = new PrinterDescriptionAttributes();

		// Act
		PrinterCapabilities capabilities = IppCapabilitiesMapper.ToCapabilities(attributes);

		// Assert
		Assert.Null(capabilities.SupportsHoldingJobs);
		Assert.Null(capabilities.SupportsJobPriority);
		Assert.Null(capabilities.SupportsRestartingJobs);
	}

	[Fact]
	public void GivenJobWithPriorityWhenListedThenItsPriorityIsRead()
	{
		// Arrange
		JobDescriptionAttributes job = new JobDescriptionAttributes
		{
			JobId             = new IppValue<int>(4),
			JobState          = new IppValue<JobState>(JobState.PendingHeld),
			JobPriorityActual = new IppValue<int[]>([75])
		};

		// Act
		PrintJobInfo? info = IppJobListingMapper.ToPrintJobInfo(job, "ipp:office", string.Empty, DateTimeOffset.UnixEpoch);

		// Assert
		Assert.NotNull(info);
		Assert.Equal(75, info.Priority);
		Assert.Equal(PrintJobState.Held, info.Status.State);
	}

	/// <summary>
	/// Creates the attributes of a printer that holds, releases, restarts and orders jobs.
	/// </summary>
	/// <returns>The attributes.</returns>
	private static PrinterDescriptionAttributes CreateAbleAttributes()
	{
#pragma warning disable CS0618 // Restart-Job is deprecated by RFC 8011, but CUPS supports it (ADR 0077)
		IppOperation[] operations = [IppOperation.PrintJob, IppOperation.HoldJob, IppOperation.ReleaseJob, IppOperation.RestartJob, IppOperation.SetJobAttributes];
#pragma warning restore CS0618

		return new PrinterDescriptionAttributes
		{
			OperationsSupported   = new IppValue<IppOperation[]>(operations),
			JobHoldUntilSupported = new IppValue<JobHoldUntil[]>([JobHoldUntil.NoHold, JobHoldUntil.Indefinite]),
			JobPrioritySupported  = new IppValue<int>(100)
		};
	}

	/// <summary>
	/// Counts the questions asked before a held or prioritised job: those for
	/// <see cref="IppRequestedAttributes.JobControlAttributes"/> alone.
	/// </summary>
	/// <param name="client">The fake IPP client.</param>
	/// <returns>How many were asked.</returns>
	private static int CountJobControlQuestions(FakeIppClient client)
	{
		return client.GetPrinterAttributesRequests.Count
		(
			request => request.OperationAttributes?.RequestedAttributes?.Value?.SequenceEqual(IppRequestedAttributes.JobControlAttributes) == true
		);
	}

	/// <summary>
	/// Creates a fake client on which the test printer answers with the given attributes.
	/// </summary>
	/// <param name="attributes">The printer's attributes.</param>
	/// <returns>The client.</returns>
	private static FakeIppClient CreateClient(PrinterDescriptionAttributes attributes)
	{
		FakeIppClient client = new FakeIppClient();
		client.AddPrinter(IppPrinterHoldAndPriorityTests.PrinterUri, attributes);

		return client;
	}

	/// <summary>
	/// Creates the test printer, whose operations aren't known, as for a CUPS queue.
	/// </summary>
	/// <param name="client">The fake IPP client.</param>
	/// <returns>The printer.</returns>
	private static IppPrinter CreatePrinter(FakeIppClient client)
	{
		IppPrintContext context = new IppPrintContextBuilder().WithClient(client).Build();
		PrinterInfo info = new PrinterInfo { Id = "ipp:office", Name = "Office" };

		return new IppPrinter(context, IppPrinterHoldAndPriorityTests.PrinterUri, info, supportedFormats: null);
	}
}
