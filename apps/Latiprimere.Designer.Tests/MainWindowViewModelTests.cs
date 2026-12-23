using System.IO.Compression;
using Latiprimere.Designer.Dialogs;
using Latiprimere.Designer.Tests.Fakes;
using Latiprimere.Documents;
using Latiprimere.Documents.Templates;
using Xunit;

namespace Latiprimere.Designer.Tests;

/// <summary>
/// The main window's view model (ADR 0081, D11): templates opened and saved, a file that can't be read reported, the
/// title marking changes not saved, and the user asked before they're lost.
/// </summary>
public sealed class MainWindowViewModelTests : IDisposable
{
	private readonly string folder = Path.Combine(Path.GetTempPath(), "Latiprimere.Designer.Tests", Guid.NewGuid().ToString("N"));

	public MainWindowViewModelTests()
	{
		Directory.CreateDirectory(this.folder);
	}

	public void Dispose()
	{
		Directory.Delete(this.folder, recursive: true);
	}

	[Fact]
	public void GivenATemplateFileWhenOpenedThenTheDesignerHasItAndTheTitleNamesIt()
	{
		// Arrange
		string path = this.WriteTemplate("label.lpdt", "On file");
		FakeDesignerSurface designer = new FakeDesignerSurface();
		MainWindowViewModel window = new MainWindowViewModel(designer, new FakeDialogs());

		// Act
		bool opened = window.OpenFile(path);

		// Assert
		Assert.True(opened);
		Assert.Equal(path, window.FilePath);
		Assert.StartsWith("label.lpdt – ", window.Title, StringComparison.Ordinal);
		Assert.Equal(1, designer.Opened);
	}

	[Fact]
	public async Task GivenAModelDescriptionAndSampleDataWhenOpenedThenTheDesignerReadsThemByName()
	{
		// Arrange
		string model = Path.Combine(this.folder, "shop.lpdm");
		string sample = Path.Combine(this.folder, "order.json");
		File.WriteAllText(model, "{}");
		File.WriteAllText(sample, "{}");
		FakeDesignerSurface designer = new FakeDesignerSurface();
		MainWindowViewModel window = new MainWindowViewModel(designer, new FakeDialogs { ModelPath = model, SamplePath = sample });

		// Act
		await window.OpenModelDescriptionCommand.ExecuteAsync(null);
		await window.OpenSampleDataCommand.ExecuteAsync(null);

		// Assert
		Assert.Equal(["model shop.lpdm", "sample order.json"], designer.Read);
		Assert.Null(window.Error);
	}

	[Fact]
	public async Task GivenSampleDataTheDesignerRefusesWhenOpenedThenWhyIsReported()
	{
		// Arrange
		string sample = Path.Combine(this.folder, "list.json");
		File.WriteAllText(sample, "[1]");
		FakeDesignerSurface designer = new FakeDesignerSurface();
		MainWindowViewModel window = new MainWindowViewModel(designer, new FakeDialogs { SamplePath = sample });

		// Act
		await window.OpenSampleDataCommand.ExecuteAsync(null);

		// Assert
		Assert.Empty(designer.Read);
		Assert.Equal("Couldn't open list.json: Not an object.", window.Error);
	}

	[Fact]
	public void GivenAFileThatIsNoTemplateWhenOpenedThenWhyIsReportedAndNothingChanges()
	{
		// Arrange
		string path = Path.Combine(this.folder, "notes.lpdt");
		File.WriteAllText(path, "not a zip");
		FakeDesignerSurface designer = new FakeDesignerSurface();
		MainWindowViewModel window = new MainWindowViewModel(designer, new FakeDialogs());

		// Act
		bool opened = window.OpenFile(path);

		// Assert
		Assert.False(opened);
		Assert.True(window.HasError);
		Assert.Contains("notes.lpdt", window.Error, StringComparison.Ordinal);
		Assert.Null(window.FilePath);
		Assert.Equal(0, designer.Opened);
	}

	[Fact]
	public void GivenATemplateWithAColourThatIsNotOneWhenOpenedThenWhyIsReportedAndNothingChanges()
	{
		// Arrange
		string path = Path.Combine(this.folder, "red.lpdt");

		using (ZipArchive zip = ZipFile.Open(path, ZipArchiveMode.Create))
		{
			MainWindowViewModelTests.Add(zip, "manifest.json", """{ "formatVersion": 1, "page": { "size": { "name": "iso_a4_210x297mm", "width": 210, "height": 297 }, "margins": "10mm" } }""");
			MainWindowViewModelTests.Add(zip, "document.json", """{ "content": { "type": "line", "color": "red" } }""");
		}

		FakeDesignerSurface designer = new FakeDesignerSurface();
		MainWindowViewModel window = new MainWindowViewModel(designer, new FakeDialogs());

		// Act
		bool opened = window.OpenFile(path);

		// Assert
		Assert.False(opened);
		Assert.Contains("red.lpdt", window.Error, StringComparison.Ordinal);
		Assert.Equal(0, designer.Opened);
	}

