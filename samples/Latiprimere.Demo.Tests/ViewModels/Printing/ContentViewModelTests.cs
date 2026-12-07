using System.Text;
using Latiprimere.Demo.Tests.Fakes;
using Latiprimere.Demo.Tests.Fixtures;
using Latiprimere.Demo.ViewModels.Printing;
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
		ContentViewModel content = new ContentViewModel(new FakeViewServices());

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
		ContentViewModel content = new ContentViewModel(new FakeViewServices());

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
		ContentViewModel content = new ContentViewModel(dialogs);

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
		ContentViewModel content = new ContentViewModel(new FakeViewServices());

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
		ContentViewModel content = new ContentViewModel(new FakeViewServices());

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
		ContentViewModel content = new ContentViewModel(new FakeViewServices());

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
		ContentViewModel content = new ContentViewModel(new FakeViewServices());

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
		ContentViewModel content = new ContentViewModel(new FakeViewServices());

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
		ContentViewModel content = new ContentViewModel(new FakeViewServices());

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
		ContentViewModel content = new ContentViewModel(new FakeViewServices());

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
		ContentViewModel content = new ContentViewModel(new FakeViewServices());

		content.SetFile(Path.Combine(Path.GetTempPath(), "photo.jpg"));

		// Act
		string? warning = content.FormatWarning(listed);

		// Assert
		Assert.Equal(warns, warning != null);
	}

	private static ContentViewModel Text()
	{
		ContentViewModel content = new ContentViewModel(new FakeViewServices());

		content.SelectedKind = content.Kinds.Single(choice => (ContentKind)choice.Value! == ContentKind.Text);

		return content;
	}
}
