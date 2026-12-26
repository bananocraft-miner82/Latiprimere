using Latiprimere.Documents.Designer.Canvas;
using Latiprimere.Documents.Designer.Editing;
using Latiprimere.Documents.Designer.Resources;
using Latiprimere.Documents.Designer.Tests.Builders;
using Latiprimere.Documents.Designer.Tests.Fakes;
using Latiprimere.Documents.Designer.ViewModels;
using Latiprimere.Documents.Elements;
using Xunit;

namespace Latiprimere.Documents.Designer.Tests.ViewModels;

/// <summary>
/// Typing in a text through the designer's view model (ADR 0081 as amended on 2026-12-26, step 5): one step to undo in
/// the document, styles for parts of it, the model's properties after braces, and going to the next text.
/// </summary>
public sealed class TypingTests
{
	private static readonly ElementPath Text = ElementPath.Root(DesignPart.Content).Child(0);

	[Fact]
	public void GivenATextWhenLettersAreTypedThenTheDocumentHasThemAndItIsOneStepToUndo()
	{
		// Arrange
		DocumentDesignerViewModel designer = TypingTests.Typing("Total", out TypingViewModel typing);

		// Act
		TypingTests.Type(typing, " due");
		string typed = TypingTests.Read(designer);
		designer.FinishTyping();
		designer.UndoCommand.Execute(null);

		// Assert
		Assert.Equal("Total due", typed);
		Assert.Equal("Total", TypingTests.Read(designer));
		Assert.False(designer.UndoCommand.CanExecute(null));
		Assert.Null(designer.Typing);
	}

	[Fact]
	public void GivenLettersTypedWhenTheyAreDeletedAgainThenTheDocumentIsUnchangedWithNothingToUndo()
	{
		// Arrange
		DocumentDesignerViewModel designer = TypingTests.Typing("Total", out TypingViewModel typing);
		DesignDocument before = designer.Document;

		// Act
		typing.Edited("Totals", 6);
		bool modified = designer.IsModified;
		typing.Edited("Total", 5);
		designer.FinishTyping();

		// Assert
		Assert.True(modified);
		Assert.Same(before, designer.Document);
		Assert.False(designer.IsModified);
		Assert.False(designer.UndoCommand.CanExecute(null));
	}

	[Fact]
	public void GivenWordsSelectedWhenMadeBoldThenOnlyTheyAreAndTheBarSaysSo()
	{
		// Arrange
		DocumentDesignerViewModel designer = TypingTests.Typing("Total due", out TypingViewModel typing);
		typing.Select(6, 9);

		// Act
		TypingViewModel.Toggle(typing.Bold);
		bool? chosen = typing.Bold.Value;
		typing.Select(0, 9);
		bool? all = typing.Bold.Value;

		// Assert
		TextRun[] runs = TypingTests.Runs(designer);
		Assert.Equal(["Total ", "due"], runs.Select(run => ((PlainTextRun)run).Text));
		Assert.Null(runs[0].Style);
		Assert.True(runs[1].Style!.IsBold);
		Assert.True(chosen);
		Assert.Null(all);
		Assert.True(typing.Bold.IsMixed);
	}

	[Fact]
	public void GivenPartlyBoldTextSelectedWhenToggledThenAllOfItIsBoldFirstAndThenNone()
	{
		// Arrange
		DocumentDesignerViewModel designer = TypingTests.Typing("Total due", out TypingViewModel typing);
		typing.Select(6, 9);
		TypingViewModel.Toggle(typing.Bold);
		typing.Select(0, 9);

		// Act
		TypingViewModel.Toggle(typing.Bold);
		bool all = TypingTests.Runs(designer).All(run => run.Style!.IsBold);
		TypingViewModel.Toggle(typing.Bold);

		// Assert
		Assert.True(all);
		Assert.DoesNotContain(TypingTests.Runs(designer), run => run.Style!.IsBold);
	}

	[Fact]
	public void GivenNothingSelectedWhenMadeBoldThenWhatIsTypedNextIs()
	{
		// Arrange
		DocumentDesignerViewModel designer = TypingTests.Typing("Total ", out TypingViewModel typing);

		// Act
		TypingViewModel.Toggle(typing.Bold);
		TypingTests.Type(typing, "due");

		// Assert
		TextRun[] runs = TypingTests.Runs(designer);
		Assert.Equal(2, runs.Length);
		Assert.Null(runs[0].Style);
		Assert.Equal("due", ((PlainTextRun)runs[1]).Text);
		Assert.True(runs[1].Style!.IsBold);
	}

