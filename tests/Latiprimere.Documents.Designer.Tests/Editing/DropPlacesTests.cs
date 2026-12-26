using Latiprimere.Documents.Designer.Editing;
using Latiprimere.Documents.Designer.Resources;
using Latiprimere.Documents.Designer.Tests.Builders;
using Xunit;

namespace Latiprimere.Documents.Designer.Tests.Editing;

/// <summary>
/// Every place an element can be put, in the document's order, and the words for each (ADR 0081, D7 as amended on
/// 2026-12-18, and D12), as the keyboard's placing steps through them.
/// </summary>
/// <remarks>
/// The sample's content is a column of: 0 text; 1 a row of text and a padded barcode; 2 placed items; 3 a table. Its
/// header is one text, which takes nothing.
/// </remarks>
public sealed class DropPlacesTests
{
	/// <summary>The content's column.</summary>
	private static readonly ElementPath Content = ElementPath.Root(DesignPart.Content);

	[Fact]
	public void GivenANewElementWhenThePlacesAreListedThenTheyReadInTheDocumentsOrder()
	{
		// Act
		IReadOnlyList<(ElementPath Into, int Index)> places = DropPlaces.All(SampleDocuments.Containers(), []);

		// Assert: the row's places come between the column's on either side of it, and the placed items' last
		ElementPath row = DropPlacesTests.Content.Child(1);
		ElementPath items = DropPlacesTests.Content.Child(2);
		ElementPath table = DropPlacesTests.Content.Child(3);
		Assert.Equal(
			[
				(DropPlacesTests.Content, 0), (DropPlacesTests.Content, 1), (row, 0), (row, 1), (row, 2),
				(DropPlacesTests.Content, 2), (items, 1), (DropPlacesTests.Content, 3),
				(table, 0), (table, 1), (table, 2), (table, 3), (DropPlacesTests.Content, 4),
			],
			places);
	}

	[Fact]
	public void GivenAnElementMovedWhenThePlacesAreListedThenItsOwnAndThoseInsideItAreLeftOut()
	{
		// Arrange
		DesignDocument design = SampleDocuments.Containers();
		ElementPath row = DropPlacesTests.Content.Child(1);

		// Act
		IReadOnlyList<(ElementPath Into, int Index)> places = DropPlaces.All(design, [row]);
		int start = DropPlaces.Start(design, places, row, moving: true);

		// Assert
		ElementPath items = DropPlacesTests.Content.Child(2);
		ElementPath table = DropPlacesTests.Content.Child(3);
		Assert.Equal([(DropPlacesTests.Content, 0), (items, 1), (DropPlacesTests.Content, 3), (table, 0), (table, 1), (table, 2), (table, 3), (DropPlacesTests.Content, 4)], places);
		Assert.Equal(1, start);
	}

	[Fact]
	public void GivenAChosenElementWhenANewOneIsPlacedThenItStartsWhereInsertingWouldPutIt()
	{
		// Arrange
		DesignDocument design = SampleDocuments.Containers();
		IReadOnlyList<(ElementPath Into, int Index)> places = DropPlaces.All(design, []);

		// Act
		int afterText = DropPlaces.Start(design, places, DropPlacesTests.Content.Child(0), moving: false);
		int intoRow = DropPlaces.Start(design, places, DropPlacesTests.Content.Child(1), moving: false);
		int nothingChosen = DropPlaces.Start(design, places, null, moving: false);

		// Assert
		Assert.Equal((DropPlacesTests.Content, 1), places[afterText]);
		Assert.Equal((DropPlacesTests.Content.Child(1), 2), places[intoRow]);
		Assert.Equal(0, nothingChosen);
	}

	[Fact]
	public void GivenPlacesWhenDescribedThenTheWordsSayWhatTheyAreBesideAndIn()
	{
		// Arrange
		DesignDocument design = SampleDocuments.Containers();
		string column = DesignerStrings.DropPartContent;
		string row = DesignerStrings.FormatDropIn(DesignerStrings.DropPanelHorizontal, DesignerStrings.DropPartContent);
		string items = DesignerStrings.FormatDropIn(DesignerStrings.DropPanelAbsolute, DesignerStrings.DropPartContent);

		// Act and assert
		Assert.Equal(DesignerStrings.FormatDropBefore(DesignerStrings.FormatDropLabel(DesignerStrings.ElementText, "Left"), row), DropPlaces.Describe(design, DropPlacesTests.Content.Child(1), 0));
		Assert.Equal(DesignerStrings.FormatDropAfter(DesignerStrings.ElementTable, column), DropPlaces.Describe(design, DropPlacesTests.Content, 4));
		Assert.Equal(string.Format(System.Globalization.CultureInfo.CurrentCulture, DesignerStrings.DropAtTopLeft, items), DropPlaces.Describe(design, DropPlacesTests.Content.Child(2), 1));
		Assert.Equal(DesignerStrings.FormatDropWrapAfter(DesignerStrings.FormatDropLabel(DesignerStrings.ElementText, "Header")), DropPlaces.DescribeWrap(design, ElementPath.Root(DesignPart.Header), after: true));
	}
}
