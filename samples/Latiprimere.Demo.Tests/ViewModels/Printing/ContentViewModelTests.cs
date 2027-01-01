using System.Text;
using Latiprimere.Demo.Tests.Fakes;
using Latiprimere.Demo.Tests.Fixtures;
using Latiprimere.Demo.ViewModels.Printing;
using Latiprimere.Rendering;
using Latiprimere.Rendering.Pdfium;
using Xunit;

namespace Latiprimere.Demo.Tests.ViewModels.Printing;

public sealed class ContentViewModelTests
{
	[Theory]
	[InlineData("invoice.PDF", "Pdf")]
	[InlineData("photo.jpeg", "Jpeg")]
	[InlineData("logo.png", "Png")]
	[InlineData("notes.txt", "Text")]
	[InlineData("label.zpl", "Raw")]
	public void GivenAFileWhenChosenThenItsKindComesFromItsExtension(string name, string kind)
	{
		// Arrange — name is a file with one of the extensions the demo knows
		ContentViewModel content = new ContentViewModel(new FakeViewServices(), () => null);

		// Act
		content.SetFile(Path.Combine(Path.GetTempPath(), name));

		// Assert
		Assert.Equal(Enum.Parse<ContentKind>(kind), content.Kind);
		Assert.Equal(name, content.ContentName);
		Assert.True(content.IsReady);
	}

	[Fact]
	public void GivenAFileWithAnExtensionTheDemoDoesNotKnowWhenChosenThenTheKindIsKept()
	{
		// Arrange
		ContentViewModel content = new ContentViewModel(new FakeViewServices(), () => null);

		content.SelectedKind = content.Kinds.Single(choice => (ContentKind)choice.Value! == ContentKind.Png);

		// Act
		content.SetFile(Path.Combine(Path.GetTempPath(), "scan.dat"));

		// Assert
		Assert.Equal(ContentKind.Png, content.Kind);
	}

	[Fact]
	public async Task GivenAFilePickedWhenTheDialogAnswersThenItIsChosen()
	{
		// Arrange
		FakeViewServices dialogs = new FakeViewServices { FileToPrint = Path.Combine(Path.GetTempPath(), "invoice.pdf") };
		ContentViewModel content = new ContentViewModel(dialogs, () => null);

		// Act
		await content.PickFileCommand.ExecuteAsync(null);

		// Assert
		Assert.Equal(dialogs.FileToPrint, content.FilePath);
	}

	[Fact]
	public void GivenTypedTextWhenOpenedThenItIsTextWithNoFile()
	{
		// Arrange
		ContentViewModel content = ContentViewModelTests.Text();

		content.UseTypedText = true;
		content.TypedText = "Hello";

		// Act
		using OpenedContent opened = content.Open();

		// Assert
		Assert.Equal(DocumentFormat.Text, opened.Content.Format);
		Assert.Equal(Encoding.UTF8.CodePage, opened.Content.TextEncoding?.CodePage);
		Assert.Equal("Typed text", content.ContentName);
	}

	[Fact]
	public void GivenATextFileInWindows1252WhenOpenedThenItKeepsThatEncoding()
	{
		// Arrange
		using TemporaryDirectory folder = new TemporaryDirectory();
		string path = Path.Combine(folder.FullPath, "notes.txt");
		ContentViewModel content = new ContentViewModel(new FakeViewServices(), () => null);

		File.WriteAllText(path, "Café");
		content.SetFile(path);
		content.SelectedEncoding = content.Encodings[2];

		// Act
		using OpenedContent opened = content.Open();

		// Assert
		Assert.Equal(1252, opened.Content.TextEncoding!.CodePage);
	}

	[Fact]
	public void GivenAPdfWithAPasswordWhenOpenedThenTheContentCarriesIt()
	{
		// Arrange
		using TemporaryDirectory folder = new TemporaryDirectory();
		string path = Path.Combine(folder.FullPath, "secret.pdf");
		ContentViewModel content = new ContentViewModel(new FakeViewServices(), () => null);

		File.WriteAllText(path, "%PDF-1.7");
		content.SetFile(path);
		content.Password = "1234";

		// Act
		using OpenedContent opened = content.Open();

		// Assert
		Assert.Equal(DocumentFormat.Pdf, opened.Content.Format);
		Assert.Equal("1234", opened.Content.Password);
	}

