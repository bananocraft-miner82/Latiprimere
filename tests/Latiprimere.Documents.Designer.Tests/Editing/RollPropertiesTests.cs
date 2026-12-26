using Latiprimere.Documents.Designer.Editing;
using Latiprimere.Documents.Designer.Resources;
using Latiprimere.Documents.Designer.Tests.Builders;
using Xunit;

namespace Latiprimere.Documents.Designer.Tests.Editing;

/// <summary>
/// The document's paper as a roll (ADR 0090, D6): offered with the paper sizes, of any width, and never landscape.
/// </summary>
public sealed class RollPropertiesTests
{
	[Fact]
	public void GivenASheetWhenARollIsChosenThenThePageIsOneWithItsOwnMarginsAndBackAgain()
	{
		// Arrange
		DesignDocument sheet = SampleDocuments.Containers();

		// Act
		DesignDocument roll = RollPropertiesTests.Choose(sheet, "Roll, 80 mm wide");
		DesignDocument back = RollPropertiesTests.Choose(roll, MediaSize.A4.DisplayName);

		// Assert
		Assert.True(roll.Page.IsRoll);
		Assert.Equal(80, roll.Page.Width.Millimeters, 6);
		Assert.Equal(Edges.All(Length.FromMillimeters(5)), roll.Page.Margins);
		Assert.False(back.Page.IsRoll);
		Assert.Equal(sheet.Page.Margins, back.Page.Margins);
		Assert.Equal(MediaSize.A4.Name, back.Page.Size.Name);
	}

	[Fact]
	public void GivenMarginsOfItsOwnWhenARollIsChosenThenTheyAreKept()
	{
		// Arrange
		Edges margins = Edges.Symmetric(Length.FromMillimeters(4), Length.FromMillimeters(12));
		DesignDocument sheet = SampleDocuments.Containers() with { Page = PageSettings.For(MediaSize.A4).WithMargins(margins) };

		// Act and Assert
		Assert.Equal(margins, RollPropertiesTests.Choose(sheet, "Roll, 58 mm wide").Page.Margins);
	}

	[Fact]
	public void GivenALandscapeSheetWhenARollIsChosenThenItIsUprightAndLandscapeIsNotOffered()
	{
		// Arrange
		DesignDocument sheet = SampleDocuments.Containers() with { Page = PageSettings.For(MediaSize.A4).Landscape() };

		// Act
		DesignDocument roll = RollPropertiesTests.Choose(sheet, "Roll, 80 mm wide");

		// Assert
		Assert.False(roll.Page.IsLandscape);
		Assert.DoesNotContain(DocumentProperties.For(roll), property => property.Name == DesignerStrings.PropertyLandscape);
		Assert.DoesNotContain(DocumentProperties.For(sheet), property => property.Name == DesignerStrings.PropertyRollWidth);
	}

	[Fact]
	public void GivenARollWhenItsWidthIsTypedThenItIsThatWideAndNamedAmongThePapers()
	{
		// Arrange
		DesignDocument roll = SampleDocuments.Containers() with { Page = PageSettings.ForRoll(Length.FromMillimeters(80)).WithMargins(Length.FromMillimeters(3)) };
		TextDesignProperty width = DocumentProperties.For(roll).OfType<TextDesignProperty>().Single(property => property.Name == DesignerStrings.PropertyRollWidth);

		// Act
		DesignDocument changed = width.Write(roll, "7 cm");

		// Assert
		ChoiceDesignProperty paper = RollPropertiesTests.Paper(changed);
		Assert.Equal("80", width.Read(roll));
		Assert.Equal(70, changed.Page.Width.Millimeters, 6);
		Assert.Equal(Edges.All(Length.FromMillimeters(3)), changed.Page.Margins);
		Assert.Equal("Roll, 70 mm wide", paper.Choices[paper.Read(changed)]);
		Assert.Equal("Roll, 70 mm wide", Outline.For(changed).Summary);
		Assert.Throws<ArgumentOutOfRangeException>(() => width.Write(roll, "6"));
	}

	/// <summary>
	/// Gets a document's paper property.
	/// </summary>
	private static ChoiceDesignProperty Paper(DesignDocument document)
	{
		return DocumentProperties.For(document).OfType<ChoiceDesignProperty>().Single(property => property.Name == DesignerStrings.PropertyPaper);
	}

	/// <summary>
	/// Chooses a document's paper by its name.
	/// </summary>
	private static DesignDocument Choose(DesignDocument document, string name)
	{
		ChoiceDesignProperty paper = RollPropertiesTests.Paper(document);

		return paper.Write(document, paper.Choices.ToList().IndexOf(name));
	}
}
