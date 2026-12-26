using System.Diagnostics;
using Latiprimere.Testing.Fakes;
using Latiprimere.Tests.Builders;
using Latiprimere.Tests.Fakes;
using Xunit;

namespace Latiprimere.Tests;

/// <summary>
/// Several documents in one job through the catalog's printers, which check the job's settings and record it as they
/// do one document's (ADR 0087).
/// </summary>
public sealed class CatalogMultipleDocumentTests
{
	[Fact]
	public async Task GivenTwoDocumentsWhenSubmittedThroughTheCatalogThenThePrintSystemGetsBothInOneJob()
	{
		// Arrange
		FakePrinter adapterPrinter = new FakePrinter(new PrinterInfoBuilder().WithId("office").Build());
		IPrinter printer = await CatalogMultipleDocumentTests.GetPrinterAsync("Fake", adapterPrinter);
		using MemoryStream cover = new MemoryStream([0x25]);
		using MemoryStream body = new MemoryStream([0x25]);
		PrintContent[] documents = [PrintContent.FromPdf(cover), PrintContent.FromPdf(body)];

		// Act
		IPrintJob job = await printer.SubmitAsync(documents, PrintOptions.Default, TestContext.Current.CancellationToken);

		// Assert
		IReadOnlyList<PrintContent> submitted = Assert.Single(adapterPrinter.SubmittedLists);
		Assert.Equal(documents, submitted);
		Assert.Equal("office", job.PrinterId);
	}

	[Fact]
	public async Task GivenSettingThePrinterDoesNotApplyWhenDocumentsSubmittedThenRefusedBeforeAnythingIsSent()
	{
		// Arrange
		FakePrinter adapterPrinter = new FakePrinter(new PrinterInfoBuilder().WithId("office").Build())
		{
			AppliedOptions = PrintOptionKinds.JobName
		};

		IPrinter printer = await CatalogMultipleDocumentTests.GetPrinterAsync("Fake", adapterPrinter);
		using MemoryStream cover = new MemoryStream([0x25]);
		using MemoryStream body = new MemoryStream([0x25]);

		// Act
		Func<Task> submit = () => printer.SubmitAsync([PrintContent.FromPdf(cover), PrintContent.FromPdf(body)], new PrintOptions { Copies = 2 }, TestContext.Current.CancellationToken);

		// Assert
		NotSupportedException exception = await Assert.ThrowsAsync<NotSupportedException>(submit);
		Assert.Contains("Copies", exception.Message, StringComparison.Ordinal);
		Assert.Empty(adapterPrinter.SubmittedLists);
	}

	[Fact]
	public async Task GivenEmptyListWhenSubmittedThroughTheCatalogThenThrowsArgumentExceptionBeforeAnythingIsSent()
	{
		// Arrange
		FakePrinter adapterPrinter = new FakePrinter(new PrinterInfoBuilder().WithId("office").Build());
		IPrinter printer = await CatalogMultipleDocumentTests.GetPrinterAsync("Fake", adapterPrinter);

		// Act
		Func<Task> submit = () => printer.SubmitAsync([], PrintOptions.Default, TestContext.Current.CancellationToken);

		// Assert
		ArgumentException exception = await Assert.ThrowsAsync<ArgumentException>(submit);
		Assert.Equal("documents", exception.ParamName);
		Assert.Empty(adapterPrinter.SubmittedLists);
	}

	[Fact]
	public async Task GivenAListenerWhenTwoDocumentsAreSubmittedThenTheSpanHasTheFirstFormatAndTheCount()
	{
		// Arrange
		using TelemetryRecorder recorder = new TelemetryRecorder();
		string system = "Multi-" + Guid.NewGuid().ToString("N");
		IPrinter printer = await CatalogMultipleDocumentTests.GetPrinterAsync(system, new FakePrinter(new PrinterInfoBuilder().WithId("office").Build()));
		using MemoryStream body = new MemoryStream([0x25]);

		// Act
		await printer.SubmitAsync([PrintContent.FromText("Cover"), PrintContent.FromPdf(body)], PrintOptions.Default, TestContext.Current.CancellationToken);

		// Assert
		Activity span = Assert.Single(recorder.FindSpans("latiprimere.job.submit", "latiprimere.print_system", system));
		Assert.Equal("text", span.GetTagItem("latiprimere.document.format"));
		Assert.Equal(2, span.GetTagItem("latiprimere.document.count"));
	}

	private static async Task<IPrinter> GetPrinterAsync(string system, FakePrinter printer)
	{
		PrinterCatalog catalog = new PrinterCatalog([new FakePrintSystem(system, isSupported: true, printer)]);

		return await catalog.GetPrinterAsync(printer.Info.Id, TestContext.Current.CancellationToken);
	}
}