	[Fact]
	public void GivenTheReceiptSampleWhenOpenedThenItIsRawEscPos()
	{
		// Arrange
		ContentViewModel content = new ContentViewModel(new FakeViewServices(), () => null);

		content.SelectedKind = content.Kinds.Single(choice => (ContentKind)choice.Value! == ContentKind.Raw);
		content.SelectedRawSource = content.RawSources[2];

		// Act
		using OpenedContent opened = content.Open();
		using MemoryStream bytes = new MemoryStream();

		opened.Content.Content.CopyTo(bytes);

		// Assert: it starts with ESC @ and code page 858 (Epson's table 19), and ends with GS V, the cut
		byte[] receipt = bytes.ToArray();

		Assert.Equal(DocumentFormat.Raw, opened.Content.Format);
		Assert.Equal([0x1B, 0x40, 0x1B, 0x74, 19], receipt[..5]);
		Assert.Equal([0x1D, 0x56, 0x41, 0x00], receipt[^4..]);
	}

	[Fact]
	public void GivenTheLabelSampleWhenOpenedThenItIsZplBuiltWithItsBarcodeAndQrCode()
	{
		// Arrange
		ContentViewModel content = new ContentViewModel(new FakeViewServices(), () => null);

		content.SelectedKind = content.Kinds.Single(choice => (ContentKind)choice.Value! == ContentKind.Raw);
		content.SelectedRawSource = content.RawSources[1];

		// Act
		using OpenedContent opened = content.Open();
		using MemoryStream bytes = new MemoryStream();

		opened.Content.Content.CopyTo(bytes);

		// Assert
		string label = Encoding.UTF8.GetString(bytes.ToArray());

		Assert.StartsWith("^XA\n^CI28\n^PW799\n^LL480\n", label, StringComparison.Ordinal);
		Assert.Contains("^FDLatiprimere Demo^FS", label, StringComparison.Ordinal);
		Assert.Contains("^BCN,80,Y,N,N,A^FD1234567890^FS", label, StringComparison.Ordinal);
		Assert.Contains("^BQN,2,4^FDMA,https://github.com/", label, StringComparison.Ordinal);
		Assert.EndsWith("^XZ\n", label, StringComparison.Ordinal);
	}

	[Fact]
	public void GivenAFileOpenedWhenDisposedThenTheFileIsClosed()
	{
		// Arrange
		using TemporaryDirectory folder = new TemporaryDirectory();
		string path = Path.Combine(folder.FullPath, "photo.png");
		ContentViewModel content = new ContentViewModel(new FakeViewServices(), () => null);

		File.WriteAllBytes(path, [0x89, 0x50]);
		content.SetFile(path);

		OpenedContent opened = content.Open();

		// Act
		opened.Dispose();

		// Assert: closed, so it can be deleted
		File.Delete(path);
		Assert.False(File.Exists(path));
	}

	[Fact]
	public void GivenNothingChosenWhenOpenedThenThrowsInvalidOperationException()
	{
		// Arrange
		ContentViewModel content = new ContentViewModel(new FakeViewServices(), () => null);

		// Act
		Exception? exception = Record.Exception(() => content.Open());

		// Assert
		Assert.False(content.IsReady);
		Assert.IsType<InvalidOperationException>(exception);
	}

	[Fact]
	public void GivenRawDataWhenItsFormatIsCheckedThenWarnsItGoesAsItIs()
	{
		// Arrange
		ContentViewModel content = new ContentViewModel(new FakeViewServices(), () => null);

		content.SetFile(Path.Combine(Path.GetTempPath(), "label.zpl"));

		// Act
		string? warning = content.FormatWarning([DocumentFormat.Pdf]);

		// Assert
		Assert.Contains("as it is", warning, StringComparison.Ordinal);
	}

