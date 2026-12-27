using Latiprimere.Documents.Designer.Editing;
using Latiprimere.Documents.Designer.Fonts;
using Latiprimere.Documents.Designer.Resources;
using Latiprimere.Documents.Designer.Tests.Builders;
using Latiprimere.Documents.Designer.Tests.Fakes;
using Latiprimere.Documents.Designer.ViewModels;
using Latiprimere.Documents.Elements;
using Latiprimere.Documents.Templates;
using Xunit;

namespace Latiprimere.Documents.Designer.Tests.ViewModels;

/// <summary>
/// The font properties' lists (ADR 0089, D10): the computer's fonts listed when they're found and embedded when
/// chosen, one whose licence forbids it greyed, a font added from a file, and a family's fallback.
/// </summary>
public sealed class FontPropertyEditorTests
{
	private static readonly ElementPath Text = ElementPath.Root(DesignPart.Content).Child(0);

	[Fact]
	public async Task GivenTheComputersFontsWhenFoundThenTheListsShowThemAfterTheStandardOnesAndGreyTheForbidden()
	{
		// Arrange
		DocumentDesignerViewModel designer = FontPropertyEditorTests.Designer();
		FontPropertyEditorViewModel font = FontPropertyEditorTests.Editor(designer, DesignerStrings.PropertyFont);
		int before = font.Fonts.Count;

		// Act
		await designer.FindFontsAsync(FontPropertyEditorTests.Found);

		// Assert
		Assert.Equal(5, before);
		Assert.Equal(["Helvetica", "Times", "Courier", "Symbol", "ZapfDingbats", "Noto Sans", "Noto Sans SC", "Forbidden Sans"], font.Choices);
		Assert.Equal(0, font.SelectedIndex);
		FontChoice forbidden = font.Fonts[7];
		Assert.False(forbidden.IsAvailable);
		Assert.Contains("restricted licence", forbidden.Reason, StringComparison.Ordinal);
		Assert.All(font.Fonts.Take(7), choice => Assert.True(choice.IsAvailable));
	}

	[Fact]
	public async Task GivenAComputersFontWhenChosenThenItIsEmbeddedAndTheTemplateSavesAndLoadsIt()
	{
		// Arrange
		DocumentDesignerViewModel designer = FontPropertyEditorTests.Designer();
		await designer.FindFontsAsync(FontPropertyEditorTests.Found);
		FontPropertyEditorViewModel font = FontPropertyEditorTests.Editor(designer, DesignerStrings.PropertyFont);

		// Act
		font.SelectedIndex = 5;

		// Assert
		FontFamily family = FontPropertyEditorTests.TextFamily(designer.Document);
		Assert.Equal(TestFontFiles.NotoSans().Load(), family);
		Assert.True(family.IsEmbedded);
		Assert.Null(font.Error);
		using MemoryStream saved = new MemoryStream();
		designer.Document.ToTemplate().Save(saved);
		DocumentTemplate loaded = DocumentTemplate.Load(new MemoryStream(saved.ToArray()));
		Assert.Equal(family, FontPropertyEditorTests.TextFamily(DesignDocument.FromTemplate(loaded)));
	}

	[Fact]
	public async Task GivenAForbiddenFontWhenChosenThenTheFamilyStaysAndWhyIsShown()
	{
		// Arrange
		DocumentDesignerViewModel designer = FontPropertyEditorTests.Designer();
		await designer.FindFontsAsync(FontPropertyEditorTests.Found);
		FontPropertyEditorViewModel font = FontPropertyEditorTests.Editor(designer, DesignerStrings.PropertyFont);

		// Act
		font.SelectedIndex = 7;

		// Assert
		Assert.Equal(FontFamily.Helvetica, FontPropertyEditorTests.TextFamily(designer.Document));
		Assert.Equal(0, font.SelectedIndex);
		Assert.Contains("restricted licence", font.Error, StringComparison.Ordinal);
	}

