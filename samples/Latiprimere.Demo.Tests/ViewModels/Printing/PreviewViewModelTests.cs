using System.Text;
using Latiprimere.Demo.Tests.Fakes;
using Latiprimere.Demo.ViewModels.Printing;
using Latiprimere.Dialogs.Avalonia;
using Latiprimere.Preview;
using Xunit;

namespace Latiprimere.Demo.Tests.ViewModels.Printing;

/// <summary>
/// What the Print tab gives Latiprimere's preview to show, and what it shows itself: raw data as text, and that PDFium
/// is needed. How the pages look is tested with the control.
/// </summary>
public sealed class PreviewViewModelTests
{
	[Fact]
	public async Task GivenAnotherDocumentWhenOpenedThenItIsShownInPlaceOfTheLastWithTheSameRenderer()
	{
		// Arrange
		FakeRasterizer rasterizer = new FakeRasterizer();
		PreviewViewModel preview = new PreviewViewModel(() => rasterizer);
		await preview.OpenAsync(PreviewViewModelTests.Document(DocumentFormat.Pdf, "%PDF-1.7"), TestContext.Current.CancellationToken);
		(PrintSource? source, PrintPreview? renderer) = (preview.Source, preview.Renderer);

		// Act
		await preview.OpenAsync(PreviewViewModelTests.Document(DocumentFormat.Text, "Hello"), TestContext.Current.CancellationToken);

		// Assert
		Assert.NotNull(source);
		Assert.NotNull(preview.Source);
		Assert.NotSame(source, preview.Source);
		Assert.NotNull(renderer);
		Assert.Same(renderer, preview.Renderer);
		Assert.Null(preview.Message);
		Assert.Null(preview.Note);
	}

	[Fact]
	public async Task GivenPdfiumBuiltAgainWhenADocumentIsOpenedThenItIsDrawnWithTheNewOne()
	{
		// Arrange
		FakeRasterizer rasterizer = new FakeRasterizer();
		PreviewViewModel preview = new PreviewViewModel(() => rasterizer);
		await preview.OpenAsync(PreviewViewModelTests.Document(DocumentFormat.Pdf, "%PDF-1.7"), TestContext.Current.CancellationToken);
		PrintPreview? renderer = preview.Renderer;

		// Act
		rasterizer = new FakeRasterizer();
		await preview.OpenAsync(PreviewViewModelTests.Document(DocumentFormat.Pdf, "%PDF-1.7"), TestContext.Current.CancellationToken);

		// Assert
		Assert.NotSame(renderer, preview.Renderer);
	}

	/// <summary>
	/// Text is laid out as a PDF, as it prints, so it needs PDFium too.
	/// </summary>
	/// <param name="format">The document's format.</param>
	[Theory]
	[InlineData(DocumentFormat.Pdf)]
	[InlineData(DocumentFormat.Text)]
	public async Task GivenNoPdfiumWhenADocumentIsOpenedThenItSaysItIsNeeded(DocumentFormat format)
	{
		// Arrange
		PreviewViewModel preview = new PreviewViewModel(() => null);

		// Act
		await preview.OpenAsync(PreviewViewModelTests.Document(format, "Hello"), TestContext.Current.CancellationToken);

		// Assert
		Assert.Contains("PDFium", preview.Message, StringComparison.Ordinal);
		Assert.Null(preview.Source);
	}

	[Fact]
	public async Task GivenRawDataWhenOpenedThenItIsTextWithItsControlBytesInAngleBrackets()
	{
		// Arrange
		PreviewViewModel preview = new PreviewViewModel(() => null);
		string raw = "\u001B@Hello\r\n" + new string('x', PreviewViewModel.MaxRawBytes);

		// Act
		await preview.OpenAsync(PreviewViewModelTests.Document(DocumentFormat.Raw, raw), TestContext.Current.CancellationToken);

		// Assert: the start of it, 9 bytes and as many of the rest as there is room for
		Assert.Equal("<1B>@Hello\n" + new string('x', PreviewViewModel.MaxRawBytes - 9), preview.RawText);
		Assert.NotNull(preview.Note);
		Assert.Null(preview.Source);
	}

	[Fact]
	public async Task GivenARawFileThatIsGoneWhenOpenedThenItSaysWhy()
	{
		// Arrange
		PreviewViewModel preview = new PreviewViewModel(() => null);
		JobDocumentViewModel gone = new JobDocumentViewModel("label.zpl", DocumentFormat.Raw, () => throw new FileNotFoundException("It is gone."));

		// Act
		await preview.OpenAsync(gone, TestContext.Current.CancellationToken);

		// Assert
		Assert.Equal("It is gone.", preview.Message);
		Assert.Null(preview.RawText);
	}

	[Fact]
	public async Task GivenRawDataShownWhenThereIsNoDocumentThenNothingOfItStays()
	{
		// Arrange
		PreviewViewModel preview = new PreviewViewModel(() => null);
		await preview.OpenAsync(PreviewViewModelTests.Document(DocumentFormat.Raw, "^XA"), TestContext.Current.CancellationToken);

		// Act
		await preview.OpenAsync(null, TestContext.Current.CancellationToken);

		// Assert
		Assert.Null(preview.RawText);
		Assert.Null(preview.Note);
	}

	/// <summary>
	/// Makes a document.
	/// </summary>
	/// <param name="format">Its format.</param>
	/// <param name="text">What it holds.</param>
	/// <returns>The document.</returns>
	private static JobDocumentViewModel Document(DocumentFormat format, string text)
	{
		return new JobDocumentViewModel("Document", format, () =>
		{
			MemoryStream stream = new MemoryStream(Encoding.UTF8.GetBytes(text));
			PrintContent content = format switch
			{
				DocumentFormat.Pdf => PrintContent.FromPdf(stream),
				DocumentFormat.Raw => PrintContent.FromRaw(stream),
				_ => PrintContent.FromText(stream, Encoding.UTF8)
			};

			return new OpenedContent(content, stream);
		});
	}
}
