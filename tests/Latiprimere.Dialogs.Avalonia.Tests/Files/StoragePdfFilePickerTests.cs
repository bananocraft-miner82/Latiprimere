using Avalonia.Platform.Storage;
using Latiprimere.Dialogs.Avalonia.Files;
using Latiprimere.Dialogs.Avalonia.Printing;
using Latiprimere.Dialogs.Avalonia.Resources;
using Latiprimere.Dialogs.Avalonia.Tests.Fakes;
using Xunit;

namespace Latiprimere.Dialogs.Avalonia.Tests.Files;

/// <summary>
/// The system's save window (ADR 0098, D4), which on Linux checks for a file before the extension is added.
/// </summary>
public sealed class StoragePdfFilePickerTests : IDisposable
{
	private readonly DirectoryInfo folder = Directory.CreateTempSubdirectory("latiprimere-save-");

	/// <summary>What the save window was opened with, each time.</summary>
	private readonly List<FilePickerSaveOptions> asked = [];

	/// <summary>Removes the folder the test made.</summary>
	public void Dispose()
	{
		this.folder.Delete(recursive: true);
	}

	[Fact]
	public async Task GivenANameWithoutAnExtensionWhenPickedOnLinuxThenItGetsOneAndTheFileCanBeWritten()
	{
		// Arrange
		StoragePdfFilePicker picker = this.MakePicker(false, "Invoice");

		// Act
		IPdfFile? file = await picker.PickAsync("Document.pdf");

		// Assert
		Assert.Equal(("Invoice.pdf", this.GetPath("Invoice.pdf")), (file?.Name, file?.LocalPath));

		await using (Stream stream = await file!.OpenWriteAsync()) // Not null, as asserted above
		{
			stream.WriteByte(1);
		}

		Assert.Equal([1], await File.ReadAllBytesAsync(this.GetPath("Invoice.pdf"), TestContext.Current.CancellationToken));
		Assert.Single(this.asked);
	}

	[Theory]
	[InlineData("Invoice.pdf", "Invoice.pdf")]
	[InlineData("Other", "Other.pdf")]
	[InlineData(null, null)]
	public async Task GivenANameWhosePdfIsThereWhenPickedOnLinuxThenTheSystemIsMadeToAsk(string? second, string? expected)
	{
		// Arrange
		await File.WriteAllBytesAsync(this.GetPath("Invoice.pdf"), [9, 9], TestContext.Current.CancellationToken);
		StoragePdfFilePicker picker = this.MakePicker(false, "Invoice", second);

		// Act
		IPdfFile? file = await picker.PickAsync("Document.pdf");

		// Assert
		Assert.Equal(expected, file?.Name);
		Assert.Equal(["Document.pdf", "Invoice.pdf"], this.asked.Select(options => options.SuggestedFileName));
		Assert.Equal([DialogStrings.SaveTitle, DialogStrings.FormatSaveTitleExists("Invoice.pdf")], this.asked.Select(options => options.Title));
		Assert.Equal([null, "the folder"], this.asked.Select(options => options.SuggestedStartLocation?.Name));
		Assert.All(this.asked, options => Assert.True(options.ShowOverwritePrompt));
		Assert.Equal([9, 9], await File.ReadAllBytesAsync(this.GetPath("Invoice.pdf"), TestContext.Current.CancellationToken));
	}

	[Fact]
	public async Task GivenAFileThatAppearsAfterItWasPickedWhenOpenedThenItIsNotReplaced()
	{
		// Arrange
		IPdfFile? file = await this.MakePicker(false, "Invoice").PickAsync("Document.pdf");
		await File.WriteAllBytesAsync(this.GetPath("Invoice.pdf"), [9, 9], TestContext.Current.CancellationToken);

		// Act
		Exception? refused = await Record.ExceptionAsync(async () => await file!.OpenWriteAsync()); // One was picked

		// Assert
		Assert.IsAssignableFrom<IOException>(refused);
	}

	[Theory]
	[InlineData(true, "Invoice")]
	[InlineData(false, "Invoice.pdf")]
	[InlineData(false, "Invoice.v2")]
	public async Task GivenANameTheSystemHasCheckedWhenPickedThenItIsTakenAsItIs(bool completesNames, string name)
	{
		// Arrange
		await File.WriteAllBytesAsync(this.GetPath("Invoice.pdf"), [9, 9], TestContext.Current.CancellationToken);

		// Act
		IPdfFile? file = await this.MakePicker(completesNames, name).PickAsync("Document.pdf");

		// Assert
		Assert.Equal(name, file?.Name);
		Assert.Single(this.asked);
	}

	[Theory]
	[InlineData(true)]
	[InlineData(false)]
	public async Task GivenASystemThatDoesNotCompleteNamesWhenAskedThenAvaloniaIsGivenNoExtensionToAdd(bool completesNames)
	{
		// Arrange
		StoragePdfFilePicker picker = this.MakePicker(completesNames, "Invoice.pdf");

		// Act
		await picker.PickAsync("Document.pdf");

		// Assert
		FilePickerSaveOptions options = Assert.Single(this.asked);
		FilePickerFileType type = Assert.Single(options.FileTypeChoices ?? []);
		Assert.Equal((completesNames, completesNames), (options.DefaultExtension is not null, type.Patterns is not null));
		Assert.Equal(["application/pdf"], type.MimeTypes);
	}

	/// <summary>Makes the save window, in which the user types these names in turn, or cancels.</summary>
	private StoragePdfFilePicker MakePicker(bool completesNames, params string?[] names)
	{
		Queue<string?> typed = new Queue<string?>(names);

		IStorageProvider storage = StorageProxy.Create<IStorageProvider>((member, arguments) =>
		{
			Assert.Equal(nameof(IStorageProvider.SaveFilePickerAsync), member);
			this.asked.Add(Assert.IsType<FilePickerSaveOptions>(Assert.Single(arguments)));

			return Task.FromResult(typed.Dequeue() is string name ? this.MakeFile(name) : null);
		});

		return new StoragePdfFilePicker(storage, completesNames);
	}

	/// <summary>Makes a file as Avalonia gives it.</summary>
	private IStorageFile MakeFile(string name)
	{
		return StorageProxy.Create<IStorageFile>((member, _) => member switch
		{
			"get_Name"                       => name,
			"get_Path"                       => new Uri(this.GetPath(name)),
			nameof(IStorageItem.GetParentAsync) => Task.FromResult<IStorageFolder?>(StorageProxy.Create<IStorageFolder>((_, _) => "the folder")),
			_                                => throw new NotSupportedException(member)
		});
	}

	/// <summary>Gives the path of a file in the folder.</summary>
	private string GetPath(string name)
	{
		return Path.Combine(this.folder.FullName, name);
	}
}
