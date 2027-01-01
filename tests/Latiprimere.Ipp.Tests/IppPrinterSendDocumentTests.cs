using Latiprimere.Ipp.Testing.Builders;
using Latiprimere.Ipp.Testing.Fakes;
using SharpIpp.Models.Requests;
using SharpIpp.Protocol.Models;
using Xunit;

namespace Latiprimere.Ipp.Tests;

/// <summary>
/// Several documents of raw data in one job, sent natively to a printer that takes several: Create-Job, then a
/// Send-Document for each, the last saying so; otherwise in one Print-Job (ADR 0087).
/// </summary>
public sealed class IppPrinterSendDocumentTests
{
	private static readonly Uri PrinterUri = new Uri("ipp://192.168.1.20:631/ipp/print"); // Printer under test

	[Fact]
	public async Task GivenAPrinterTakingSeveralDocumentsWhenRawDocumentsAreSubmittedThenCreateJobThenSendDocumentForEach()
	{
		// Arrange
		FakeIppClient client = IppPrinterSendDocumentTests.CreateClient(takesSeveral: true);
		client.PrintJobId = 7;
		IppPrinter printer = IppPrinterSendDocumentTests.CreatePrinter(client);

		// Act
		IPrintJob job = await printer.SubmitAsync(IppPrinterSendDocumentTests.TwoRawDocuments(), new PrintOptions { JobName = "Labels", Duplex = DuplexMode.LongEdge }, TestContext.Current.CancellationToken);

		// Assert: no Print-Job; the job's attributes on Create-Job, the documents after it, in order
		Assert.Empty(client.ReceivedDocuments);
		Assert.Equal(Sides.TwoSidedLongEdge, client.LastCreateJobRequest?.JobTemplateAttributes?.Sides?.Value);
		Assert.Equal("Labels", client.LastCreateJobRequest?.OperationAttributes?.JobName?.Value);
		Assert.Equal([[1, 2], [3, 4, 5]], client.SentDocuments);
		Assert.Equal([false, true], client.SendDocumentRequests.Select(request => request.OperationAttributes!.LastDocument));
		Assert.All(client.SendDocumentRequests, request => Assert.Equal(7, request.OperationAttributes?.JobId?.Value));
		Assert.All(client.SendDocumentRequests, request => Assert.Equal("application/octet-stream", request.OperationAttributes?.DocumentFormat?.Value.Value));
		Assert.Equal("7", job.Id);
		Assert.Empty(client.CancelJobRequests);
	}

	[Theory]
	[InlineData(null)]
	[InlineData(true)]
	public async Task GivenCopiesWhenRawDocumentsAreSubmittedToAPrinterTakingSeveralThenOnePrintJobCarriesThemAsWholeSets(bool? collate)
	{
		// Arrange: sent separately, CUPS prints each document's copies together (A A B B), whatever the job asks
		FakeIppClient client = IppPrinterSendDocumentTests.CreateClient(takesSeveral: true);
		IppPrinter printer = IppPrinterSendDocumentTests.CreatePrinter(client);

		// Act
		await printer.SubmitAsync(IppPrinterSendDocumentTests.TwoRawDocuments(), new PrintOptions { Copies = 2, Collate = collate }, TestContext.Current.CancellationToken);

		// Assert: one document, so its copies are whole sets
		Assert.Equal([1, 2, 3, 4, 5], Assert.Single(client.ReceivedDocuments));
		Assert.Equal(2, client.LastPrintJobRequest?.JobTemplateAttributes?.Copies?.Value);
		Assert.Equal(0, client.CreateJobCount);
		Assert.Empty(client.SendDocumentRequests);
	}

	[Fact]
	public async Task GivenAPrinterSayingItTakesOneDocumentAJobWhenRawDocumentsAreSubmittedThenOnePrintJobCarriesThem()
	{
		// Arrange: it lists the operations, but not several documents in a job
		FakeIppClient client = IppPrinterSendDocumentTests.CreateClient(takesSeveral: false);
		IppPrinter printer = IppPrinterSendDocumentTests.CreatePrinter(client);

		// Act
		await printer.SubmitAsync(IppPrinterSendDocumentTests.TwoRawDocuments(), PrintOptions.Default, TestContext.Current.CancellationToken);

		// Assert
		Assert.Equal([1, 2, 3, 4, 5], Assert.Single(client.ReceivedDocuments));
		Assert.Equal(0, client.CreateJobCount);
		Assert.Empty(client.SendDocumentRequests);
	}

