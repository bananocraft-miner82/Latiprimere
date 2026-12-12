using Latiprimere.Documents.Designer.Canvas;
using Latiprimere.Documents.Designer.Editing;
using Latiprimere.Documents.Designer.Tests.Builders;
using Latiprimere.Documents.Elements;
using Xunit;

namespace Latiprimere.Documents.Designer.Tests.Canvas;

/// <summary>
/// The document the canvas draws (ADR 0081, D6): placeholders shown as themselves, an image from the model as a
/// stand-in picture, a barcode from the model with data it can encode, every element once, and each element's path.
/// </summary>
public sealed class DesignViewTests
{
	[Fact]
	public void GivenATemplateWhenBuiltThenPlaceholdersAreShownAsThemselvesAndRowsOnce()
	{
		// Arrange
		DesignDocument design = SampleDocuments.Containers();

		// Act
		(Document document, IReadOnlyDictionary<DocumentElement, ElementPath> paths) = DesignView.Build(design);

		// Assert
		ColumnElement content = (ColumnElement)document.Content;
		TextElement hello = (TextElement)content.Children[0];
		Assert.Equal(["Hello ", "{{Name}}"], hello.Runs.Cast<PlainTextRun>().Select(run => run.Text));
		TableElement table = (TableElement)content.Children[3];
		Assert.Null(table.Rows[0].Repeat);
		Assert.Equal("{{Description}}", ((PlainTextRun)((TextElement)table.Rows[0].Cells[0].Content).Runs[0]).Text);
		Assert.Equal(new ElementPath(DesignPart.Content, [3, 2]), paths[table.Rows[0].Cells[0].Content]);
		Assert.Equal(ElementPath.Root(DesignPart.Header), paths[document.Header!]);
		Assert.Equal(14, paths.Count);
	}

	[Fact]
	public void GivenOneElementInTwoPlacesWhenBuiltThenEachPlaceHasItsOwnObjectAndPath()
	{
		// Arrange
		TextElement shared = SampleDocuments.Text("Twice");
		DesignDocument design = SampleDocuments.Containers() with { Content = new ColumnElement { Children = [shared, shared] } };

		// Act
		(Document document, IReadOnlyDictionary<DocumentElement, ElementPath> paths) = DesignView.Build(design);

		// Assert
		ColumnElement content = (ColumnElement)document.Content;
		Assert.NotSame(content.Children[0], content.Children[1]);
		Assert.Equal(new ElementPath(DesignPart.Content, [1]), paths[content.Children[1]]);
	}

	[Fact]
	public void GivenElementsShownOnlyForSomeDataWhenBuiltThenEachIsShown()
	{
		// Arrange
		DesignDocument design = SampleDocuments.Containers() with
		{
			Content = new ColumnElement { Children = [SampleDocuments.Text("A") with { When = "IsPaid" }, SampleDocuments.Text("B") with { Repeat = "Lines", Unless = "IsPaid" }] },
		};

		// Act
		(Document document, _) = DesignView.Build(design);

		// Assert
		Assert.All(((ColumnElement)document.Content).Children, child => Assert.True(child.When is null && child.Unless is null && child.Repeat is null));
	}

	[Fact]
	public void GivenBarcodesFromTheModelWhenBuiltThenEachHasDataItsKindCanEncode()
	{
		// Arrange
		DesignDocument design = SampleDocuments.Containers() with
		{
			Content = new ColumnElement
			{
				Children =
				[
					new BarcodeElement { Kind = BarcodeKind.Ean13, DataPlaceholder = Placeholder.For("Code") },
					new BarcodeElement { Kind = BarcodeKind.Ean13, DataPlaceholder = Placeholder.For("Code", null, "400638133393") },
					new BarcodeElement { Kind = BarcodeKind.QrCode, DataPlaceholder = Placeholder.For("Link") },
				],
			},
		};

		// Act
		(Document document, _) = DesignView.Build(design);

		// Assert
		IReadOnlyList<DocumentElement> barcodes = ((ColumnElement)document.Content).Children;
		Assert.Equal(["590123412345", "400638133393", "{{Link}}"], barcodes.Cast<BarcodeElement>().Select(barcode => barcode.Data));
		Assert.All(barcodes.Cast<BarcodeElement>(), barcode => Assert.Null(barcode.DataPlaceholder));
		Assert.Equal(1, document.CountPages());
	}

	[Fact]
	public void GivenAnImageFromTheModelWhenBuiltThenAStandInIsShown()
	{
		// Arrange
		DesignDocument design = SampleDocuments.Containers() with
		{
			Content = new SizeElement { Width = Length.FromMillimeters(40), Content = new ImageElement { ImagePlaceholder = Placeholder.For("Logo") } },
		};

		// Act
		(Document document, _) = DesignView.Build(design);

		// Assert
		ImageElement image = (ImageElement)((SizeElement)document.Content).Content;
		Assert.Null(image.ImagePlaceholder);
		Assert.Equal(160, image.Image!.PixelWidth);
		Assert.Equal(1, document.CountPages());
	}
}