	[Fact]
	public async Task GivenFontFilesWhenAddedOneAfterAnotherThenTheyAreOneFamilyListedOnce()
	{
		// Arrange
		DocumentDesignerViewModel designer = FontPropertyEditorTests.Designer();
		designer.FontPicker = new FakeFontPicker(
			new PickedFile("NotoSans-Regular.ttf", File.ReadAllBytes(TestFontFiles.Regular)),
			new PickedFile("NotoSans-Bold.ttf", File.ReadAllBytes(TestFontFiles.Bold)));
		FontPropertyEditorViewModel font = FontPropertyEditorTests.Editor(designer, DesignerStrings.PropertyFont);

		// Act
		await font.AddFromFileCommand.ExecuteAsync(null);
		FontFamily first = FontPropertyEditorTests.TextFamily(designer.Document);
		await font.AddFromFileCommand.ExecuteAsync(null);

		// Assert
		FontFamily family = FontPropertyEditorTests.TextFamily(designer.Document);
		Assert.Null(first.Bold);
		Assert.Equal(TestFontFiles.NotoSans().Load(), family);
		Assert.Single(DesignFonts.Families(designer.Document), listed => listed.Name == "Noto Sans");
		Assert.Equal(5, font.SelectedIndex);
		Assert.Equal("Noto Sans", font.Choices[5]);
		Assert.True(font.CanAddFromFile);
	}

	[Fact]
	public async Task GivenAFileThatCantBeUsedOrIsTooLargeWhenAddedThenTheFamilyStaysAndWhyIsShown()
	{
		// Arrange
		DocumentDesignerViewModel designer = FontPropertyEditorTests.Designer();
		designer.FontPicker = new FakeFontPicker(new PickedFile("broken.ttf", [1, 2, 3, 4]), new PickedFile("huge.ttf", null), null);
		FontPropertyEditorViewModel font = FontPropertyEditorTests.Editor(designer, DesignerStrings.PropertyFont);

		// Act
		await font.AddFromFileCommand.ExecuteAsync(null);
		string? broken = font.Error;
		await font.AddFromFileCommand.ExecuteAsync(null);
		string? huge = font.Error;
		await font.AddFromFileCommand.ExecuteAsync(null);

		// Assert
		Assert.Contains(DesignerStrings.FormatFontUnreadable(string.Empty), broken, StringComparison.Ordinal);
		Assert.Equal(DesignerStrings.FontTooLarge, huge);
		Assert.Equal(FontFamily.Helvetica, FontPropertyEditorTests.TextFamily(designer.Document));
	}

	[Fact]
	public async Task GivenAFallbackWhenChosenThenTheFamilyFallsBackToItEverywhereAndNoneTakesItAway()
	{
		// Arrange — the header is Helvetica too
		DocumentDesignerViewModel designer = FontPropertyEditorTests.Designer();
		await designer.FindFontsAsync(FontPropertyEditorTests.Found);
		FontPropertyEditorViewModel fallback = FontPropertyEditorTests.Editor(designer, DesignerStrings.PropertyFallbackFont);
		IReadOnlyList<string> choices = fallback.Choices;
		int before = fallback.SelectedIndex;

		// Act
		fallback.SelectedIndex = choices.ToList().IndexOf("Noto Sans SC");
		DesignDocument withFallback = designer.Document;
		fallback.SelectedIndex = 0;

		// Assert
		Assert.Equal(DesignerStrings.FontNone, choices[0]);
		Assert.DoesNotContain("Helvetica", choices);
		Assert.Equal(0, before);
		FontFamily expected = FontFamily.Helvetica.WithFallbacks(TestFontFiles.NotoSansSC().Load());
		Assert.Equal(expected, FontPropertyEditorTests.TextFamily(withFallback));
		Assert.Equal(expected, withFallback.DefaultTextStyle.Family);
		Assert.False(fallback.CanAddFromFile);
		Assert.Equal(FontFamily.Helvetica, FontPropertyEditorTests.TextFamily(designer.Document));
		Assert.Equal(FontFamily.Helvetica, designer.Document.DefaultTextStyle.Family);
	}

