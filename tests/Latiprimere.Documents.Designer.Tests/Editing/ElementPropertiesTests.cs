using System.Globalization;
using Latiprimere.Documents.Designer.Editing;
using Latiprimere.Documents.Designer.Resources;
using Latiprimere.Documents.Designer.Tests.Builders;
using Latiprimere.Documents.Elements;
using Xunit;

namespace Latiprimere.Documents.Designer.Tests.Editing;

/// <summary>
/// The properties panel's properties (ADR 0081, D7 and D8): an element's own, its place in its parent, the data it's
/// repeated over or shown for, a table row's, and the document's.
/// </summary>
public sealed class ElementPropertiesTests : IDisposable
{
	private readonly CultureInfo culture = CultureInfo.CurrentCulture;

	public ElementPropertiesTests()
	{
		CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
	}

	public void Dispose()
	{
		CultureInfo.CurrentCulture = this.culture;
	}

	[Fact]
	public void GivenTextWhenItsTextIsChangedThenItsRunsAreReadFromItKeepingTheirStyle()
	{
		// Arrange
		DesignDocument document = SampleDocuments.Containers();
		ElementPath path = new ElementPath(DesignPart.Content, [0]);
		TextDesignProperty text = ElementPropertiesTests.Find<TextDesignProperty>(document, path, DesignerStrings.PropertyText);

		// Act
		DesignDocument changed = text.Write(document, "Goodbye {{Name}}");

		// Assert
		Assert.Equal("Hello {{Name}}", text.Read(document));
		Assert.Equal("Goodbye {{Name}}", text.Read(changed));
		Assert.Equal("friend", ((PlaceholderRun)((TextElement)changed.Get(path)).Runs[1]).Placeholder.Default);
		Assert.True(text.IsMultiline);
	}

	[Fact]
	public void GivenTextWhenMadeBoldThenEveryRunIsBoldInTheDocumentsDefaultStyle()
	{
		// Arrange
		DesignDocument document = SampleDocuments.Containers() with { DefaultTextStyle = TextStyle.Default.WithSize(14) };
		ElementPath path = new ElementPath(DesignPart.Content, [0]);
		BooleanDesignProperty bold = ElementPropertiesTests.Find<BooleanDesignProperty>(document, path, DesignerStrings.PropertyBold);

		// Act
		DesignDocument changed = bold.Write(document, true);

		// Assert
		Assert.All(((TextElement)changed.Get(path)).Runs, run => Assert.True(run.Style!.IsBold));
		Assert.All(((TextElement)changed.Get(path)).Runs, run => Assert.Equal(14, run.Style!.Size));
		Assert.True(bold.Read(changed));
	}

	[Fact]
	public void GivenTextStyledRunByRunWhenItsPropertiesAreListedThenItsTextIsShownButNotEditable()
	{
		// Arrange
		DesignDocument document = SampleDocuments.Containers() with
		{
			Header = new TextElement { Runs = [new PlainTextRun { Text = "Page " }, new PageNumberRun { Format = "{0:000}" }] },
		};

		// Act
		TextDesignProperty text = ElementPropertiesTests.Find<TextDesignProperty>(document, ElementPath.Root(DesignPart.Header), DesignerStrings.PropertyText);

		// Assert
		Assert.True(text.IsReadOnly);
		Assert.Equal("Page " + DesignerStrings.PageNumberRun, text.Read(document));
	}

	[Fact]
	public void GivenABarcodeWhenItsDataIsOnePlaceholderThenTheDataComesFromTheModel()
	{
		// Arrange
		DesignDocument document = SampleDocuments.Containers();
		ElementPath path = new ElementPath(DesignPart.Content, [1, 1, 0]);
		TextDesignProperty data = ElementPropertiesTests.Find<TextDesignProperty>(document, path, DesignerStrings.PropertyData);
		ChoiceDesignProperty kind = ElementPropertiesTests.Find<ChoiceDesignProperty>(document, path, DesignerStrings.PropertyBarcodeKind);

		// Act
		DesignDocument changed = kind.Write(data.Write(document, "{{Number}}"), kind.Choices.ToList().IndexOf("QR code"));

		// Assert
		BarcodeElement barcode = (BarcodeElement)changed.Get(path);
		Assert.Equal("Number", barcode.DataPlaceholder!.Path);
		Assert.Equal(BarcodeKind.QrCode, barcode.Kind);
		Assert.Equal("{{Number}}", data.Read(changed));
	}

