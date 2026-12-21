using Latiprimere.Documents.Designer.Editing;
using Latiprimere.Documents.Designer.Resources;
using Latiprimere.Documents.Designer.Tests.Builders;
using Latiprimere.Documents.Designer.ViewModels;
using Latiprimere.Documents.Elements;
using Xunit;

namespace Latiprimere.Documents.Designer.Tests.Editing;

/// <summary>
/// An element's alignment in its space (ADR 0081, D7 as amended on 2026-12-20): read and set through the align and
/// size elements around it, in the panel and from the menu's commands.
/// </summary>
public sealed class AlignmentsTests
{
	private static readonly ElementPath Content = ElementPath.Root(DesignPart.Content);

	[Fact]
	public void GivenAnImageWithAWidthWhenAlignedAcrossThenAnAlignGoesAroundItsSizeAndItStaysChosen()
	{
		// Arrange: an image in a size 40 mm wide, inside padding
		(DesignDocument document, ImageElement image) = AlignmentsTests.Sized();

		// Act
		EditResult centred = Alignments.SetAcross(document, AlignmentsTests.Content.Child(0).Child(0).Child(0), ElementAlignment.Centre);
		EditResult right = Alignments.SetAcross(centred.Document, centred.Document.Find(image)!, ElementAlignment.Right);

		// Assert: one align around the padding, changed in place, and the image chosen
		AlignElement align = Assert.IsType<AlignElement>(right.Document.Get(AlignmentsTests.Content.Child(0)));
		Assert.Equal(HorizontalAlignment.Right, align.Horizontal);
		Assert.IsType<SizeElement>(Assert.IsType<PaddingElement>(align.Content).Content);
		Assert.Equal(OutlineTarget.Element(right.Document.Find(image)!), right.Selection);
		Assert.Equal(ElementAlignment.Right, Alignments.Across(right.Document, right.Document.Find(image)!));
	}

	[Fact]
	public void GivenAnAlignedImageWhenSetToFillThenItsWidthAndAlignAreTakenAway()
	{
		// Arrange
		(DesignDocument document, ImageElement image) = AlignmentsTests.Sized();
		document = Alignments.SetAcross(document, AlignmentsTests.Content.Child(0).Child(0).Child(0), ElementAlignment.Centre).Document;

		// Act
		EditResult filled = Alignments.SetAcross(document, document.Find(image)!, ElementAlignment.Fill);

		// Assert: the size, which had only a width, and the align are gone; the padding stays
		PaddingElement padding = Assert.IsType<PaddingElement>(filled.Document.Get(AlignmentsTests.Content.Child(0)));
		Assert.Same(image, padding.Content);
		Assert.Equal(ElementAlignment.Fill, Alignments.Across(filled.Document, filled.Document.Find(image)!));
		Assert.Equal(OutlineTarget.Element(filled.Document.Find(image)!), filled.Selection);
	}

	[Fact]
	public void GivenElementsWithNoAlignWhenReadThenAWidthReadsAsLeftAndNoneAsFill()
	{
		// Arrange
		(DesignDocument document, ImageElement image) = AlignmentsTests.Sized();

		// Act
		ElementAlignment sized = Alignments.Across(document, document.Find(image)!);
		ElementAlignment text = Alignments.Across(document, AlignmentsTests.Content.Child(1));

		// Assert
		Assert.Equal(ElementAlignment.Left, sized);
		Assert.Equal(ElementAlignment.Fill, text);
		Assert.Equal(VerticalAlignment.Top, Alignments.Down(document, AlignmentsTests.Content.Child(1)));
	}

	[Fact]
	public void GivenAnElementWhenAlignedDownAndBackToTheTopThenTheAlignComesAndGoes()
	{
		// Arrange: text in the sample's row
		DesignDocument document = SampleDocuments.Containers();
		ElementPath text = AlignmentsTests.Content.Child(1).Child(0);
		DocumentElement element = document.Get(text);

		// Act
		EditResult middle = Alignments.SetDown(document, text, VerticalAlignment.Middle);
		EditResult top = Alignments.SetDown(middle.Document, middle.Document.Find(element)!, VerticalAlignment.Top);

		// Assert
		AlignElement align = Assert.IsType<AlignElement>(middle.Document.Get(text));
		Assert.Equal(VerticalAlignment.Middle, align.Vertical);
		Assert.Null(align.Horizontal);
		Assert.Equal(VerticalAlignment.Middle, Alignments.Down(middle.Document, middle.Document.Find(element)!));
		Assert.Same(element, top.Document.Get(text));
	}