	[Fact]
	public async Task GivenAFamilyThatFallsBackToTheTextsWhenTheTextsFallbackIsChosenThenItIsntOffered()
	{
		// Arrange — Helvetica, here and in the default style, falls back to Noto Sans SC; then the text is set in
		// Noto Sans SC, whose fallback mustn't be Helvetica, as a template couldn't hold both
		DocumentDesignerViewModel designer = FontPropertyEditorTests.Designer();
		await designer.FindFontsAsync(FontPropertyEditorTests.Found);
		FontPropertyEditorViewModel fallback = FontPropertyEditorTests.Editor(designer, DesignerStrings.PropertyFallbackFont);
		fallback.SelectedIndex = fallback.Choices.ToList().IndexOf("Noto Sans SC");
		FontPropertyEditorViewModel font = FontPropertyEditorTests.Editor(designer, DesignerStrings.PropertyFont);
		font.SelectedIndex = font.Choices.ToList().IndexOf("Noto Sans SC");

		// Act
		IReadOnlyList<string> choices = FontPropertyEditorTests.Editor(designer, DesignerStrings.PropertyFallbackFont).Choices;

		// Assert
		Assert.Equal("Noto Sans SC", FontPropertyEditorTests.TextFamily(designer.Document).Name);
		Assert.Equal("Helvetica", designer.Document.DefaultTextStyle.Family.Name);
		Assert.DoesNotContain("Helvetica", choices);
		Assert.DoesNotContain("Noto Sans SC", choices);
		Assert.Contains("Times", choices);
		using MemoryStream saved = new MemoryStream();
		designer.Document.ToTemplate().Save(saved);
	}

	[Fact]
	public async Task GivenASearchStartedLaterWhenAnEarlierOneFinishesLastThenTheLatersFontsAreListed()
	{
		// Arrange
		DocumentDesignerViewModel designer = FontPropertyEditorTests.Designer();
		TaskCompletionSource<IReadOnlyList<FoundFamily>> slow = new TaskCompletionSource<IReadOnlyList<FoundFamily>>();

		// Act
		Task earlier = designer.FindFontsAsync(() => slow.Task);
		await designer.FindFontsAsync(() => Task.FromResult<IReadOnlyList<FoundFamily>>([TestFontFiles.NotoSansSC()]));
		slow.SetResult([TestFontFiles.NotoSans()]);
		await earlier;

		// Assert
		Assert.Equal("Noto Sans SC", Assert.Single(designer.FoundFonts).Name);
	}

	/// <summary>
	/// Finds the computer's fonts, as a stand-in: Noto Sans, Noto Sans SC, and a family whose licence forbids embedding.
	/// </summary>
	private static Task<IReadOnlyList<FoundFamily>> Found()
	{
		return Task.FromResult<IReadOnlyList<FoundFamily>>([TestFontFiles.NotoSans(), TestFontFiles.NotoSansSC(), TestFontFiles.Forbidden()]);
	}

	/// <summary>
	/// Opens the sample document with its first text chosen.
	/// </summary>
	private static DocumentDesignerViewModel Designer()
	{
		DocumentDesignerViewModel designer = new DocumentDesignerViewModel(SampleDocuments.Containers(), TimeSpan.FromHours(1));
		designer.Choose(FontPropertyEditorTests.Text);

		return designer;
	}

	/// <summary>
	/// Finds a font property's editor.
	/// </summary>
	private static FontPropertyEditorViewModel Editor(DocumentDesignerViewModel designer, string name)
	{
		return designer.PropertyGroups.SelectMany(group => group.Editors).OfType<FontPropertyEditorViewModel>().First(editor => editor.Name == name);
	}

	/// <summary>
	/// Gives the family of the first text's first run.
	/// </summary>
	private static FontFamily TextFamily(DesignDocument document)
	{
		TextElement text = (TextElement)document.Get(FontPropertyEditorTests.Text);

		return (text.Runs[0].Style ?? document.DefaultTextStyle).Family;
	}
}