	[Fact]
	public async Task GivenANewDocumentWhenSavedThenWhereIsAskedAndTheFileLoads()
	{
		// Arrange
		string path = Path.Combine(this.folder, "new.lpdt");
		FakeDesignerSurface designer = new FakeDesignerSurface();
		FakeDialogs dialogs = new FakeDialogs { SavePath = path };
		MainWindowViewModel window = new MainWindowViewModel(designer, dialogs);
		designer.Change();

		// Act
		await window.SaveCommand.ExecuteAsync(null);

		// Assert
		Assert.Equal(1, dialogs.SaveAsked);
		Assert.Equal(path, window.FilePath);
		Assert.False(designer.IsModified);
		Assert.Equal(["new.lpdt"], Directory.GetFiles(this.folder).Select(Path.GetFileName));
		using FileStream stream = File.OpenRead(path);
		Assert.NotNull(DocumentTemplate.Load(stream));
	}

	[Fact]
	public async Task GivenAnOpenFileWhenSavedAgainThenItIsSavedInPlaceWithoutAsking()
	{
		// Arrange
		string path = this.WriteTemplate("slip.lpdt", "Old");
		FakeDesignerSurface designer = new FakeDesignerSurface();
		FakeDialogs dialogs = new FakeDialogs();
		MainWindowViewModel window = new MainWindowViewModel(designer, dialogs);
		window.OpenFile(path);
		designer.Change();

		// Act
		await window.SaveCommand.ExecuteAsync(null);

		// Assert
		Assert.Equal(0, dialogs.SaveAsked);
		Assert.False(designer.IsModified);
		Assert.DoesNotContain("•", window.Title, StringComparison.Ordinal);
	}

	[Fact]
	public async Task GivenAFileLeftBesideTheTemplateWhenSavedThenTheSaveWorksAndLeavesThatFileAlone()
	{
		// Arrange — what an earlier save cut short might leave, made read-only, as a copy from elsewhere can be
		string path = this.WriteTemplate("slip.lpdt", "Old");
		string left = path + ".saving";
		File.WriteAllText(left, "left over");
		File.SetAttributes(left, FileAttributes.ReadOnly);
		FakeDesignerSurface designer = new FakeDesignerSurface();
		MainWindowViewModel window = new MainWindowViewModel(designer, new FakeDialogs());
		window.OpenFile(path);
		designer.Change();

		try
		{
			// Act
			await window.SaveCommand.ExecuteAsync(null);

			// Assert
			Assert.Null(window.Error);
			Assert.False(designer.IsModified);
			Assert.Equal("left over", File.ReadAllText(left));
			Assert.Equal(["slip.lpdt", Path.GetFileName(left)], Directory.GetFiles(this.folder).Select(Path.GetFileName).Order(StringComparer.Ordinal));
		}
		finally
		{
			File.SetAttributes(left, FileAttributes.Normal);
		}
	}

	[Fact]
	public async Task GivenChangesNotSavedWhenANewDocumentIsStartedAndTheUserCancelsThenTheDocumentStays()
	{
		// Arrange
		FakeDesignerSurface designer = new FakeDesignerSurface();
		FakeDialogs dialogs = new FakeDialogs { Choice = UnsavedChoice.Cancel };
		MainWindowViewModel window = new MainWindowViewModel(designer, dialogs);
		designer.Change();
		string title = window.Title;

		// Act
		await window.NewCommand.ExecuteAsync(null);

		// Assert
		Assert.Equal(1, dialogs.UnsavedAsked);
		Assert.Equal(0, designer.Opened);
		Assert.True(designer.IsModified);
		Assert.Contains("•", title, StringComparison.Ordinal);
	}

	[Fact]
	public async Task GivenChangesNotSavedWhenClosingAndTheUserDiscardsThemThenItMayClose()
	{
		// Arrange
		FakeDesignerSurface designer = new FakeDesignerSurface();
		FakeDialogs dialogs = new FakeDialogs { Choice = UnsavedChoice.Discard };
		MainWindowViewModel window = new MainWindowViewModel(designer, dialogs);
		designer.Change();

		// Act
		bool close = await window.ConfirmCloseAsync();

		// Assert
		Assert.True(close);
		Assert.Equal(1, dialogs.UnsavedAsked);
	}

	[Fact]
	public async Task GivenNoChangesWhenClosingThenNothingIsAsked()
	{
		// Arrange
		FakeDialogs dialogs = new FakeDialogs();
		MainWindowViewModel window = new MainWindowViewModel(new FakeDesignerSurface(), dialogs);

		// Act
		bool close = await window.ConfirmCloseAsync();

		// Assert
		Assert.True(close);
		Assert.Equal(0, dialogs.UnsavedAsked);
	}

	/// <summary>
	/// Adds an entry to a ZIP.
	/// </summary>
	private static void Add(ZipArchive zip, string name, string text)
	{
		using StreamWriter writer = new StreamWriter(zip.CreateEntry(name).Open());
		writer.Write(text);
	}

	private string WriteTemplate(string name, string text)
	{
		string path = Path.Combine(this.folder, name);
		DocumentTemplate template = DocumentTemplate.Create(PageSettings.For(MediaSize.A6), document => document.Content(content => content.Text(text)));

		using (FileStream stream = File.Create(path))
		{
			template.Save(stream);
		}

		return path;
	}
}
