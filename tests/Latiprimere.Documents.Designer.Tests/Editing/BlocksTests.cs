using Latiprimere.Documents.Designer.Canvas;
using Latiprimere.Documents.Designer.Editing;
using Latiprimere.Documents.Designer.Models;
using Latiprimere.Documents.Designer.Resources;
using Latiprimere.Documents.Designer.Tests.Builders;
using Latiprimere.Documents.Designer.Tests.Models;
using Latiprimere.Documents.Designer.ViewModels;
using Latiprimere.Documents.Elements;
using Latiprimere.Documents.Templates;
using Xunit;

namespace Latiprimere.Documents.Designer.Tests.Editing;

/// <summary>
/// The toolbox's ready-made blocks (ADR 0081 as amended on 2026-12-26, step 6): ordinary elements that fit wherever
/// they're put, with sample text to type over or to drop a value from the model on.
/// </summary>
public sealed class BlocksTests
{
	private static readonly ElementPath Content = ElementPath.Root(DesignPart.Content);

	/// <summary>Gets each block's name with a page's width in millimetres: A4, two rolls, and a label.</summary>
	public static TheoryData<string, double> OnPages
	{
		get
		{
			TheoryData<string, double> data = new TheoryData<string, double>();

			foreach (NewElementKind kind in Enum.GetValues<NewElementKind>().Where(Blocks.IsBlock))
			{
				foreach (double width in new[] { 210.0, 80, 58, 50 })
				{
					data.Add(kind.ToString(), width);
				}
			}

			return data;
		}
	}

	[Theory]
	[MemberData(nameof(BlocksTests.OnPages))]
	public void GivenABlockWhenInsertedOnAPageThenItFitsAndIsSavedAsOrdinaryElements(string name, double width)
	{
		// Arrange
		NewElementKind kind = Enum.Parse<NewElementKind>(name);
		PageSettings page = width == 210 ? PageSettings.For(MediaSize.A4) : PageSettings.ForRoll(Length.FromMillimeters(width)).WithMargins(Length.FromMillimeters(3));
		DesignDocument document = new DesignDocument { Page = page, Content = PanelElement.Stacked([]) };

		// Act
		DesignDocument made = EditCommands.InsertInto(document, BlocksTests.Content, 0, NewElements.Make(kind, document)).Document;
		CanvasLayout layout = CanvasLayout.LayOut(new CanvasView(made, null, Filled: false));
		using MemoryStream saved = new MemoryStream();
		made.ToTemplate().Save(saved);
		saved.Position = 0;
		DesignDocument opened = DesignDocument.FromTemplate(DocumentTemplate.Load(saved));

		// Assert
		ElementBox box = layout.Pages[0].Boxes.First(found => found.Path.Equals(BlocksTests.Content.Child(0)));
		Assert.Single(layout.Pages);
		Assert.True(box.Height > 0);
		Assert.True(box.X + box.Width <= page.Margins.Left.Points + page.ContentWidth.Points + 0.01);
		Assert.Equal(layout.Pages[0].Boxes.Count, CanvasLayout.LayOut(new CanvasView(opened, null, Filled: false)).Pages[0].Boxes.Count);
	}

	[Theory]
	[InlineData("Heading", 1)]
	[InlineData("LabelValue", 2)]
	[InlineData("Address", 4)]
	[InlineData("Total", 1)]
	[InlineData("Letterhead", 3)]
	[InlineData("TwoColumns", 2)]
	[InlineData("Signature", 1)]
	public void GivenABlockWhenAValueIsDroppedOnItsSampleTextThenItTakesItsPlaceInItsStyle(string name, int samples)
	{
		// Arrange
		DesignDocument document = new DesignDocument { Page = PageSettings.For(MediaSize.A4), Content = PanelElement.Stacked([]) };
		document = EditCommands.InsertInto(document, BlocksTests.Content, 0, NewElements.Make(Enum.Parse<NewElementKind>(name), document)).Document;
		DesignModel model = ModelSamples.Read(ModelSamples.Order);
		ModelField number = ModelSamples.Field(model, "Number");
		List<(ElementPath Path, TextElement Text)> texts = BlocksTests.Texts(document.Content, BlocksTests.Content).ToList();
		int replaced = 0;

		// Act
		foreach ((ElementPath path, TextElement text) in texts)
		{
			TextElement used = (TextElement)ModelUse.Use(document, OutlineTarget.Element(path), model, number, null).Document.Get(path);

			if (used.Runs is [PlaceholderRun only])
			{
				Assert.Equal(text.Runs[0].Style, only.Style);
				replaced++;
			}
		}

		// Assert: all but a total's own label
		Assert.Equal(samples, replaced);
		Assert.Equal(name == "Total" ? 1 : 0, texts.Count - replaced);
	}