	[Theory]
	[InlineData(new[] { DocumentFormat.Pdf, DocumentFormat.Jpeg }, false)]
	[InlineData(new[] { DocumentFormat.Pdf }, true)]
	[InlineData(new DocumentFormat[0], false)]
	public void GivenAnImageWhenItsFormatIsCheckedThenWarnsOnlyWhenThePrinterListsOthers(DocumentFormat[] listed, bool warns)
	{
		// Arrange — listed is what the printer lists: JPEG among others, other formats only, or nothing reported
		ContentViewModel content = new ContentViewModel(new FakeViewServices(), () => null);

		content.SetFile(Path.Combine(Path.GetTempPath(), "photo.jpg"));

		// Act
		string? warning = content.FormatWarning(listed);

		// Assert
		Assert.Equal(warns, warning != null);
	}

	[Theory]
	[InlineData("packing-slip")]
	[InlineData("invoice")]
	[InlineData("shipping-label")]
	[InlineData("receipt")]
	[InlineData("thank-you-note")]
	public void GivenADocumentSampleWhenChosenThenItIsBuiltAsPdf(string sample)
	{
		// Arrange — sample is one of the demo's documents
		ContentViewModel content = ContentViewModelTests.Document();

		// Act
		content.SelectedDocumentSource = content.DocumentSources.Single(choice => (string?)choice.Value == sample);

		// Assert
		Assert.True(content.IsReady);
		Assert.Null(content.DocumentProblem);
		Assert.Equal(DocumentFormat.Pdf, content.Format);
		Assert.Equal("%PDF-"u8.ToArray(), content.BuildDocument()[..5]);
	}

	[Theory]
	[InlineData("shipping-label", 1, "^XA", 102)]
	[InlineData("receipt", 3, "\u001B@", 80)]
	public void GivenADocumentSentInThePrintersLanguageWhenOpenedThenItIsRawAndPreviewedAsPdfOnItsOwnPaper(string sample, int output, string start, double width)
	{
		// Arrange
		PdfiumRasterizer rasterizer = new PdfiumRasterizer();
		ContentViewModel content = ContentViewModelTests.Document(rasterizer: () => rasterizer);
		content.SelectedDocumentSource = content.DocumentSources.Single(choice => (string?)choice.Value == sample);

		// Act
		content.SelectedDocumentOutput = content.DocumentOutputs[output];

		// Assert
		using OpenedContent opened = content.Open();
		using MemoryStream sent = new MemoryStream();
		opened.Content.Content.CopyTo(sent);
		Assert.Null(content.DocumentProblem);
		Assert.True(content.IsDocumentSentRaw);
		Assert.Equal(DocumentFormat.Raw, content.Format);
		Assert.Equal(DocumentFormat.Raw, opened.Content.Format);
		Assert.StartsWith(start, Encoding.Latin1.GetString(sent.ToArray()), StringComparison.Ordinal);
		Assert.Equal("%PDF-"u8.ToArray(), content.BuildDocument()[..5]);
		Assert.Equal(DocumentFormat.Pdf, content.CaptureForPreview()!.Format);
		Assert.NotNull(content.FormatWarning([DocumentFormat.Pdf]));
		Assert.Equal(width, content.RawPaper!.WidthMillimeters);

		content.SelectedDocumentOutput = content.DocumentOutputs[0];
		Assert.Null(content.RawPaper);
	}

	[Fact]
	public void GivenAReceiptWiderThanThePaperWhenSentAsEscPosThenItSaysSoUntilItIsSentAsPdf()
	{
		// Arrange: 80 mm paper's receipt, on a printer for 58 mm
		PdfiumRasterizer rasterizer = new PdfiumRasterizer();
		ContentViewModel content = ContentViewModelTests.Document(rasterizer: () => rasterizer);
		content.SelectedDocumentSource = content.DocumentSources.Single(choice => (string?)choice.Value == "receipt");

		// Act
		content.SelectedDocumentOutput = content.DocumentOutputs[4];

		// Assert
		Assert.NotNull(content.DocumentProblem);
		Assert.False(content.IsReady);

		content.SelectedDocumentOutput = content.DocumentOutputs[0];
		Assert.Null(content.DocumentProblem);
		Assert.True(content.IsReady);
	}