	[Fact]
	public void GivenAnItemInARowAndOnePlacedAbsolutelyWhenTheirPlacementIsChangedThenTheirParentsChange()
	{
		// Arrange
		DesignDocument document = SampleDocuments.Containers();
		ElementPath rowItem = new ElementPath(DesignPart.Content, [1, 1]);
		ElementPath placed = new ElementPath(DesignPart.Content, [2, 0]);
		IReadOnlyList<DesignProperty> properties = ElementProperties.For(document, rowItem);
		ChoiceDesignProperty slot = properties.OfType<ChoiceDesignProperty>().Single(property => property.Name == DesignerStrings.PropertySlotWidth);
		TextDesignProperty width = properties.OfType<TextDesignProperty>().Single(property => property.Group == DesignerStrings.GroupPlacement && property.Name == DesignerStrings.PropertyWidth);
		TextDesignProperty x = ElementPropertiesTests.Find<TextDesignProperty>(document, placed, DesignerStrings.PropertyX);

		// Act: a share, then 2 of them
		DesignDocument shared = slot.Write(document, 0);
		TextDesignProperty share = ElementProperties.For(shared, rowItem).OfType<TextDesignProperty>().Single(property => property.Name == DesignerStrings.PropertyShare);
		DesignDocument changed = x.Write(share.Write(shared, "2"), "7.5");

		// Assert: fixed at 40 mm, then a share of 2
		Assert.Equal(2, slot.Read(document));
		Assert.Equal("40", width.Read(document));
		Assert.Equal(ItemWidth.Relative(2), ((PanelElement)changed.Get(rowItem.Parent())).Items[1].Width);
		Assert.Equal(7.5, ((PanelElement)changed.Get(placed.Parent())).Items[0].X!.Value.Millimeters, 6);
		Assert.Same(document.Get(placed), changed.Get(placed));
	}

	[Fact]
	public void GivenATableRowWhenItsRepeatIsClearedThenTheRowIsShownOnce()
	{
		// Arrange
		DesignDocument document = SampleDocuments.Containers();
		ElementPath table = new ElementPath(DesignPart.Content, [3]);
		TextDesignProperty repeat = TableRowProperties.For(table, TableSection.Body, 0).OfType<TextDesignProperty>().First(property => property.Name == DesignerStrings.PropertyRepeat);

		// Act
		DesignDocument changed = repeat.Write(document, string.Empty);

		// Assert
		Assert.Equal("Lines", repeat.Read(document));
		Assert.Null(((TableElement)changed.Get(table)).Rows[0].Repeat);
	}

	[Fact]
	public void GivenAnyElementWhenShownWhenIsSetThenItHasTheCondition()
	{
		// Arrange
		DesignDocument document = SampleDocuments.Containers();
		ElementPath path = new ElementPath(DesignPart.Content, [2]);
		TextDesignProperty when = ElementPropertiesTests.Find<TextDesignProperty>(document, path, DesignerStrings.PropertyWhen);

		// Act
		DesignDocument changed = when.Write(document, " HasDiscount ");

		// Assert
		Assert.Equal("HasDiscount", changed.Get(path).When);
	}

	[Fact]
	public void GivenTheDocumentWhenThePaperAndMarginsAreChangedThenThePageChangesAndTheModelIsShownOnly()
	{
		// Arrange
		DesignDocument document = SampleDocuments.Containers();
		IReadOnlyList<DesignProperty> properties = DocumentProperties.For(document);
		ChoiceDesignProperty paper = properties.OfType<ChoiceDesignProperty>().First(property => property.Name == DesignerStrings.PropertyPaper);
		TextDesignProperty margins = properties.OfType<TextDesignProperty>().First(property => property.Name == DesignerStrings.PropertyMargins);
		TextDesignProperty model = properties.OfType<TextDesignProperty>().First(property => property.Name == DesignerStrings.PropertyModel);

		// Act
		DesignDocument changed = margins.Write(paper.Write(document, paper.Choices.ToList().IndexOf(MediaSize.A6.DisplayName)), "5 8");

		// Assert
		Assert.Equal(MediaSize.A6.Name, changed.Page.Size.Name);
		Assert.Equal(Edges.Symmetric(Length.FromMillimeters(5), Length.FromMillimeters(8)), changed.Page.Margins);
		Assert.True(model.IsReadOnly);
		Assert.Equal("Order", model.Read(document));
	}

