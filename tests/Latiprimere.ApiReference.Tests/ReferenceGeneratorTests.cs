using Xunit;

namespace Latiprimere.ApiReference.Tests;

public sealed class ReferenceGeneratorTests : IDisposable
{
	private readonly string folder = Path.Combine(Path.GetTempPath(), "latiprimere-tests", Guid.NewGuid().ToString("N")); // Where the pages go

	[Fact]
	public void GivenTheSameCodeWhenWrittenTwiceThenThePagesAreTheSameWithLfLineEndings()
	{
		// Arrange — a stale page from a type that has gone, which the second run removes
		ReferenceGenerator generator = new ReferenceGenerator(ApiPackages.All, XmlDocumentation.Load(ApiPackages.All));
		string first = Path.Combine(this.folder, "first");
		string second = Path.Combine(this.folder, "second");
		Directory.CreateDirectory(Path.Combine(second, "gone"));
		File.WriteAllText(Path.Combine(second, "index.md"), ReferenceGeneratorTests.GeneratedPage("index"));
		File.WriteAllText(Path.Combine(second, "gone", "removedtype.md"), ReferenceGeneratorTests.GeneratedPage("stale"));

		// Act
		int count = generator.Write(first);
		generator.Write(second);

		// Assert
		Dictionary<string, string> firstPages = ReferenceGeneratorTests.ReadPages(first);
		Dictionary<string, string> secondPages = ReferenceGeneratorTests.ReadPages(second);

		Assert.Equal(count, firstPages.Count);
		Assert.Equal(firstPages, secondPages);
		Assert.Contains(Path.Combine("latiprimere-abstractions", "printoptions.md"), firstPages.Keys);
		Assert.DoesNotContain(firstPages.Values, page => page.Contains('\r', StringComparison.Ordinal));
		Assert.All(firstPages.Values, page => Assert.StartsWith("---\ntitle: ", page, StringComparison.Ordinal));
	}

	[Fact]
	public void GivenAFolderThisDidNotWriteWhenWrittenThenItRefusesAndDeletesNothing()
	{
		// Arrange — a folder like the repository's own: Markdown that isn't the reference
		ReferenceGenerator generator = new ReferenceGenerator(ApiPackages.All, XmlDocumentation.Load(ApiPackages.All));
		Directory.CreateDirectory(Path.Combine(this.folder, "docs"));
		File.WriteAllText(Path.Combine(this.folder, "README.md"), "# Read me");
		File.WriteAllText(Path.Combine(this.folder, "docs", "guide.md"), "# A guide");

		// Act
		InvalidOperationException exception = Assert.Throws<InvalidOperationException>(() => generator.Write(this.folder));

		// Assert
		Assert.Contains(this.folder, exception.Message, StringComparison.Ordinal);
		Assert.Equivalent(new[] { "README.md", Path.Combine("docs", "guide.md") }, ReferenceGeneratorTests.ReadPages(this.folder).Keys);
	}

	[Fact]
	public void GivenItsOwnReferenceWithAPageAddedByHandWhenWrittenThenOnlyGeneratedPagesAreReplaced()
	{
		// Arrange
		ReferenceGenerator generator = new ReferenceGenerator(ApiPackages.All, XmlDocumentation.Load(ApiPackages.All));
		generator.Write(this.folder);
		string byHand = Path.Combine(this.folder, "latiprimere", "notes.md");
		File.WriteAllText(byHand, "# Notes");

		// Act
		generator.Write(this.folder);

		// Assert
		Assert.Equal("# Notes", File.ReadAllText(byHand));
	}

	/// <inheritdoc/>
	public void Dispose()
	{
		if (Directory.Exists(this.folder))
		{
			Directory.Delete(this.folder, recursive: true);
		}
	}

	/// <summary>
	/// Makes a page as an earlier run would have written it: front matter, then the generated notice.
	/// </summary>
	/// <param name="title">The page's title.</param>
	/// <returns>The page.</returns>
	private static string GeneratedPage(string title)
	{
		return $"---\ntitle: \"{title}\"\n---\n\n{TypePageWriter.GeneratedNotice}\n";
	}

	/// <summary>
	/// Reads every page under a folder.
	/// </summary>
	/// <param name="folder">The folder.</param>
	/// <returns>Each page's text, by its path in the folder.</returns>
	private static Dictionary<string, string> ReadPages(string folder)
	{
		return Directory.EnumerateFiles(folder, "*.*", SearchOption.AllDirectories)
			.ToDictionary(path => Path.GetRelativePath(folder, path), File.ReadAllText);
	}
}