	[Fact]
	public void GivenTwoSizesSelectedWhenOneIsTypedInTheBarThenBothHaveItAndKeepTheirColours()
	{
		// Arrange
		TextStyle red = TextStyle.Default with { Color = Color.FromRgb(200, 0, 0) };
		DocumentDesignerViewModel designer = TypingTests.Typing([new PlainTextRun { Text = "ab", Style = red.WithSize(10) }, new PlainTextRun { Text = "cd", Style = TextStyle.Default.WithSize(20) }], out TypingViewModel typing);
		typing.Select(0, 4);
		bool mixed = typing.Size.IsMixed;

		// Act
		typing.Size.Text = "14";
		typing.Size.Commit();

		// Assert
		Assert.True(mixed);
		Assert.Equal([14.0, 14.0], TypingTests.Runs(designer).Select(run => run.Style!.Size));
		Assert.Equal(red.Color, TypingTests.Runs(designer)[0].Style!.Color);
		Assert.Equal(Color.Black, TypingTests.Runs(designer)[1].Style!.Color);
	}

	[Fact]
	public void GivenAnEqualLetterInAnotherStyleWhenOneIsDeletedThenTheOneBeforeTheCaretGoes()
	{
		// Arrange: a bold "a", then a plain one
		DocumentDesignerViewModel designer = TypingTests.Typing([new PlainTextRun { Text = "a", Style = TextStyle.Default.Bold() }, new PlainTextRun { Text = "a" }], out TypingViewModel typing);

		// Act: Backspace at the end
		typing.Edited("a", 1);

		// Assert
		Assert.True(Assert.Single(TypingTests.Runs(designer)).Style!.IsBold);
	}

	[Fact]
	public void GivenWordsAndAStyleTypedWhenUndoneThenEachIsAStepAndTheyComeBack()
	{
		// Arrange
		DocumentDesignerViewModel designer = TypingTests.Typing(string.Empty, out TypingViewModel typing);
		TypingTests.Type(typing, "one two");
		typing.Select(0, 3);
		TypingViewModel.Toggle(typing.Bold);

		// Act
		typing.Undo();
		bool plain = TypingTests.Runs(designer).All(run => run.Style?.IsBold != true);
		typing.Undo();
		string first = typing.Text.Text;
		typing.Undo();
		string none = typing.Text.Text;
		typing.Redo();
		typing.Redo();
		typing.Redo();

		// Assert
		Assert.True(plain);
		Assert.Equal("one ", first);
		Assert.Equal(string.Empty, none);
		Assert.Equal("one two", TypingTests.Read(designer));
		Assert.True(TypingTests.Runs(designer)[0].Style!.IsBold);
	}

	[Fact]
	public void GivenBracesTypedWhenAPropertyIsChosenThenItsPlaceholderIsPutInTheirPlace()
	{
		// Arrange
		DocumentDesignerViewModel designer = new DocumentDesignerViewModel(SampleDocuments.Containers());
		designer.StartTyping(TypingTests.Text, TypingStart.End);
		TypingViewModel typing = designer.Typing!;

		// Act
		TypingTests.Type(typing, " {{");
		string[] all = typing.Suggestions.Select(option => option.Text).ToArray();
		TypingTests.Type(typing, "na");
		string[] fitting = typing.Suggestions.Select(option => option.Text).ToArray();
		typing.UseSuggestion();

		// Assert
		Assert.Contains("{{Name}}", all);
		Assert.Contains("{{$page}}", all);
		Assert.Equal("{{Name}}", fitting[0]);
		Assert.Equal("Hello {{Name}} {{Name}}", TypingTests.Read(designer));
		Assert.False(typing.HasSuggestions);
		Assert.All(TypingTests.Runs(designer).OfType<PlaceholderRun>(), run => Assert.Equal("friend", run.Placeholder.Default));
	}

	[Fact]
	public void GivenTheListClosedWhenMoreIsTypedThenItStaysClosedUntilOtherBracesAreTyped()
	{
		// Arrange
		DocumentDesignerViewModel designer = new DocumentDesignerViewModel(SampleDocuments.Containers());
		designer.StartTyping(TypingTests.Text, TypingStart.End);
		TypingViewModel typing = designer.Typing!;
		TypingTests.Type(typing, "{{");

		// Act
		typing.DismissSuggestions();
		TypingTests.Type(typing, "N");
		bool closed = !typing.HasSuggestions;
		TypingTests.Type(typing, "ame}} {{");

		// Assert
		Assert.True(closed);
		Assert.True(typing.HasSuggestions);
	}

