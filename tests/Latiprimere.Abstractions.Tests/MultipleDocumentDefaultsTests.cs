using Latiprimere.Abstractions.Tests.Fakes;
using Xunit;

namespace Latiprimere.Abstractions.Tests;

/// <summary>
/// Several documents in one job: the default implementation for a printer of an application's own, and the checks of
/// the list every print system shares (ADR 0087).
/// </summary>
public sealed class MultipleDocumentDefaultsTests
{
	[Fact]
	public async Task GivenOneDocumentWhenPrinterOfYourOwnSubmitsListThenSubmitsItAlone()
	{
		// Arrange
		MinimalPrinter minimal = new MinimalPrinter();
		IPrinter printer = minimal;
		using MemoryStream stream = new MemoryStream([1, 2, 3]);
		PrintContent document = PrintContent.FromPdf(stream);
		PrintOptions options = new PrintOptions { Copies = 2 };

		// Act
		IPrintJob job = await printer.SubmitAsync([document], options, TestContext.Current.CancellationToken);

		// Assert
		(PrintContent Content, PrintOptions Options) submitted = Assert.Single(minimal.Submitted);
		Assert.Same(document, submitted.Content);
		Assert.Same(options, submitted.Options);
		Assert.Equal("7", job.Id);
	}

	[Fact]
	public async Task GivenTwoDocumentsWhenPrinterOfYourOwnSubmitsListThenThrowsNotSupportedNamingThePrinter()
	{
		// Arrange
		MinimalPrinter minimal = new MinimalPrinter();
		IPrinter printer = minimal;
		using MemoryStream cover = new MemoryStream([1]);
		using MemoryStream body = new MemoryStream([2]);

		// Act
		Func<Task> submit = () => printer.SubmitAsync([PrintContent.FromPdf(cover), PrintContent.FromPdf(body)], PrintOptions.Default, TestContext.Current.CancellationToken);

		// Assert
		NotSupportedException exception = await Assert.ThrowsAsync<NotSupportedException>(submit);
		Assert.Contains("own:office", exception.Message, StringComparison.Ordinal);
		Assert.Empty(minimal.Submitted);
	}

	[Fact]
	public async Task GivenNullListWhenSubmittedThenThrowsArgumentNullException()
	{
		// Arrange
		IPrinter printer = new MinimalPrinter();

		// Act
		Func<Task> submit = () => printer.SubmitAsync((IReadOnlyList<PrintContent>)null!, PrintOptions.Default, TestContext.Current.CancellationToken);

		// Assert
		ArgumentNullException exception = await Assert.ThrowsAsync<ArgumentNullException>(submit);
		Assert.Equal("documents", exception.ParamName);
	}

	[Fact]
	public async Task GivenNullOptionsWhenListSubmittedThenThrowsArgumentNullException()
	{
		// Arrange
		IPrinter printer = new MinimalPrinter();
		using MemoryStream stream = new MemoryStream([1]);

		// Act
		Func<Task> submit = () => printer.SubmitAsync([PrintContent.FromPdf(stream)], null!, TestContext.Current.CancellationToken);

		// Assert
		ArgumentNullException exception = await Assert.ThrowsAsync<ArgumentNullException>(submit);
		Assert.Equal("options", exception.ParamName);
	}

	[Fact]
	public async Task GivenEmptyListWhenSubmittedThenThrowsArgumentException()
	{
		// Arrange
		MinimalPrinter minimal = new MinimalPrinter();
		IPrinter printer = minimal;

		// Act
		Func<Task> submit = () => printer.SubmitAsync([], PrintOptions.Default, TestContext.Current.CancellationToken);

		// Assert
		ArgumentException exception = await Assert.ThrowsAsync<ArgumentException>(submit);
		Assert.Equal("documents", exception.ParamName);
		Assert.Empty(minimal.Submitted);
	}

	[Fact]
	public async Task GivenListWithNullDocumentWhenSubmittedThenThrowsArgumentException()
	{
		// Arrange
		IPrinter printer = new MinimalPrinter();
		using MemoryStream stream = new MemoryStream([1]);

		// Act
		Func<Task> submit = () => printer.SubmitAsync([PrintContent.FromPdf(stream), null!], PrintOptions.Default, TestContext.Current.CancellationToken);

		// Assert
		ArgumentException exception = await Assert.ThrowsAsync<ArgumentException>(submit);
		Assert.Equal("documents", exception.ParamName);
	}

	[Fact]
	public async Task GivenSameDocumentTwiceWhenSubmittedThenThrowsArgumentException()
	{
		// Arrange
		IPrinter printer = new MinimalPrinter();
		using MemoryStream stream = new MemoryStream([1]);
		PrintContent document = PrintContent.FromPdf(stream);

		// Act
		Func<Task> submit = () => printer.SubmitAsync([document, document], PrintOptions.Default, TestContext.Current.CancellationToken);

		// Assert
		ArgumentException exception = await Assert.ThrowsAsync<ArgumentException>(submit);
		Assert.Equal("documents", exception.ParamName);
	}

	[Fact]
	public async Task GivenSameStreamInTwoDocumentsWhenSubmittedThenThrowsArgumentException()
	{
		// Arrange
		IPrinter printer = new MinimalPrinter();
		using MemoryStream stream = new MemoryStream([1]);

		// Act
		Func<Task> submit = () => printer.SubmitAsync([PrintContent.FromPdf(stream), PrintContent.FromRaw(stream)], PrintOptions.Default, TestContext.Current.CancellationToken);

		// Assert
		ArgumentException exception = await Assert.ThrowsAsync<ArgumentException>(submit);
		Assert.Equal("documents", exception.ParamName);
	}

	[Fact]
	public void GivenDefaultCapabilitiesWhenReadThenWhetherSeveralDocumentsGoInOneJobIsNotKnown()
	{
		// Arrange
		PrinterCapabilities capabilities = new PrinterCapabilities();

		// Act
		bool? supports = capabilities.SupportsMultipleDocuments;

		// Assert
		Assert.Null(supports);
	}
}
