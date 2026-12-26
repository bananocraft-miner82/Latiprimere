using System.IO.Compression;
using System.Text;
using Latiprimere.Demo.Settings;
using Latiprimere.Demo.Tests.Fixtures;
using Latiprimere.Documents;
using Latiprimere.Documents.Designer;
using Latiprimere.Documents.Elements;
using Latiprimere.Documents.Templates;
using Xunit;

namespace Latiprimere.Demo.Tests.Settings;

/// <summary>
/// The designer's saved blocks in a folder, which Latiprimere Designer uses too (ADR 0081 as amended on 2026-12-26, step 7).
/// </summary>
public sealed class BlockFolderTests
{
	[Fact]
	public void GivenNoFolderWhenLoadedThenThereAreNoBlocksAndNoFolderIsMade()
	{
		// Arrange
		using TemporaryDirectory folder = new TemporaryDirectory();
		string path = Path.Combine(folder.FullPath, "Blocks");

		// Act
		IReadOnlyList<SavedBlock> blocks = new BlockFolder(path).Load();

		// Assert
		Assert.Empty(blocks);
		Assert.False(Directory.Exists(path));
	}

	[Theory]
	[InlineData("Letterhead", "Letterhead")]
	[InlineData("Terms: 30/60 days?", "Terms_ 30_60 days_")]
	[InlineData("con", "_con")]
	[InlineData("Ends in dots...", "Ends in dots")]
	[InlineData("...", "Block")]
	[InlineData("住所と電話番号", "住所と電話番号")]
	[InlineData("A name that goes on for much longer than the name of any file ought to go on for", "A name that goes on for much longer than the name of any file")]
	public void GivenANameWhenSavedThenItsFileCanBeMadeAnywhereAndTheNameIsReadBack(string name, string file)
	{
		// Arrange
		using TemporaryDirectory folder = new TemporaryDirectory();
		BlockFolder blocks = new BlockFolder(Path.Combine(folder.FullPath, "Blocks"));

		// Act
		blocks.Keep(new SavedBlocksChangedEventArgs(BlockFolderTests.Block(name), null));

		// Assert
		string made = Assert.Single(Directory.GetFiles(Path.Combine(folder.FullPath, "Blocks")));
		Assert.Equal(file[..Math.Min(60, file.Length)].TrimEnd() + ".lpdt", Path.GetFileName(made));
		Assert.Equal(name, Assert.Single(new BlockFolder(Path.Combine(folder.FullPath, "Blocks")).Load()).Name);
	}

	[Fact]
	public void GivenABlockWhenRenamedReplacedAndDeletedThenItsFileFollows()
	{
		// Arrange
		using TemporaryDirectory folder = new TemporaryDirectory();
		BlockFolder blocks = new BlockFolder(folder.FullPath);
		SavedBlock first = BlockFolderTests.Block("Old");
		SavedBlock renamed = BlockFolderTests.Block("New");
		SavedBlock cased = BlockFolderTests.Block("NEW");
		SavedBlock replaced = BlockFolderTests.Block("NEW", "Other words");

		// Act
		blocks.Keep(new SavedBlocksChangedEventArgs(first, null));
		blocks.Keep(new SavedBlocksChangedEventArgs(renamed, first));
		string[] afterRename = BlockFolderTests.Names(folder);
		blocks.Keep(new SavedBlocksChangedEventArgs(cased, renamed));
		int afterCase = BlockFolderTests.Names(folder).Length;
		string read = new BlockFolder(folder.FullPath).Load().Single().Name;
		blocks.Keep(new SavedBlocksChangedEventArgs(replaced, cased));
		string words = BlockFolderTests.Words(new BlockFolder(folder.FullPath).Load().Single());
		blocks.Keep(new SavedBlocksChangedEventArgs(null, replaced));

		// Assert
		Assert.Equal(["New.lpdt"], afterRename);
		Assert.Equal(1, afterCase);
		Assert.Equal("NEW", read);
		Assert.Equal("Other words", words);
		Assert.Empty(BlockFolderTests.Names(folder));
	}

	[Fact]
	public void GivenTwoNamesThatMakeOneFileNameWhenSavedThenBothAreKept()
	{
		// Arrange
		using TemporaryDirectory folder = new TemporaryDirectory();
		BlockFolder blocks = new BlockFolder(folder.FullPath);

		// Act
		blocks.Keep(new SavedBlocksChangedEventArgs(BlockFolderTests.Block("A/B"), null));
		blocks.Keep(new SavedBlocksChangedEventArgs(BlockFolderTests.Block("A?B"), null));

		// Assert
		Assert.Equal(["A/B", "A?B"], new BlockFolder(folder.FullPath).Load().Select(block => block.Name).Order(StringComparer.Ordinal));
	}