	[Fact]
	public void GivenACharacterTheFontLacksWhenTypedThenItIsLeftOutAndTheStatusLineSaysWhy()
	{
		// Arrange
		DocumentDesignerViewModel designer = TypingTests.Typing("Total", out TypingViewModel typing);

		// Act
		bool taken = typing.Edited("Total\u65e5", 6);

		// Assert
		Assert.False(taken);
		Assert.Equal("Total", typing.State.Text.Text);
		Assert.Equal("Total", TypingTests.Read(designer));
		Assert.NotEqual(DesignerStrings.TypingStarted, designer.Canvas.Status);
	}

	[Fact]
	public async Task GivenTheTextsOfADocumentWhenGoneThroughThenTheyFollowItsOrderIntoTheTablesCells()
	{
		// Arrange: from the document's first text, its header
		DocumentDesignerViewModel designer = new DocumentDesignerViewModel(SampleDocuments.Containers(), TimeSpan.FromHours(1));
		await designer.Canvas.RedrawAsync(TimeSpan.Zero);
		designer.StartTyping(ElementPath.Root(DesignPart.Header), TypingStart.All);
		List<string> texts = new List<string>();

		// Act
		while (designer.Typing is TypingViewModel typing && texts.Count < 20)
		{
			texts.Add(typing.Text.Text);
			designer.TypeInNext(back: false);
		}

		designer.StartTyping(TypingTests.Text, TypingStart.All);
		designer.TypeInNext(back: true);

		// Assert
		Assert.Equal(["Header", "Hello {{Name}}", "Left", "Item", "Qty", "{{Description}}", "{{Quantity}}"], texts);
		Assert.Equal("Header", designer.Typing?.Text.Text);
		Assert.False(designer.IsModified);
	}

	[Fact]
	public void GivenAnImageWhenOpenedThenAPictureIsAskedFor()
	{
		// Arrange
		FakeImagePicker picker = new FakeImagePicker(null);
		DesignDocument document = new DesignDocument { Page = PageSettings.For(MediaSize.A4), Content = PanelElement.Stacked([new ImageElement { ImagePlaceholder = Placeholder.For("Logo") }]) };
		DocumentDesignerViewModel designer = new DocumentDesignerViewModel(document) { ImagePicker = picker };

		// Act
		bool opened = designer.Open(TypingTests.Text, 0, null);

		// Assert
		Assert.True(opened);
		Assert.Equal(1, picker.Asked);
		Assert.Equal(TypingTests.Text, designer.Canvas.Selected);
	}

	[Fact]
	public void GivenATextInTwoSizesWhenChosenThenThePanelEditsItsWordsAndSaysSeveralValues()
	{
		// Arrange
		DocumentDesignerViewModel designer = TypingTests.Designer(
		[
			new PlainTextRun { Text = "Total ", Style = TextStyle.Default.WithSize(10) },
			new PlainTextRun { Text = "due", Style = TextStyle.Default.WithSize(20).Bold() }
		]);

		designer.Choose(TypingTests.Text);
		string? sizes = TypingTests.Editor<NumberPropertyEditorViewModel>(designer, DesignerStrings.PropertySize).Placeholder;

		// Act: other words first, then one size
		TextPropertyEditorViewModel words = TypingTests.Editor<TextPropertyEditorViewModel>(designer, DesignerStrings.PropertyText);
		words.Text = "Total now due";
		words.Commit();
		TextRun[] typed = TypingTests.Runs(designer);
		NumberPropertyEditorViewModel size = TypingTests.Editor<NumberPropertyEditorViewModel>(designer, DesignerStrings.PropertySize);
		size.Text = "12";
		size.Commit();

		// Assert
		Assert.Equal(DesignerStrings.SeveralValues, sizes);
		Assert.Equal([10.0, 20.0], typed.Select(run => run.Style!.Size));
		Assert.Equal("Total now due", TypingTests.Read(designer));
		Assert.Equal([12.0, 12.0], TypingTests.Runs(designer).Select(run => run.Style!.Size));
		Assert.Equal([false, true], TypingTests.Runs(designer).Select(run => run.Style!.IsBold));
	}