	[Fact]
	public async Task GivenAPrinterNotListingSendDocumentWhenRawDocumentsAreSubmittedThenOnePrintJobCarriesThem()
	{
		// Arrange
		FakeIppClient client = IppPrinterSendDocumentTests.CreateClient(takesSeveral: true, operations: [0x0002, 0x0005, 0x0008]);
		IppPrinter printer = IppPrinterSendDocumentTests.CreatePrinter(client);

		// Act
		await printer.SubmitAsync(IppPrinterSendDocumentTests.TwoRawDocuments(), PrintOptions.Default, TestContext.Current.CancellationToken);

		// Assert
		Assert.Equal([1, 2, 3, 4, 5], Assert.Single(client.ReceivedDocuments));
		Assert.Equal(0, client.CreateJobCount);
	}

	[Fact]
	public async Task GivenAPrinterWhoseAttributesCantBeReadWhenRawDocumentsAreSubmittedThenOnePrintJobCarriesThem()
	{
		// Arrange: one upload works on every printer, so a printer that can't say what it takes is sent that
		FakeIppClient client = new FakeIppClient();
		client.AddPrinter(IppPrinterSendDocumentTests.PrinterUri, new PrinterDescriptionAttributes());
		IppPrinter printer = IppPrinterSendDocumentTests.CreatePrinter(client);

		// Act
		await printer.SubmitAsync(IppPrinterSendDocumentTests.TwoRawDocuments(), PrintOptions.Default, TestContext.Current.CancellationToken);

		// Assert
		Assert.Equal([1, 2, 3, 4, 5], Assert.Single(client.ReceivedDocuments));
		Assert.Equal(0, client.CreateJobCount);
	}

	[Fact]
	public async Task GivenVendorOptionsWhenRawDocumentsAreSentNativelyThenTheyGoOnCreateJob()
	{
		// Arrange
		FakeIppClient client = IppPrinterSendDocumentTests.CreateClient(takesSeveral: true);
		IppPrinter printer = IppPrinterSendDocumentTests.CreatePrinter(client);
		PrintOptions options = new PrintOptions { VendorOptions = new Dictionary<string, string> { ["ipp:print-quality"] = "5" } };

		// Act
		await printer.SubmitAsync(IppPrinterSendDocumentTests.TwoRawDocuments(), options, TestContext.Current.CancellationToken);

		// Assert
		IppVendorAttributes? sent = client.LastCreateJobVendorAttributes;
		Assert.NotNull(sent);
		Assert.Contains(sent.Job, attribute => attribute.Name == "print-quality");
	}

	[Fact]
	public async Task GivenAPrinterBusyOnCreateJobWhenRawDocumentsAreSentNativelyThenCreateJobIsSentAgain()
	{
		// Arrange
		FakeIppClient client = IppPrinterSendDocumentTests.CreateClient(takesSeveral: true);
		client.BusyCreateJobCount = 1;
		IppPrinter printer = IppPrinterSendDocumentTests.CreatePrinter(client);

		// Act
		await printer.SubmitAsync(IppPrinterSendDocumentTests.TwoRawDocuments(), PrintOptions.Default, TestContext.Current.CancellationToken);

		// Assert: one job, created on the second try, with both documents
		Assert.Equal(2, client.CreateJobCount);
		Assert.Equal([[1, 2], [3, 4, 5]], client.SentDocuments);
	}

	[Fact]
	public async Task GivenAPrinterBusyOnSendDocumentWhenRawDocumentsAreSentNativelyThenTheDocumentIsSentAgainFromItsStart()
	{
		// Arrange: the first document starts a byte into its stream
		FakeIppClient client = IppPrinterSendDocumentTests.CreateClient(takesSeveral: true);
		client.BusySendDocumentCount = 1;
		IppPrinter printer = IppPrinterSendDocumentTests.CreatePrinter(client);
		MemoryStream first = new MemoryStream([0xFF, 1, 2]) { Position = 1 };

		// Act
		await printer.SubmitAsync([PrintContent.FromRaw(first), PrintContent.FromRaw(new MemoryStream([3, 4, 5]))], PrintOptions.Default, TestContext.Current.CancellationToken);

		// Assert
		Assert.Equal([[1, 2], [1, 2], [3, 4, 5]], client.SentDocuments);
		Assert.Empty(client.CancelJobRequests);
	}