	[Theory]
	[InlineData("LabelValue", 80)]
	[InlineData("Letterhead", 80)]
	[InlineData("Total", 80)]
	[InlineData("Signature", 70)]
	[InlineData("Address", 30)]
	public void GivenABlockWhenPutInAPanelWithAbsolutePositioningThenItHasAWidthItReadsIn(string name, double width)
	{
		// Arrange
		DesignDocument document = SampleDocuments.Containers();
		ElementPath absolute = BlocksTests.Content.Child(2);

		// Act
		DesignDocument made = EditCommands.InsertPlaced(document, absolute, NewElements.Make(Enum.Parse<NewElementKind>(name), document), Length.Zero, Length.Zero).Document;
		CanvasLayout layout = CanvasLayout.LayOut(new CanvasView(made, null, Filled: false));

		// Assert
		Assert.Equal(width, ((PanelElement)made.Get(absolute)).Items[^1].Width!.Value.FixedWidth.Millimeters, 6);
		Assert.Contains(layout.Pages[0].Boxes, box => box.Path.Equals(absolute.Child(1)));
	}

	[Fact]
	public void GivenADocumentInAnotherTextStyleWhenAHeadingIsMadeThenItIsLargerAndBoldInThatFont()
	{
		// Arrange
		DesignDocument document = SampleDocuments.Containers() with { DefaultTextStyle = TextStyle.Default.WithFamily(FontFamily.Times).WithSize(12) };

		// Act
		TextStyle style = ((TextElement)NewElements.Make(NewElementKind.Heading, document)).Runs[0].Style!;

		// Assert
		Assert.Equal((FontFamily.Times, 19.0, true), (style.Family, style.Size, style.IsBold));
	}

	[Fact]
	public void GivenALetterheadWhenPlacedThenItsWordsAreTypedOverOneAfterAnotherWithTab()
	{
		// Arrange
		DesignDocument document = new DesignDocument { Page = PageSettings.For(MediaSize.A4), Content = PanelElement.Stacked([]) };
		DocumentDesignerViewModel designer = new DocumentDesignerViewModel(document, TimeSpan.Zero);
		int placed = 0;
		designer.NewElementPlaced += (sender, e) => placed++;

		// Act
		bool made = designer.InsertNew(NewElementKind.Letterhead);
		TypingViewModel typing = designer.Typing!;
		string first = typing.Text.Text;
		(int, int) selected = (typing.State.Anchor, typing.State.Caret);
		typing.Edited("Corner Shop", 11);
		designer.FinishTyping();
		designer.UndoCommand.Execute(null);
		designer.UndoCommand.Execute(null);

		// Assert: the words, then the block, are each a step to undo
		Assert.True(made);
		Assert.Equal(DesignerStrings.SampleCompany, first);
		Assert.Equal((0, first.Length), selected);
		Assert.Equal(0, placed);
		Assert.Same(document, designer.Document);
	}

	[Fact]
	public async Task GivenAnAddressWhenPlacedThenTabGoesThroughItsLines()
	{
		// Arrange
		DesignDocument document = new DesignDocument { Page = PageSettings.For(MediaSize.A4), Content = PanelElement.Stacked([]) };
		DocumentDesignerViewModel designer = new DocumentDesignerViewModel(document, TimeSpan.FromHours(1));
		designer.InsertNew(NewElementKind.Address);
		await designer.Canvas.RedrawAsync(TimeSpan.Zero);
		List<string> lines = new List<string>();

		// Act
		while (designer.Typing is TypingViewModel typing && lines.Count < 10)
		{
			lines.Add(typing.Text.Text);
			designer.TypeInNext(back: false);
		}

		// Assert
		Assert.Equal([DesignerStrings.SampleName, DesignerStrings.SampleStreet, DesignerStrings.SampleCity, DesignerStrings.SampleCountry], lines);
	}

	private static IEnumerable<(ElementPath Path, TextElement Text)> Texts(DocumentElement element, ElementPath path)
	{
		return element is TextElement text
			? [(path, text)]
			: ElementTree.Children(element).SelectMany((child, index) => BlocksTests.Texts(child, path.Child(index)));
	}
}