	[Fact]
	public void GivenTheTopOrAnAlignWhenAskedThenTheyCantBeAligned()
	{
		// Arrange
		DesignDocument document = Alignments.SetDown(SampleDocuments.Containers(), AlignmentsTests.Content.Child(0), VerticalAlignment.Bottom).Document;

		// Act and assert
		Assert.False(Alignments.CanAlign(document, AlignmentsTests.Content));
		Assert.False(Alignments.CanAlign(document, AlignmentsTests.Content.Child(0)));
		Assert.True(Alignments.CanAlign(document, AlignmentsTests.Content.Child(0).Child(0)));
	}

	[Fact]
	public void GivenTheChosenImageWhenItsAlignmentIsChangedInThePanelThenItStaysChosenAndThePanelShowsIt()
	{
		// Arrange
		(DesignDocument document, ImageElement image) = AlignmentsTests.Sized();
		DocumentDesignerViewModel designer = new DocumentDesignerViewModel(document);
		designer.Choose(AlignmentsTests.Content.Child(0).Child(0).Child(0));
		string? focused = null;
		designer.PropertyRestructured += (sender, property) => focused = property.Name;

		// Act
		AlignmentsTests.Alignment(designer).SelectedIndex = (int)ElementAlignment.Centre;

		// Assert: the image is still chosen, and the panel, shown afresh, says centred
		ElementPath now = designer.Document.Find(image)!;
		Assert.Equal(now, designer.Canvas.Selected);
		Assert.Equal((int)ElementAlignment.Centre, AlignmentsTests.Alignment(designer).SelectedIndex);
		Assert.Equal(DesignerStrings.PropertyAlignment, focused);
	}

	[Fact]
	public void GivenTheChosenImageWhenTheMenusCommandsAlignItThenItStaysChosen()
	{
		// Arrange
		(DesignDocument document, ImageElement image) = AlignmentsTests.Sized();
		DocumentDesignerViewModel designer = new DocumentDesignerViewModel(document);
		designer.Choose(AlignmentsTests.Content.Child(0).Child(0).Child(0));

		// Act
		designer.AlignAcrossCommand.Execute(ElementAlignment.Right);
		designer.AlignDownCommand.Execute(VerticalAlignment.Bottom);

		// Assert
		ElementPath now = designer.Document.Find(image)!;
		Assert.Equal(now, designer.Canvas.Selected);
		Assert.Equal(ElementAlignment.Right, Alignments.Across(designer.Document, now));
		Assert.Equal(VerticalAlignment.Bottom, Alignments.Down(designer.Document, now));
		Assert.Single(AlignmentsTests.Aligns(designer.Document.Get(AlignmentsTests.Content.Child(0))));
	}

	/// <summary>
	/// Makes the sample with an image in a size 40 mm wide, inside padding, first in its content.
	/// </summary>
	/// <returns>The document and the image.</returns>
	private static (DesignDocument Document, ImageElement Image) Sized()
	{
		ImageElement image = new ImageElement { Image = SampleImages.Wide() };
		PaddingElement padding = new PaddingElement { Padding = Edges.All(Length.FromMillimeters(2)), Content = new SizeElement { Width = Length.FromMillimeters(40), Content = image } };

		return (EditCommands.InsertInto(SampleDocuments.Containers(), AlignmentsTests.Content, 0, padding).Document, image);
	}

	/// <summary>
	/// Finds the panel's alignment across.
	/// </summary>
	/// <param name="designer">The designer.</param>
	/// <returns>Its editor.</returns>
	private static ChoicePropertyEditorViewModel Alignment(DocumentDesignerViewModel designer)
	{
		return designer.PropertyGroups
			.Where(group => group.Name == DesignerStrings.GroupLayout)
			.SelectMany(group => group.Editors)
			.OfType<ChoicePropertyEditorViewModel>()
			.Single(editor => editor.Name == DesignerStrings.PropertyAlignment);
	}

	/// <summary>
	/// Lists the align elements in a run of decorations.
	/// </summary>
	/// <param name="element">The run's top.</param>
	/// <returns>The align elements.</returns>
	private static IEnumerable<AlignElement> Aligns(DocumentElement element)
	{
		for (DocumentElement at = element; at is DecorationElement decoration; at = decoration.Content)
		{
			if (at is AlignElement align)
			{
				yield return align;
			}
		}
	}
}