	[Fact]
	public async Task GivenASendDocumentRefusedWhenRawDocumentsAreSentNativelyThenTheJobIsCancelledAndTheRefusalThrown()
	{
		// Arrange: the second document is refused, so the job would print half a set
		FakeIppClient client = IppPrinterSendDocumentTests.CreateClient(takesSeveral: true);
		client.PrintJobId = 12;
		client.SendDocumentFailureAt = 1;
		IppPrinter printer = IppPrinterSendDocumentTests.CreatePrinter(client);

		// Act
		Func<Task> submit = () => printer.SubmitAsync(IppPrinterSendDocumentTests.TwoRawDocuments(), PrintOptions.Default, TestContext.Current.CancellationToken);

		// Assert
		PrintException exception = await Assert.ThrowsAsync<PrintException>(submit);
		Assert.Equal((int)IppStatusCode.ClientErrorDocumentFormatError, exception.NativeErrorCode);
		CancelJobRequest cancel = Assert.Single(client.CancelJobRequests);
		Assert.Equal(12, cancel.OperationAttributes?.JobId?.Value);
	}

	[Theory]
	[InlineData(0, "1 of 2")]
	[InlineData(1, "2 of 2")]
	public async Task GivenASendDocumentRefusedAsNotPossibleWhenRawDocumentsAreSentNativelyThenTheMessageSaysThePrinterGaveUpOnTheJob(int refused, string document)
	{
		// Arrange: a printer that has given up on a job waiting for its next document refuses it as not possible
		PrintException refusal = new PrintException("Rejected.") { NativeErrorCode = (int)IppStatusCode.ClientErrorNotPossible };
		FakeIppClient client = IppPrinterSendDocumentTests.CreateClient(takesSeveral: true);
		client.SendDocumentFailureAt = refused;
		client.SendDocumentFailureToThrow = refusal;
		IppPrinter printer = IppPrinterSendDocumentTests.CreatePrinter(client);

		// Act
		Func<Task> submit = () => printer.SubmitAsync(IppPrinterSendDocumentTests.TwoRawDocuments(), PrintOptions.Default, TestContext.Current.CancellationToken);

		// Assert: which document, what most likely happened, and the printer's own answer kept
		PrintException exception = await Assert.ThrowsAsync<PrintException>(submit);
		Assert.Contains(document, exception.Message, StringComparison.Ordinal);
		Assert.Contains("multiple-operation-time-out", exception.Message, StringComparison.Ordinal);
		Assert.Contains(IppPrinterSendDocumentTests.PrinterUri.ToString(), exception.Message, StringComparison.Ordinal);
		Assert.Equal((int)IppStatusCode.ClientErrorNotPossible, exception.NativeErrorCode);
		Assert.Same(refusal, exception.InnerException);
		Assert.Single(client.CancelJobRequests);
	}

	[Theory]
	[InlineData(false)]
	[InlineData(true)]
	public async Task GivenThePrinterUnreachableForALaterDocumentWhenRawDocumentsAreSentNativelyThenItIsNotReportedAsNothingSent(bool isTokenMissing)
	{
		// Arrange: the printer took the first document, then was switched off (ADR 0088)
		PrintException unreachable = isTokenMissing
			? new PrintAuthenticationException("The sign-in service is down.") { IsCredentialUnavailable = true }
			: new PrinterUnreachableException("Off.");

		FakeIppClient client = IppPrinterSendDocumentTests.CreateClient(takesSeveral: true);
		client.SendDocumentFailureAt = 1;
		client.SendDocumentFailureToThrow = unreachable;
		IppPrinter printer = IppPrinterSendDocumentTests.CreatePrinter(client);

		// Act
		Func<Task> submit = () => printer.SubmitAsync(IppPrinterSendDocumentTests.TwoRawDocuments(), PrintOptions.Default, TestContext.Current.CancellationToken);

		// Assert: part of the job may be on the printer, so it mustn't look safe to send again
		PrintException exception = await Assert.ThrowsAsync<PrintException>(submit);
		Assert.Contains("2 of 2", exception.Message, StringComparison.Ordinal);
		Assert.Contains(IppPrinterSendDocumentTests.PrinterUri.ToString(), exception.Message, StringComparison.Ordinal);
		Assert.Same(unreachable, exception.InnerException);
		Assert.Single(client.CancelJobRequests);
	}

	[Fact]
	public async Task GivenThePrinterUnreachableForTheFirstDocumentWhenRawDocumentsAreSentNativelyThenNothingWasSent()
	{
		// Arrange: Create-Job went through, but none of the documents did
		PrinterUnreachableException unreachable = new PrinterUnreachableException("Off.");
		FakeIppClient client = IppPrinterSendDocumentTests.CreateClient(takesSeveral: true);
		client.SendDocumentFailureAt = 0;
		client.SendDocumentFailureToThrow = unreachable;
		IppPrinter printer = IppPrinterSendDocumentTests.CreatePrinter(client);

		// Act
		Func<Task> submit = () => printer.SubmitAsync(IppPrinterSendDocumentTests.TwoRawDocuments(), PrintOptions.Default, TestContext.Current.CancellationToken);

		// Assert: the job held none of them, so sending it again can't print anything twice
		PrinterUnreachableException exception = await Assert.ThrowsAsync<PrinterUnreachableException>(submit);
		Assert.Same(unreachable, exception);
		Assert.Single(client.CancelJobRequests);
	}