	[Fact]
	public void GivenNoPdfiumWhenADocumentIsSentAsZplThenItSaysItNeedsIt()
	{
		// Arrange
		ContentViewModel content = ContentViewModelTests.Document();

		// Act
		content.SelectedDocumentOutput = content.DocumentOutputs[1];

		// Assert
		Assert.Contains("PDFium", content.DocumentProblem, StringComparison.Ordinal);
		Assert.False(content.IsReady);
	}

	[Fact]
	public async Task GivenTheSampleSavedAsATemplateWhenOpenedThenItsPlaceholdersAreListedAndItIsFilledFromTheSampleOrder()
	{
		// Arrange
		string path = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N") + ".lpdt");
		ContentViewModel content = ContentViewModelTests.Document(new FakeViewServices { TemplateFile = path });

		try
		{
			// Act
			await content.SaveSampleTemplateCommand.ExecuteAsync(null);

			// Assert
			Assert.True(content.IsTemplateFile);
			Assert.Equal(path, content.FilePath);
			Assert.Contains("ShipTo.Name", content.Placeholders, StringComparison.Ordinal);
			Assert.Contains("Lines", content.Placeholders, StringComparison.Ordinal);
			Assert.True(content.IsReady);
			Assert.Equal("%PDF-"u8.ToArray(), content.BuildDocument()[..5]);
		}
		finally
		{
			File.Delete(path);
		}
	}

	[Fact]
	public async Task GivenJsonWithoutTheTemplatesNamesWhenChosenThenTheProblemIsShownAndNothingCanBePrinted()
	{
		// Arrange
		string template = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N") + ".lpdt");
		string data = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N") + ".json");
		File.WriteAllText(data, "{}");
		FakeViewServices dialogs = new FakeViewServices { TemplateFile = template, TemplateData = data };
		ContentViewModel content = ContentViewModelTests.Document(dialogs);

		try
		{
			await content.SaveSampleTemplateCommand.ExecuteAsync(null);

			// Act
			await content.PickDataFileCommand.ExecuteAsync(null);

			// Assert
			Assert.Equal(Path.GetFileName(data), content.DataFileName);
			Assert.Contains("Number", content.DocumentProblem, StringComparison.Ordinal);
			Assert.False(content.IsReady);

			// And going back to the sample order fills it again
			content.UseSampleDataCommand.Execute(null);
			Assert.Null(content.DocumentProblem);
			Assert.True(content.IsReady);
		}
		finally
		{
			File.Delete(template);
			File.Delete(data);
		}
	}

	[Fact]
	public void GivenATemplateFileWhenChosenThenTheKindIsDocument()
	{
		// Arrange
		ContentViewModel content = new ContentViewModel(new FakeViewServices(), () => null);

		// Act — a file that doesn't exist, so it can't be read
		content.SetFile(Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N") + ".LPDT"));

		// Assert
		Assert.Equal(ContentKind.Document, content.Kind);
		Assert.True(content.IsTemplateFile);
		Assert.NotNull(content.DocumentProblem);
		Assert.False(content.IsReady);
	}

	private static ContentViewModel Document(FakeViewServices? dialogs = null, Func<IPdfRasterizer?>? rasterizer = null)
	{
		ContentViewModel content = new ContentViewModel(dialogs ?? new FakeViewServices(), rasterizer ?? (() => null));

		content.SelectedKind = content.Kinds.Single(choice => (ContentKind)choice.Value! == ContentKind.Document);

		return content;
	}

	private static ContentViewModel Text()
	{
		ContentViewModel content = new ContentViewModel(new FakeViewServices(), () => null);

		content.SelectedKind = content.Kinds.Single(choice => (ContentKind)choice.Value! == ContentKind.Text);

		return content;
	}
}
