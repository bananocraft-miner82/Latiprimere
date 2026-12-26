using Latiprimere.Documents.Designer.Editing;
using Latiprimere.Documents.Designer.Tests.Builders;
using Latiprimere.Documents.Elements;
using Xunit;

namespace Latiprimere.Documents.Designer.Tests.Editing;

/// <summary>
/// A document's font families in the designer (ADR 0089, D10): one of each name, changed everywhere it's used, and
/// the list of those to choose from.
/// </summary>
public sealed class DesignFontsTests
{
	private static readonly FontFamily Chinese = FontFamily.Create("Noto Sans SC", FontFace.FromFile(TestFontFiles.Chinese));

	private static readonly FontFamily Latin = FontFamily.Create("Noto Sans", FontFace.FromFile(TestFontFiles.Regular));

	[Fact]
	public void GivenStylesInTextTablesDecorationsAndTheDefaultWhenListedThenEachFamilyAndItsFallbacksAreFoundOnce()
	{
		// Arrange
		DesignDocument document = DesignFontsTests.Styled(DesignFontsTests.Latin.WithFallbacks(DesignFontsTests.Chinese), FontFamily.Times);

		// Act
		IReadOnlyList<FontFamily> families = DesignFonts.Families(document);

		// Assert
		Assert.Equal(["Helvetica", "Noto Sans", "Noto Sans SC", "Courier", "Times"], families.Select(family => family.Name));
	}

	[Fact]
	public void GivenAFamilyChangedWhenReplacedThenEveryStyleAndFallbackHasTheNewOneAndTheRestIsShared()
	{
		// Arrange — Noto Sans falls back to Noto Sans SC, which gets a bold face
		FontFamily latin = DesignFontsTests.Latin.WithFallbacks(DesignFontsTests.Chinese);
		DesignDocument document = DesignFontsTests.Styled(latin, DesignFontsTests.Chinese);
		FontFamily bolder = FontFamily.Create("Noto Sans SC", FontFace.FromFile(TestFontFiles.Chinese), FontFace.FromFile(TestFontFiles.Bold));

		// Act
		DesignDocument replaced = DesignFonts.Replace(document, DesignFontsTests.Chinese, bolder);

		// Assert
		IReadOnlyList<FontFamily> families = DesignFonts.Families(replaced);
		Assert.Equal(bolder, Assert.Single(families, family => family.Name == "Noto Sans SC"));
		Assert.Equal(bolder, Assert.Single(families, family => family.Name == "Noto Sans").Fallbacks[0]);
		Assert.Same(document.Header, replaced.Header);
		Assert.Same(DesignFonts.Replace(document, FontFamily.Symbol, FontFamily.Courier).Content, document.Content);
	}

	[Fact]
	public void GivenADocumentAndTheComputersFontsWhenListedThenTheStandardOnesComeFirstThenTheDocumentsThenTheComputers()
	{
		// Arrange — the document has Helvetica as it is, for the default style, and with a fallback, and Noto Sans,
		// which the computer has too
		DesignDocument document = DesignFontsTests.Styled(DesignFontsTests.Latin, FontFamily.Helvetica.WithFallbacks(DesignFontsTests.Chinese));

		// Act
		IReadOnlyList<FontOption> options = DesignFonts.Options(document, [TestFontFiles.NotoSans(), TestFontFiles.Forbidden(), TestFontFiles.NotoSansSC()]);

		// Assert
		Assert.Equal(["Helvetica", "Times", "Courier", "Symbol", "ZapfDingbats", "Noto Sans", "Noto Sans SC", "Forbidden Sans"], options.Select(option => option.Name));
		Assert.Equal(FontFamily.Helvetica.WithFallbacks(DesignFontsTests.Chinese), options[0].Family);
		Assert.Equal(DesignFontsTests.Latin, options[5].Family);
		Assert.Null(options[7].Family);
		Assert.NotNull(options[7].Refusal);
	}

	[Fact]
	public void GivenAFontsFileWhenReadThenItsANewFamilyOrItsFacesJoinTheDocumentsFamilyOfItsName()
	{
		// Arrange
		DesignDocument document = DesignFontsTests.Styled(DesignFontsTests.Latin.WithFallbacks(DesignFontsTests.Chinese), FontFamily.Times);

		// Act
		(FontFamily added, FontFamily? replaced) = DesignFonts.FromFile(document, File.ReadAllBytes(TestFontFiles.Bold), "NotoSans-Bold.ttf");
		(FontFamily fresh, FontFamily? none) = DesignFonts.FromFile(DesignFontsTests.Styled(FontFamily.Times, FontFamily.Courier), File.ReadAllBytes(TestFontFiles.Bold), "NotoSans-Bold.ttf");

		// Assert — the bold face added keeps the fallback; alone, it stands for the regular face until one's added
		Assert.Equal(DesignFontsTests.Latin.WithFallbacks(DesignFontsTests.Chinese), replaced);
		Assert.Equal(FontFace.FromFile(TestFontFiles.Regular), added.Regular);
		Assert.Equal(FontFace.FromFile(TestFontFiles.Bold), added.Bold);
		Assert.Equal([DesignFontsTests.Chinese], added.Fallbacks);
		Assert.Null(none);
		Assert.Equal(FontFace.FromFile(TestFontFiles.Bold), fresh.Regular);
		Assert.Equal(FontFace.FromFile(TestFontFiles.Bold), fresh.Bold);
	}

	[Fact]
	public void GivenAFileThatIsntAFontOrIsRestrictedWhenReadThenItIsRefused()
	{
		// Arrange
		DesignDocument document = DesignFontsTests.Styled(FontFamily.Times, FontFamily.Courier);

		// Act and assert
		Assert.Throws<ArgumentException>(() => DesignFonts.FromFile(document, [1, 2, 3, 4], "broken.ttf"));
		Assert.Contains("can't be embedded", Assert.Throws<ArgumentException>(() => DesignFonts.FromFile(document, TestFontFiles.RestrictedRegular(), "Restricted.ttf")).Message, StringComparison.Ordinal);
	}

	/// <summary>
	/// Makes a document of a text in one family, a table whose header is in another, a decoration in Courier around
	/// it, and the default style's Helvetica.
	/// </summary>
	private static DesignDocument Styled(FontFamily text, FontFamily header)
	{
		TableElement table = new TableElement
		{
			Columns = [TableColumn.Relative(1)],
			HeaderStyle = TextStyle.Default.WithFamily(header),
			Header = [new TableRow { Cells = [new TableCell { Content = SampleDocuments.Text("Item") }] }]
		};

		return new DesignDocument
		{
			Page = PageSettings.For(MediaSize.A4),
			Header = SampleDocuments.Text("Header"),
			Content = PanelElement.Stacked(
			[
				new TextElement { Runs = [new PlainTextRun { Text = "Hello", Style = TextStyle.Default.WithFamily(text) }] },
				new DefaultTextStyleElement { Style = TextStyle.Default.WithFamily(FontFamily.Courier), Content = table }
			]),
		};
	}
}
