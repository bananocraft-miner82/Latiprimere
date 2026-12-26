using Latiprimere.Documents.Templates;
using Latiprimere.Documents.Tests.Templates;
using Xunit;

namespace Latiprimere.Documents.Tests;

/// <summary>
/// Printing a document or a filled template in one call (ADR 0078's amendment of 2026-12-21): the document's PDF, on
/// its page's paper unless the options give another.
/// </summary>
public sealed class DocumentPrintingTests
{
	[Fact]
	public async Task GivenADocumentWhenPrintedThenItsPdfIsSubmittedOnItsPagesPaper()
	{
		// Arrange
		RecordingPrinter printer = new RecordingPrinter();
		Document document = Document.Create(PageSettings.For(MediaSize.A6), builder => builder.Content(content => content.Text("Hello")));

		// Act
		IPrintJob job = await printer.PrintAsync(document);

		// Assert
		Assert.Equal("1", job.Id);
		Assert.Equal(DocumentFormat.Pdf, printer.Content!.Format);
		Assert.Equal(document.ToPdf(), printer.Bytes);
		Assert.Equal(MediaSize.A6, printer.Options!.MediaSize);
	}

	[Fact]
	public async Task GivenOptionsWithPaperWhenADocumentIsPrintedThenTheirsIsKept()
	{
		// Arrange
		RecordingPrinter printer = new RecordingPrinter();
		Document document = Document.Create(PageSettings.For(MediaSize.A6), builder => builder.Content(content => content.Text("Hello")));
		PrintOptions options = new PrintOptions { MediaSize = MediaSize.A4, Copies = 2 };

		// Act
		await printer.PrintAsync(document, options, CancellationToken.None);

		// Assert
		Assert.Equal(options, printer.Options);
	}

	[Fact]
	public async Task GivenARollWhenPrintedThenThePaperIsAsLongAsItsLongestPage()
	{
		// Arrange — the second page is longer
		RecordingPrinter printer = new RecordingPrinter();
		Document document = Document.Create(PageSettings.ForRoll(Length.FromMillimeters(80)), builder => builder.Content(content =>
		{
			content.Spacer(Length.FromMillimeters(30));
			content.PageBreak();
			content.Spacer(Length.FromMillimeters(50.123));
		}));

		// Act
		await printer.PrintAsync(document);

		// Assert — the margins too, up to the next hundredth
		Assert.Equal(MediaSize.Custom(80, 60.13), printer.Options!.MediaSize);
		Assert.Equal(printer.Options.MediaSize, document.GetPaper());
		Assert.Equal(document.ToPdf(), printer.Bytes);
	}

	[Fact]
	public async Task GivenATemplateAndAModelWhenPrintedThenTheFilledDocumentIsSubmitted()
	{
		// Arrange
		RecordingPrinter printer = new RecordingPrinter();
		DocumentTemplate<TestOrder> template = DocumentTemplate.Create(TestModels.Order, PageSettings.For(MediaSize.A6), document => document.Content(content => content.Text(Placeholder.For("Number"))));
		TestOrder order = TestModels.MakeOrder();

		// Act
		await printer.PrintAsync(template, order);

		// Assert
		Assert.Equal(template.Build(order).ToPdf(), printer.Bytes);
		Assert.Equal(MediaSize.A6, printer.Options!.MediaSize);
	}

	[Fact]
	public async Task GivenNothingToPrintWhenPrintedThenThrowsArgumentNullException()
	{
		// Arrange
		RecordingPrinter printer = new RecordingPrinter();
		DocumentTemplate<TestOrder> template = DocumentTemplate.Create(TestModels.Order, PageSettings.For(MediaSize.A6), document => document.Content(content => content.Text("Slip")));

		// Act and assert
		await Assert.ThrowsAsync<ArgumentNullException>(() => printer.PrintAsync((Document)null!));
		await Assert.ThrowsAsync<ArgumentNullException>(() => printer.PrintAsync(template, null!));
		await Assert.ThrowsAsync<ArgumentNullException>(() => ((IPrinter)null!).PrintAsync(template, TestModels.MakeOrder()));
		Assert.Null(printer.Content);
	}

	/// <summary>
	/// A printer that keeps what it's sent.
	/// </summary>
	private sealed class RecordingPrinter : IPrinter
	{
		/// <summary>Gets the printer's description.</summary>
		public PrinterInfo Info { get; } = new PrinterInfo { Id = "test:recording", Name = "Recording" };

		/// <summary>Gets the content last sent.</summary>
		public PrintContent? Content { get; private set; }

		/// <summary>Gets the content's bytes.</summary>
		public byte[]? Bytes { get; private set; }

		/// <summary>Gets the options last sent.</summary>
		public PrintOptions? Options { get; private set; }

		/// <inheritdoc />
		public Task<IPrintJob> SubmitAsync(PrintContent content, PrintOptions options, CancellationToken cancellationToken = default)
		{
			using MemoryStream bytes = new MemoryStream();
			content.Content.CopyTo(bytes);
			this.Content = content;
			this.Bytes = bytes.ToArray();
			this.Options = options;

			return Task.FromResult<IPrintJob>(new RecordedJob("1", this.Info.Id));
		}

		/// <inheritdoc />
		public Task<IPrintJob?> GetJobAsync(string jobId, CancellationToken cancellationToken = default)
		{
			return Task.FromResult<IPrintJob?>(null);
		}

		/// <inheritdoc />
		public Task<PrinterCapabilities> GetCapabilitiesAsync(CancellationToken cancellationToken = default)
		{
			return Task.FromResult(new PrinterCapabilities());
		}
	}

	/// <summary>
	/// A job the recording printer was given.
	/// </summary>
	/// <param name="Id">The job's id.</param>
	/// <param name="PrinterId">The printer's id.</param>
	private sealed record RecordedJob(string Id, string PrinterId) : IPrintJob
	{
		/// <inheritdoc />
		public Task<PrintJobStatus> GetStatusAsync(CancellationToken cancellationToken = default)
		{
			throw new NotSupportedException();
		}

		/// <inheritdoc />
		public Task<bool> CancelAsync(CancellationToken cancellationToken = default)
		{
			return Task.FromResult(false);
		}
	}
}