	[Fact]
	public async Task GivenTheCallerCancelsDuringSendDocumentWhenRawDocumentsAreSentNativelyThenTheJobIsCancelled()
	{
		// Arrange
		FakeIppClient client = IppPrinterSendDocumentTests.CreateClient(takesSeveral: true);
		client.SendDocumentFailureAt = 1;
		client.SendDocumentFailureToThrow = new OperationCanceledException();
		IppPrinter printer = IppPrinterSendDocumentTests.CreatePrinter(client);

		// Act
		Func<Task> submit = () => printer.SubmitAsync(IppPrinterSendDocumentTests.TwoRawDocuments(), PrintOptions.Default, TestContext.Current.CancellationToken);

		// Assert
		await Assert.ThrowsAsync<OperationCanceledException>(submit);
		Assert.Single(client.CancelJobRequests);
	}

	[Fact]
	public async Task GivenCreateJobRefusedWhenRawDocumentsAreSentNativelyThenNothingIsSentOrCancelled()
	{
		// Arrange
		FakeIppClient client = IppPrinterSendDocumentTests.CreateClient(takesSeveral: true);
		client.CreateJobFailureToThrow = new PrintException("Refused.") { NativeErrorCode = (int)IppStatusCode.ClientErrorNotAuthorized };
		IppPrinter printer = IppPrinterSendDocumentTests.CreatePrinter(client);

		// Act
		Func<Task> submit = () => printer.SubmitAsync(IppPrinterSendDocumentTests.TwoRawDocuments(), PrintOptions.Default, TestContext.Current.CancellationToken);

		// Assert
		await Assert.ThrowsAnyAsync<PrintException>(submit);
		Assert.Empty(client.SendDocumentRequests);
		Assert.Empty(client.CancelJobRequests);
	}

	/// <summary>
	/// Gives two documents of raw data, of two bytes and three.
	/// </summary>
	/// <returns>The documents.</returns>
	private static PrintContent[] TwoRawDocuments()
	{
		return [PrintContent.FromRaw(new MemoryStream([1, 2])), PrintContent.FromRaw(new MemoryStream([3, 4, 5]))];
	}

	/// <summary>
	/// Creates a client with the printer under test, which takes raw data.
	/// </summary>
	/// <param name="takesSeveral">What it says for <c>multiple-document-jobs-supported</c>.</param>
	/// <param name="operations">The operations it lists, or <see langword="null"/> for Print-Job, Validate-Job,
	/// Create-Job, Send-Document, Cancel-Job and Get-Job-Attributes.</param>
	/// <returns>The client.</returns>
	private static FakeIppClient CreateClient(bool takesSeveral, int[]? operations = null)
	{
		FakeIppClient client = new FakeIppClient();
		int[] listed = operations ?? [0x0002, 0x0004, 0x0005, 0x0006, 0x0008, 0x0009];

		List<IppAttribute> attributes = [.. listed.Select((operation, index) => new IppAttribute(Tag.Enum, index == 0 ? "operations-supported" : string.Empty, operation))];
		attributes.Add(new IppAttribute(Tag.Boolean, "multiple-document-jobs-supported", takesSeveral));

		client.AddPrinter(IppPrinterSendDocumentTests.PrinterUri, new PrinterDescriptionAttributes());
		client.SetAttributeList(IppPrinterSendDocumentTests.PrinterUri, attributes);

		return client;
	}

	/// <summary>
	/// Creates the printer under test, as direct IPP does, retrying while the printer is busy.
	/// </summary>
	/// <param name="client">The client.</param>
	/// <returns>The printer.</returns>
	private static IppPrinter CreatePrinter(FakeIppClient client)
	{
		IppPrintContext context = new IppPrintContextBuilder()
			.WithClient(client)
			.WithDocumentFormats(IppDocumentFormats.Standard)
			.WithBusyRetryDuration(TimeSpan.FromMinutes(1))
			.Build();

		return new IppPrinter(context, IppPrinterSendDocumentTests.PrinterUri, new PrinterInfo { Id = "ipp:x", Name = "x" }, ["application/octet-stream"]);
	}
}