	[Fact]
	public void GivenEveryKindOfElementWhenItsPropertiesAreListedThenEachReadsItsValue()
	{
		// Arrange
		DesignDocument document = SampleDocuments.Containers();
		List<ElementPath> paths = ElementPropertiesTests.AllPaths(document).ToList();

		// Act and assert: every property reads without throwing
		foreach (ElementPath path in paths)
		{
			foreach (DesignProperty property in ElementProperties.For(document, path))
			{
				object value = property switch
				{
					TextDesignProperty text       => text.Read(document),
					BooleanDesignProperty boolean => boolean.Read(document),
					ChoiceDesignProperty choice   => choice.Read(document),
					FontDesignProperty font       => font.Family(document),
					_                             => throw new InvalidOperationException()
				};

				Assert.NotNull(value);
			}
		}

		Assert.Equal(14, paths.Count);
	}

	[Fact]
	public void GivenAnElementInDecorationsWhenItsPropertiesAreShownThenTheSizeAroundItAndItsRowWidthCanBeTyped()
	{
		// Arrange: the row's barcode, in padding, put in a size 30 mm wide, which goes outside the padding, in its slot
		DesignDocument document = SampleDocuments.Containers();
		ElementPath barcode = new ElementPath(DesignPart.Content, [1, 1, 0]);
		document = EditCommands.SizeAround(document, barcode, Length.FromMillimeters(30), null).Document;
		ElementPath size = new ElementPath(DesignPart.Content, [1, 1]);
		barcode = size.Child(0).Child(0);
		Assert.IsType<PaddingElement>(document.Get(size.Child(0)));
		IReadOnlyList<DesignProperty> properties = ElementProperties.For(document, barcode);
		TextDesignProperty width = properties.OfType<TextDesignProperty>().Single(property => property.Group == DesignerStrings.GroupLayout && property.Name == DesignerStrings.PropertyWidth);
		TextDesignProperty item = properties.OfType<TextDesignProperty>().Single(property => property.Group == DesignerStrings.GroupPlacement && property.Name == DesignerStrings.PropertyWidth);

		// Act
		DesignDocument wider = width.Write(document, "35");
		DesignDocument cleared = width.Write(document, string.Empty);

		// Assert
		Assert.Equal("30", width.Read(document));
		Assert.Equal(35, ((SizeElement)wider.Get(size)).Width!.Value.Millimeters, 6);
		Assert.IsType<PaddingElement>(cleared.Get(size));
		Assert.Equal("40", item.Read(document));
		TextDesignProperty unsized = ElementProperties.For(document, new ElementPath(DesignPart.Content, [0])).OfType<TextDesignProperty>()
			.Single(property => property.Group == DesignerStrings.GroupLayout && property.Name == DesignerStrings.PropertyWidth);
		Assert.Equal(string.Empty, unsized.Read(document));
	}

	private static T Find<T>(DesignDocument document, ElementPath path, string name)
		where T : DesignProperty
	{
		return ElementProperties.For(document, path).OfType<T>().Single(property => property.Name == name);
	}

	private static IEnumerable<ElementPath> AllPaths(DesignDocument document)
	{
		foreach (DesignPart part in new[] { DesignPart.Header, DesignPart.Content, DesignPart.Footer })
		{
			if (document.Root(part) is DocumentElement root)
			{
				foreach (ElementPath path in ElementPropertiesTests.Below(root, ElementPath.Root(part)))
				{
					yield return path;
				}
			}
		}
	}

	private static IEnumerable<ElementPath> Below(DocumentElement element, ElementPath path)
	{
		yield return path;

		IReadOnlyList<DocumentElement> children = ElementTree.Children(element);

		for (int i = 0; i < children.Count; i++)
		{
			foreach (ElementPath below in ElementPropertiesTests.Below(children[i], path.Child(i)))
			{
				yield return below;
			}
		}
	}
}
