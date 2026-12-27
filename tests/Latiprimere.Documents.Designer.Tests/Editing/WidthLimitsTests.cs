using Latiprimere.Documents.Designer.Canvas;
using Latiprimere.Documents.Designer.Editing;
using Latiprimere.Documents.Designer.Tests.Builders;
using Latiprimere.Documents.Elements;
using Xunit;

namespace Latiprimere.Documents.Designer.Tests.Editing;

/// <summary>
/// The least widths elements need, so edges and handles on the canvas stop where the layout would run out of room
/// (ADR 0081, D7 as amended on 2026-12-19).
/// </summary>
public sealed class WidthLimitsTests
{
	/// <summary>The content's column.</summary>
	private static readonly ElementPath Content = ElementPath.Root(DesignPart.Content);

	[Fact]
	public void GivenElementsWhenAskedThenTheirLeastWidthIsWhatsFixedInThem()
	{
		// Arrange
		TextElement text = SampleDocuments.Text("A");
		SizeElement sized = new SizeElement { Width = Length.FromMillimeters(40), Content = text };
		PaddingElement padded = new PaddingElement { Padding = new Edges(Length.FromMillimeters(5), Length.Zero, Length.FromMillimeters(5), Length.Zero), Content = sized };
		PanelElement row = new PanelElement
		{
			Mode = PanelMode.StackHorizontally,
			Spacing = Length.FromMillimeters(2),
			Items = [new PanelItem { Width = ItemWidth.Fixed(Length.FromMillimeters(30)), Content = text }, new PanelItem { Content = padded }],
		};

		// Act
		double none = WidthLimits.Of(text);
		double size = WidthLimits.Of(sized);
		double padding = WidthLimits.Of(padded);
		double whole = WidthLimits.Of(row);
		double[] items = WidthLimits.OfItems(row);

		// Assert
		Assert.Equal(0, none);
		Assert.Equal(40, Length.FromPoints(size).Millimeters, 6);
		Assert.Equal(50, Length.FromPoints(padding).Millimeters, 6);
		Assert.Equal(30 + 2 + 50, Length.FromPoints(whole).Millimeters, 6);
		Assert.Equal(1, Length.FromPoints(items[0]).Millimeters, 6);
		Assert.Equal(50, Length.FromPoints(items[1]).Millimeters, 6);
	}

	[Fact]
	public void GivenARowWithAnImageLeftWhenItsEdgeIsDraggedTooFarThenItStopsAtTheImageAndStillLaysOut()
	{
		// Arrange: a row of a text and an image, sharing its width
		DesignDocument document = WidthLimitsTests.RowWithImage();
		ElementPath row = WidthLimitsTests.Content.Child(0);
		double[] widths = [250, 250];

		// Act
		EditResult dragged = EditCommands.MoveItemEdge(document, row, widths, 0, 240);
		EditResult back = EditCommands.MoveItemEdge(document, row, widths, 0, -300);

		// Assert: the image's item is as wide as its 40 mm, and no narrower
		PanelElement after = (PanelElement)dragged.Document.Get(row);
		double share = after.Items[1].Width!.Value.Share / (after.Items[0].Width!.Value.Share + after.Items[1].Width!.Value.Share);
		Assert.InRange(share * 500, Length.FromMillimeters(40).Points, Length.FromMillimeters(40).Points + 1);
		Assert.Null(CanvasLayout.WhyNot(dragged.Document));
		Assert.True(((PanelElement)back.Document.Get(row)).Items[0].Width!.Value.Share > 0);
	}

	[Fact]
	public void GivenAnEdgeDraggedOnTheCanvasWhenPastItsRangeThenTheLineStopsThere()
	{
		// Arrange
		CanvasDrag drag = new CanvasDrag(CanvasDragKind.Column, new Avalonia.Point(100, 10), new Avalonia.Rect(0, 0, 300, 20), 1)
		{
			EdgeX = 100,
			EdgeRange = (-10, 20),
			Now = new Avalonia.Point(400, 10),
		};
		CanvasDrag sizing = new CanvasDrag(CanvasDragKind.Right, new Avalonia.Point(100, 10), new Avalonia.Rect(0, 0, 100, 20), 1)
		{
			WidthRange = (50, 150),
			Now = new Avalonia.Point(400, 10),
		};

		// Act
		Avalonia.Rect? line = drag.Ghost(new Avalonia.Rect(0, 0, 1000, 1000));
		(double? width, double? height)? size = sizing.Size();

		// Assert
		Assert.Equal(120, line!.Value.X);
		Assert.Equal((150.0, (double?)null), size);
	}

	/// <summary>
	/// Makes a document whose content starts with a row of a text and an image the toolbox made, 40 mm wide, sharing
	/// the row's width equally.
	/// </summary>
	/// <returns>The document.</returns>
	internal static DesignDocument RowWithImage()
	{
		// Built as it was before VD-8 step 1, when the image took a share of 1 and the items deleted took theirs
		// away; now an image 40 mm wide arrives fitting its content, and a deleted item's share goes to its neighbour
		PanelElement two = new PanelElement
		{
			Mode = PanelMode.StackHorizontally,
			Items =
			[
				new PanelItem { Content = SampleDocuments.Text("A") },
				new PanelItem { Content = NewElements.Make(NewElementKind.Image) },
			],
		};

		return EditCommands.InsertInto(SampleDocuments.Containers(), WidthLimitsTests.Content, 0, two).Document;
	}
}