	[Fact]
	public void GivenFilesPutThereByHandWhenLoadedThenTheyAreNamedByTheirFilesAndWhatCantBeReadIsLeft()
	{
		// Arrange
		using TemporaryDirectory folder = new TemporaryDirectory();
		BlockFolderTests.Write(Path.Combine(folder.FullPath, "Our header.lpdt"), BlockFolderTests.Block("Invoice"));
		string broken = Path.Combine(folder.FullPath, "Broken.lpdt");
		File.WriteAllText(broken, "not a template");
		File.WriteAllText(Path.Combine(folder.FullPath, "Notes.txt"), "not a block");
		BlockFolder blocks = new BlockFolder(folder.FullPath);

		// Act
		SavedBlock block = Assert.Single(blocks.Load());
		blocks.Keep(new SavedBlocksChangedEventArgs(BlockFolderTests.Block("Broken"), null));

		// Assert
		Assert.Equal("Our header", block.Name);
		Assert.False(block.IsReadOnly);
		Assert.Equal("not a template", File.ReadAllText(broken));
		Assert.Equal(["Broken", "Our header"], new BlockFolder(folder.FullPath).Load().Select(each => each.Name));
	}

	[Fact]
	public void GivenAFileWithABadByteInItsWordsWhenLoadedThenItIsLeftAndTheOthersAreRead()
	{
		// Arrange: a template whose text isn't UTF-8, as after a bad copy
		using TemporaryDirectory folder = new TemporaryDirectory();
		BlockFolderTests.Write(Path.Combine(folder.FullPath, "Good.lpdt"), BlockFolderTests.Block("Good"));
		string damaged = Path.Combine(folder.FullPath, "Damaged.lpdt");
		BlockFolderTests.Write(damaged, BlockFolderTests.Block("Damaged", "WORDS-TO-DAMAGE"));
		BlockFolderTests.Damage(damaged, "WORDS-TO-DAMAGE");

		// Act
		SavedBlock block = Assert.Single(new BlockFolder(folder.FullPath).Load());

		// Assert
		Assert.Equal("Good", block.Name);
		Assert.True(File.Exists(damaged));
	}

	[Fact]
	public void GivenAFileThatCannotBeDeletedWhenItsBlockIsRenamedAndThenDeletedThenNeitherComesBack()
	{
		// Arrange
		using TemporaryDirectory folder = new TemporaryDirectory();
		BlockFolder blocks = new BlockFolder(folder.FullPath);
		SavedBlock first = BlockFolderTests.Block("Old");
		SavedBlock renamed = BlockFolderTests.Block("New");
		blocks.Keep(new SavedBlocksChangedEventArgs(first, null));
		string old = Path.Combine(folder.FullPath, "Old.lpdt");

		// Act: a folder of the same name can't be deleted as a file on any system, as an open file can't on Windows
		File.Delete(old);
		Directory.CreateDirectory(old);
		Exception? told = Record.Exception(() => blocks.Keep(new SavedBlocksChangedEventArgs(renamed, first)));
		string[] afterRename = BlockFolderTests.Names(folder);
		Directory.Delete(old);
		File.WriteAllText(old, "still there");
		blocks.Keep(new SavedBlocksChangedEventArgs(null, renamed));

		// Assert
		Assert.True(told is IOException or UnauthorizedAccessException);
		Assert.Equal(["New.lpdt"], afterRename);
		Assert.Empty(BlockFolderTests.Names(folder));
	}

	[Fact]
	public void GivenAFileMarkedReadOnlyWhenLoadedThenItsBlockIs()
	{
		// Arrange
		using TemporaryDirectory folder = new TemporaryDirectory();
		string file = Path.Combine(folder.FullPath, "Letterhead.lpdt");
		BlockFolderTests.Write(file, BlockFolderTests.Block("Letterhead"));
		File.SetAttributes(file, FileAttributes.ReadOnly);

		try
		{
			// Act
			SavedBlock block = Assert.Single(new BlockFolder(folder.FullPath).Load());

			// Assert
			Assert.True(block.IsReadOnly);
		}
		finally
		{
			File.SetAttributes(file, FileAttributes.Normal);
		}
	}

	private static SavedBlock Block(string name, string words = "Words")
	{
		TextElement text = new TextElement { Runs = [new PlainTextRun { Text = words }] };

		return new SavedBlock(name, DocumentTemplate.FromDocument(new Document(PageSettings.For(MediaSize.A4), text) { Title = name }));
	}

	private static string Words(SavedBlock block)
	{
		return ((PlainTextRun)((TextElement)block.Template.Content).Runs[0]).Text;
	}

	private static string[] Names(TemporaryDirectory folder)
	{
		return Directory.GetFiles(folder.FullPath).Select(file => Path.GetFileName(file)).ToArray();
	}

	private static void Damage(string path, string words)
	{
		using ZipArchive archive = ZipFile.Open(path, ZipArchiveMode.Update);

		foreach (ZipArchiveEntry entry in archive.Entries)
		{
			using Stream stream = entry.Open();
			using MemoryStream copy = new MemoryStream();
			stream.CopyTo(copy);
			byte[] bytes = copy.ToArray();
			int at = bytes.AsSpan().IndexOf(Encoding.UTF8.GetBytes(words));

			if (at >= 0)
			{
				bytes[at] = 0xFF;
				stream.Position = 0;
				stream.Write(bytes);
			}
		}
	}

	private static void Write(string path, SavedBlock block)
	{
		using FileStream stream = File.Create(path);
		block.Template.Save(stream);
	}
}