	[Fact]
	public void GivenANewTextPlacedWhenItIsInsertedThenItsWordsAreSelectedToTypeOver()
	{
		// Arrange
		DocumentDesignerViewModel designer = new DocumentDesignerViewModel(SampleDocuments.Containers());
		int placed = 0;
		designer.NewElementPlaced += (sender, e) => placed++;

		// Act
		designer.InsertNew(NewElementKind.Text);

		// Assert
		Assert.NotNull(designer.Typing);
		Assert.Equal((0, designer.Typing.Text.Text.Length), (designer.Typing.State.Anchor, designer.Typing.State.Caret));
		Assert.Equal(0, placed);
	}

	[Fact]
	public void GivenATextTypedInWhenAnotherEditIsMadeThenTypingIsFinishedAndEachIsAStep()
	{
		// Arrange
		DocumentDesignerViewModel designer = TypingTests.Typing("Total", out TypingViewModel typing);
		TypingTests.Type(typing, "s");

		// Act
		designer.DuplicateCommand.Execute(null);
		bool finished = designer.Typing is null;
		designer.UndoCommand.Execute(null);
		string typed = TypingTests.Read(designer);
		designer.UndoCommand.Execute(null);

		// Assert
		Assert.True(finished);
		Assert.Equal("Totals", typed);
		Assert.Equal("Total", TypingTests.Read(designer));
	}

	[Fact]
	public void GivenBracesTypedWhenThePropertiesAreListedThenTheStatusLineSaysWhichIsChosen()
	{
		// Arrange
		DocumentDesignerViewModel designer = TypingTests.Typing("Page ", out TypingViewModel typing);

		// Act: the model has none, so the page numbers are offered
		TypingTests.Type(typing, "{{");
		string? opened = designer.Canvas.Status;
		typing.StepSuggestion(1);
		string? stepped = designer.Canvas.Status;
		TypingTests.Type(typing, "$");
		string? typed = designer.Canvas.Status;
		typing.DismissSuggestions();

		// Assert
		Assert.Equal(DesignerStrings.FormatTypingSuggestion(DesignerStrings.TypingPageNumber, 1, 2), opened);
		Assert.Equal(DesignerStrings.FormatTypingSuggestion(DesignerStrings.TypingPageCount, 2, 2), stepped);
		Assert.Equal(stepped, typed);
		Assert.Equal(DesignerStrings.TypingStarted, designer.Canvas.Status);
	}

	[Fact]
	public void GivenAPropertyChosenInTheListWhenPutInThenTheStatusLineSaysHowTypingGoesOn()
	{
		// Arrange
		DocumentDesignerViewModel designer = TypingTests.Typing("Page ", out TypingViewModel typing);
		TypingTests.Type(typing, "{{");

		// Act
		typing.UseSuggestion();

		// Assert
		Assert.Equal("Page {{$page}}", TypingTests.Read(designer));
		Assert.Equal(DesignerStrings.TypingStarted, designer.Canvas.Status);
	}

	[Fact]
	public void GivenABarcodeWhenOpenedThenItsDataIsAskedForAndNothingElseIsOpened()
	{
		// Arrange
		DocumentDesignerViewModel designer = new DocumentDesignerViewModel(SampleDocuments.Containers());
		ElementPath barcode = ElementPath.Root(DesignPart.Content).Child(1).Child(1).Child(0);
		int asked = 0;
		designer.DataOpened += (sender, e) => asked++;

		// Act
		bool opened = designer.Open(barcode, 0, null);
		bool panel = designer.Open(ElementPath.Root(DesignPart.Content), 0, null);

		// Assert
		Assert.True(opened);
		Assert.False(panel);
		Assert.Equal(1, asked);
		Assert.Null(designer.Typing);
	}

	[Fact]
	public void GivenAPageNumberInAFormatOfItsOwnWhenOpenedThenTheStatusLineSaysWhyItCannotBeTypedIn()
	{
		// Arrange
		DocumentDesignerViewModel designer = TypingTests.Designer([new PageNumberRun { Format = "{0:000}" }]);

		// Act
		bool started = designer.StartTyping(TypingTests.Text, TypingStart.End);

		// Assert
		Assert.False(started);
		Assert.Equal(DesignerStrings.TextNumberFormatted, designer.Canvas.Status);
	}

	[Fact]
	public void GivenATextTypedInWhenLaidOutThenItsBoxIsThereButNotItsWords()
	{
		// Arrange
		DesignDocument document = TypingTests.Document([new PlainTextRun { Text = "Total" }]);
		CanvasView view = new CanvasView(document, null, Filled: false);

		// Act
		CanvasLayout shown = CanvasLayout.LayOut(view);
		CanvasLayout typed = CanvasLayout.LayOut(view with { Typing = new TypedCopy(TypingTests.Text, 0) });

		// Assert
		Assert.Equal(shown.Pages[0].Boxes, typed.Pages[0].Boxes);
		Assert.True(typed.Pdf.Length < shown.Pdf.Length);
		Assert.Null(shown.Room);
		Assert.Null(typed.Room!.Grows);
	}

	[Theory]
	[InlineData("Left", TextAlignment.Left)]
	[InlineData("Centre", TextAlignment.Center)]
	[InlineData("Right", TextAlignment.Right)]
	public void GivenATextAsWideAsItsWordsWhenTypedInThenItHasRoomToGrowFromItsSide(string alignment, TextAlignment grows)
	{
		// Arrange
		DesignDocument document = TypingTests.Document([new PlainTextRun { Text = "Total" }]);
		document = Alignments.SetAcross(document, TypingTests.Text, Enum.Parse<ElementAlignment>(alignment)).Document;
		ElementPath text = Decorations.ElementOf(document, TypingTests.Text);

		// Act
		TypingRoom room = CanvasLayout.LayOut(new CanvasView(document, null, Filled: false) { Typing = new TypedCopy(text, 0) }).Room!;

		// Assert
		Assert.Equal(grows, room.Grows);
		Assert.Equal(document.Page.ContentWidth.Points, room.Width, 0.3);
	}

	[Fact]
	public void GivenAFilledListWhenOneOfItsTextsIsTypedInThenOnlyThatCopyGivesUpItsWords()
	{
		// Arrange
		DocumentDesignerViewModel designer = new DocumentDesignerViewModel(SampleDocuments.Containers());
		ElementPath cell = designer.Document.Root(DesignPart.Content) is PanelElement ? ElementPath.Root(DesignPart.Content).Child(3).Child(2) : TypingTests.Text;
		CanvasView view = new CanvasView(designer.Document, designer.Model, Filled: true);

		// Act
		CanvasLayout typed = CanvasLayout.LayOut(view with { Typing = new TypedCopy(cell, 1) });

		// Assert
		ElementBox[] copies = typed.Pages.SelectMany(page => page.Boxes).Where(box => box.Path.Equals(cell)).ToArray();
		Assert.True(copies.Length > 1);
		Assert.Equal(Enumerable.Range(0, copies.Length), copies.Select(box => box.Copy));
		Assert.NotNull(typed.Room);
	}

	private static T Editor<T>(DocumentDesignerViewModel designer, string name)
		where T : PropertyEditorViewModel
	{
		return designer.PropertyGroups.SelectMany(group => group.Editors).OfType<T>().First(editor => editor.Name == name);
	}

	private static void Type(TypingViewModel typing, string letters)
	{
		foreach (char letter in letters)
		{
			int caret = typing.State.Caret;
			typing.Edited(typing.Text.Text.Insert(caret, letter.ToString()), caret + 1);
		}
	}

	private static DocumentDesignerViewModel Typing(string text, out TypingViewModel typing)
	{
		return TypingTests.Typing([new PlainTextRun { Text = text }], out typing);
	}

	private static DocumentDesignerViewModel Typing(TextRun[] runs, out TypingViewModel typing)
	{
		DocumentDesignerViewModel designer = TypingTests.Designer(runs);
		Assert.True(designer.StartTyping(TypingTests.Text, TypingStart.End));
		typing = designer.Typing!;

		return designer;
	}

	private static DocumentDesignerViewModel Designer(TextRun[] runs)
	{
		return new DocumentDesignerViewModel(TypingTests.Document(runs));
	}

	private static DesignDocument Document(TextRun[] runs)
	{
		return new DesignDocument { Page = PageSettings.For(MediaSize.A4), Content = PanelElement.Stacked([new TextElement { Runs = runs }]) };
	}

	private static TextRun[] Runs(DocumentDesignerViewModel designer)
	{
		return ((TextElement)designer.Document.Get(TypingTests.Text)).Runs.ToArray();
	}

	private static string Read(DocumentDesignerViewModel designer)
	{
		return TextRuns.Format(TypingTests.Runs(designer));
	}
}
