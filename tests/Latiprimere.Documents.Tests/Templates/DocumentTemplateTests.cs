using System.Globalization;
using System.Text.Json;
using Latiprimere.Documents.Elements;
using Latiprimere.Documents.Templates;
using Xunit;

namespace Latiprimere.Documents.Tests.Templates;

/// <summary>
/// Templates filled from models (ADR 0079, T1, T3 and T4): a document built from a template is, byte for byte, the
/// document built in code with the same values; repetition, conditions, <c>$index</c> and <c>$root</c>; typed models
/// checked when the template is made, every problem listed; untyped JSON and dictionaries checked as they are used.
/// </summary>
public sealed class DocumentTemplateTests
{
	private static readonly TextStyle Bold = TextStyle.Default.Bold();

	private static readonly PageSettings Page = PageSettings.For(MediaSize.A5).WithMargins(Length.FromMillimeters(10));

	[Fact]
	public void GivenATypedTemplateWhenBuiltFromAnOrderThenTheDocumentIsTheOneBuiltInCode()
	{
		// Arrange
		DocumentTemplate<TestOrder> template = DocumentTemplate.Create(TestModels.Order, DocumentTemplateTests.Page, DocumentTemplateTests.DescribeSlip);

		// Act
		Document built = template.Build(TestModels.MakeOrder());

		// Assert
		Assert.Equal(DocumentTemplateTests.ExpectedSlip(isPaid: false, note: "Leave at the door").ToPdf(), built.ToPdf());
	}

	[Fact]
	public void GivenAPaidOrderWithoutANoteWhenBuiltThenTheConditionalParagraphsAreLeftOut()
	{
		// Arrange
		DocumentTemplate<TestOrder> template = DocumentTemplate.Create(TestModels.Order, DocumentTemplateTests.Page, DocumentTemplateTests.DescribeSlip);

		// Act
		Document built = template.Build(TestModels.MakeOrder(isPaid: true, note: null));

		// Assert
		Assert.Equal(DocumentTemplateTests.ExpectedSlip(isPaid: true, note: null).ToPdf(), built.ToPdf());
	}

	[Fact]
	public void GivenAnUntypedTemplateWhenBuiltFromJsonThenTheDocumentIsTheOneBuiltInCode()
	{
		// Arrange
		DocumentTemplate template = DocumentTemplate.Create(DocumentTemplateTests.Page, DocumentTemplateTests.DescribeSlip);
		string json = $$"""
			{
				"Number": "SO-4711", "Customer": "Ada Lovelace", "Date": "2026-12-10", "Total": 31.5, "IsPaid": false,
				"Note": "Leave at the door", "Logo": "{{Convert.ToBase64String(TestModels.Logo)}}",
				"Lines": [ { "Product": "Widget", "Quantity": 2, "Price": 10.25 }, { "Product": "Gadget", "Quantity": 1, "Price": 11 } ]
			}
			""";
		using JsonDocument data = JsonDocument.Parse(json);

		// Act
		Document built = template.Build(DocumentModel.FromJson(data.RootElement));

		// Assert
		Assert.Equal(DocumentTemplateTests.ExpectedSlip(isPaid: false, note: "Leave at the door").ToPdf(), built.ToPdf());
	}

	[Theory]
	[InlineData("42", "D6", "000042")]
	[InlineData("42", "X", "2A")]
	[InlineData("-7", "D3", "-007")]
	[InlineData("42", "N0", "42")]
	[InlineData("42.50", "0.00", "42.50")]
	[InlineData("12345678901234567", "D", "12345678901234567")]
	public void GivenAWholeNumberInJsonWhenFormattedThenItIsAsTheSameNumberFromADictionary(string number, string format, string expected)
	{
		// Arrange
		DocumentTemplate template = DocumentTemplate.Create(DocumentTemplateTests.Page, document => document.Content(content => content.Text(Placeholder.For("Number", format))));
		using JsonDocument data = JsonDocument.Parse("{ \"Number\": " + number + " }");

		// Act
		TextElement text = Assert.Single(DocumentTemplateTests.Find<TextElement>(template.Build(DocumentModel.FromJson(data.RootElement)).Content));

		// Assert
		Assert.Equal(expected, Assert.IsType<PlainTextRun>(Assert.Single(text.Runs)).Text);
	}

	[Fact]
	public void GivenANumberWithAFractionInJsonWhenGivenAnIntegerFormatThenTheFormatIsRefused()
	{
		// Arrange
		DocumentTemplate template = DocumentTemplate.Create(DocumentTemplateTests.Page, document => document.Content(content => content.Text(Placeholder.For("Number", "D6"))));
		using JsonDocument data = JsonDocument.Parse("""{ "Number": 4.5 }""");

		// Act
		DocumentTemplateException exception = Assert.Throws<DocumentTemplateException>(() => template.Build(DocumentModel.FromJson(data.RootElement)));

		// Assert
		Assert.Contains("D6", exception.Message, StringComparison.Ordinal);
	}

	[Fact]
	public void GivenAnUntypedTemplateWhenBuiltFromADictionaryThenTheDocumentIsTheOneBuiltInCode()
	{
		// Arrange
		DocumentTemplate template = DocumentTemplate.Create(DocumentTemplateTests.Page, DocumentTemplateTests.DescribeSlip);
		Dictionary<string, object?> data = new Dictionary<string, object?>
		{
			["Number"] = "SO-4711",
			["Customer"] = "Ada Lovelace",
			["Date"] = new DateTime(2026, 12, 10),
			["Total"] = 31.5m,
			["IsPaid"] = true,
			["Note"] = null,
			["Logo"] = TestModels.Logo,
			["Lines"] = new[]
			{
				new Dictionary<string, object?> { ["Product"] = "Widget", ["Quantity"] = 2, ["Price"] = 10.25m },
				new Dictionary<string, object?> { ["Product"] = "Gadget", ["Quantity"] = 1, ["Price"] = 11m },
			},
		};

		// Act
		Document built = template.Build(DocumentModel.FromDictionary(data));

		// Assert
		Assert.Equal(DocumentTemplateTests.ExpectedSlip(isPaid: true, note: null).ToPdf(), built.ToPdf());
	}

	[Fact]
	public void GivenUntypedDataWithoutAPathWhenBuiltThenTheExceptionNamesThePathAndWhereItIsUsed()
	{
		// Arrange
		DocumentTemplate template = DocumentTemplate.Create(DocumentTemplateTests.Page, document => document.Content(content => content.Text(Placeholder.For("Customer"))));
		using JsonDocument data = JsonDocument.Parse("""{ "Number": "SO-4711" }""");

		// Act
		DocumentTemplateException exception = Assert.Throws<DocumentTemplateException>(() => template.Build(DocumentModel.FromJson(data.RootElement)));

		// Assert
		DocumentTemplateProblem problem = Assert.Single(exception.Problems);
		Assert.Equal("Customer", problem.Path);
		Assert.StartsWith("content", problem.Location, StringComparison.Ordinal);
	}

	[Fact]
	public void GivenATypedTemplateWithWrongPathsWhenMadeThenEveryProblemIsListed()
	{
		// Arrange
		Action<DocumentBuilder> describe = document => document.Content(content =>
		{
			content.Text(Placeholder.For("Nmber"));
			content.Repeat("Customer").Text("A line");
			content.Image(Placeholder.For("Number"));
			content.Text(Placeholder.For("Lines"));
			content.Text(Placeholder.For("Customer.Name"));
			content.Text(Placeholder.For("$index"));
		});

		// Act
		DocumentTemplateException exception = Assert.Throws<DocumentTemplateException>(() => DocumentTemplate.Create(TestModels.Order, DocumentTemplateTests.Page, describe));

		// Assert
		Assert.Equal(["Nmber", "Customer", "Number", "Lines", "Customer.Name", "$index"], exception.Problems.Select(problem => problem.Path));
		Assert.All(exception.Problems, problem => Assert.Contains(problem.ToString(), exception.Message, StringComparison.Ordinal));
	}

	[Fact]
	public void GivenATemplateWhenItsPathsAreListedThenEachIsListedOnceInTheOrderFirstUsed()
	{
		// Act
		DocumentTemplate template = DocumentTemplate.Create(DocumentTemplateTests.Page, DocumentTemplateTests.DescribeSlip);

		// Assert
		Assert.Equal(["Logo", "Number", "Date", "Lines", "Product", "Quantity", "Price", "$index", "$root.Customer", "Note", "IsPaid", "Total"], template.Paths);
	}

	[Fact]
	public void GivenAPlaceholderInADocumentWhenMadeThenItIsRefused()
	{
		// Act
		ArgumentException exception = Assert.Throws<ArgumentException>(() => Document.Create(DocumentTemplateTests.Page, document => document.Content(content => content.Text(Placeholder.For("Number")))));

		// Assert
		Assert.Contains("DocumentTemplate", exception.Message, StringComparison.Ordinal);
	}

	[Fact]
	public void GivenARepeatInADocumentWhenMadeThenItIsRefused()
	{
		// Act
		Action create = () => Document.Create(DocumentTemplateTests.Page, document => document.Content(content => content.Repeat("Lines").Text("A line")));

		// Assert
		Assert.Throws<ArgumentException>(create);
	}

	[Theory]
	[InlineData("")]
	[InlineData("Lines.")]
	[InlineData("1st")]
	[InlineData("Lines[0]")]
	[InlineData("$root")]
	[InlineData("$index.Name")]
	public void GivenTextThatIsNotAPathWhenAPlaceholderIsMadeThenItIsRefused(string path)
	{
		// Act
		Action make = () => Placeholder.For(path);

		// Assert
		Assert.Throws<ArgumentException>(make);
	}

	[Theory]
	[InlineData("0.00}")]
	[InlineData("}")]
	[InlineData("{0}")]
	public void GivenAFormatEndingInABraceWhenAPlaceholderIsMadeThenItIsRefused(string format)
	{
		// Act — {{Total:0.00}}} would read back as the format 0.00 and the text }
		Action make = () => Placeholder.For("Total", format);

		// Assert
		Assert.Throws<ArgumentException>(make);
	}

	[Theory]
	[InlineData("F100", false)]
	[InlineData("D999999999", false)]
	[InlineData("N0000000100", false)]
	[InlineData("F99", true)]
	[InlineData("D0010", true)]
	[InlineData("#,##0.00", true)]
	[InlineData("yyyy-MM-dd", true)]
	public void GivenAFormatWhenAPlaceholderIsMadeThenAPrecisionOfMoreThanTwoDigitsIsRefused(string format, bool allowed)
	{
		// Act
		Exception? exception = Record.Exception(() => Placeholder.For("Total", format));

		// Assert
		if (allowed)
		{
			Assert.Null(exception);
		}
		else
		{
			Assert.Contains("too many digits", Assert.IsType<ArgumentException>(exception).Message, StringComparison.Ordinal);
		}
	}

	[Theory]
	[InlineData("{0,100}")]
	[InlineData("{0,-999999}")]
	[InlineData("Page {0:D100} of {1}")]
	[InlineData("{1,5} {0:D999999999}")]
	public void GivenAPageNumberFormatAskingForHugeTextWhenTheDocumentIsMadeThenItIsRefused(string format)
	{
		// Act
		Action create = () => Document.Create(DocumentTemplateTests.Page, document => document.Footer(footer => footer.PageNumber(format)));

		// Assert
		Assert.Contains("too large", Assert.Throws<ArgumentException>(create).Message, StringComparison.Ordinal);
	}

	[Fact]
	public void GivenAPageNumberFormatLongerThanTheMostWhenTheDocumentIsMadeThenItIsRefused()
	{
		// Act
		Action create = () => Document.Create(DocumentTemplateTests.Page, document => document.Footer(footer => footer.PageNumber(new string('-', 65) + "{0}")));

		// Assert
		Assert.Contains("too large", Assert.Throws<ArgumentException>(create).Message, StringComparison.Ordinal);
	}

	[Fact]
	public void GivenAPageNumberFormatWithSmallAlignmentAndPrecisionWhenTheDocumentIsMadeThenItIsAllowed()
	{
		// Act
		Exception? exception = Record.Exception(() => Document.Create(DocumentTemplateTests.Page, document => document.Footer(footer => footer.PageNumber("Page {0,3:D2} of {{{1,-99}}}"))));

		// Assert
		Assert.Null(exception);
	}

	[Fact]
	public void GivenRepetitionsWithinRepetitionsWhenBuiltBeyondTheLimitThenItIsRefusedAndAnotherCultureKeepsTheLimit()
	{
		// Arrange — every line repeated for every line: 40 lines make 1,600 paragraphs
		DocumentTemplate<TestOrder> made = DocumentTemplate.Create(TestModels.Order, DocumentTemplateTests.Page, document => document.Content(content =>
			content.Repeat("Lines").StackVertically(column => column.Repeat("$root.Lines").Text(Placeholder.For("Product")))));
		using MemoryStream file = new MemoryStream();
		made.Save(file);
		file.Position = 0;
		DocumentTemplate<TestOrder> loaded = DocumentTemplate.Load(file, TestModels.Order, DocumentTemplateLimits.Default with { MaxBuildElements = 1_000 });
		TestOrder order = TestModels.MakeOrder() with { Lines = [.. Enumerable.Range(1, 40).Select(number => new TestOrderLine("Item " + number, 1, 1m))] };

		// Act
		Action build = () => loaded.Build(order);
		Action buildInAnotherCulture = () => loaded.WithCulture(CultureInfo.GetCultureInfo("nl-NL")).Build(order);

		// Assert
		Assert.Contains("more than 1000 elements", Assert.Throws<DocumentTemplateException>(build).Message, StringComparison.Ordinal);
		Assert.Contains("more than 1000 elements", Assert.Throws<DocumentTemplateException>(buildInAnotherCulture).Message, StringComparison.Ordinal);
		Assert.Equal(1_600, DocumentTemplateTests.Find<TextElement>(made.Build(order).Content).Count);
	}

	[Fact]
	public void GivenALogoFromTheRootOnEveryLineWhenBuiltThenOneImageIsMadeForAllOfThem()
	{
		// Arrange
		DocumentTemplate<TestOrder> template = DocumentTemplate.Create(TestModels.Order, DocumentTemplateTests.Page, document => document.Content(content =>
			content.Repeat("Lines").Image(Placeholder.For("$root.Logo"))));
		TestOrder order = TestModels.MakeOrder() with { Lines = [.. Enumerable.Range(1, 50).Select(number => new TestOrderLine("Item " + number, 1, 1m))] };

		// Act
		List<ImageElement> images = DocumentTemplateTests.Find<ImageElement>(template.Build(order).Content);

		// Assert
		Assert.Equal(50, images.Count);
		Assert.Single(images.Select(image => image.Image).Distinct(ReferenceEqualityComparer.Instance));
	}

	[Fact]
	public void GivenALogoInJsonFromTheRootOnEveryLineWhenBuiltThenOneImageIsMadeForAllOfThem()
	{
		// Arrange
		DocumentTemplate template = DocumentTemplate.Create(DocumentTemplateTests.Page, document => document.Content(content =>
			content.Repeat("Lines").Image(Placeholder.For("$root.Logo"))));
		string lines = string.Join(',', Enumerable.Repeat("{}", 20));
		using JsonDocument json = JsonDocument.Parse($$"""{ "Logo": "{{Convert.ToBase64String(TestModels.Logo)}}", "Lines": [{{lines}}] }""");

		// Act
		List<ImageElement> images = DocumentTemplateTests.Find<ImageElement>(template.Build(DocumentModel.FromJson(json.RootElement)).Content);

		// Assert
		Assert.Equal(20, images.Count);
		Assert.Single(images.Select(image => image.Image).Distinct(ReferenceEqualityComparer.Instance));
	}

	[Fact]
	public void GivenOneStreamFilledInSeveralPlacesWhenBuiltThenEachHasTheImage()
	{
		// Arrange — a stream can be read once, so it is read once and its image used for both
		using MemoryStream logo = new MemoryStream(TestModels.Logo);
		DocumentTemplate template = DocumentTemplate.Create(DocumentTemplateTests.Page, document => document.Content(content =>
		{
			content.Image(Placeholder.For("Logo"));
			content.Image(Placeholder.For("Logo"));
		}));

		// Act
		List<ImageElement> images = DocumentTemplateTests.Find<ImageElement>(template.Build(DocumentModel.FromDictionary(new Dictionary<string, object?> { ["Logo"] = logo })).Content);

		// Assert
		Assert.Equal(2, images.Count);
		Assert.Single(images.Select(image => image.Image).Distinct(ReferenceEqualityComparer.Instance));
	}

	[Fact]
	public void GivenACultureWhenBuiltThenValuesAreFormattedInIt()
	{
		// Arrange
		DocumentTemplate<TestOrder> template = DocumentTemplate.Create(TestModels.Order, DocumentTemplateTests.Page, document => document.Content(content => content.Text(Placeholder.For("Total", "N2"))));
		Document expected = Document.Create(DocumentTemplateTests.Page, document => document.Content(content => content.Text("31,50")));

		// Act
		Document built = template.WithCulture(CultureInfo.GetCultureInfo("nl-NL")).Build(TestModels.MakeOrder());

		// Assert
		Assert.Equal(expected.ToPdf(), built.ToPdf());
	}

	[Fact]
	public void GivenATemplateWhenItsModelIsNamedThenItIsSavedWithTheNameAndLoadsCheckedAgainstThatModel()
	{
		// Arrange — designed without a model, as Latiprimere Designer may open one, then named for TestOrder
		DocumentTemplate untyped = DocumentTemplate.Create(DocumentTemplateTests.Page, document => document.Content(content => content.Text(Placeholder.For("Number"))));

		// Act
		DocumentTemplate named = untyped.WithModelName("TestOrder");
		using MemoryStream file = new MemoryStream();
		named.Save(file);
		file.Position = 0;
		DocumentTemplate<TestOrder> loaded = DocumentTemplate.Load(file, TestModels.Order);

		// Assert
		Assert.Null(untyped.ModelName);
		Assert.Equal("TestOrder", named.ModelName);
		Assert.Null(named.WithModelName(null).ModelName);
		Assert.Equal("TestOrder", loaded.ModelName);
		Assert.Throws<ArgumentException>(() => untyped.WithModelName(" "));
	}

	[Fact]
	public void GivenAFormatThatDoesNotSuitAValueWhenBuiltThenTheExceptionNamesThePath()
	{
		// Arrange
		DocumentTemplate<TestOrder> template = DocumentTemplate.Create(TestModels.Order, DocumentTemplateTests.Page, document => document.Content(content => content.Text(Placeholder.For("Total", "Q9"))));

		// Act
		DocumentTemplateException exception = Assert.Throws<DocumentTemplateException>(() => template.Build(TestModels.MakeOrder()));

		// Assert
		Assert.Equal("Total", Assert.Single(exception.Problems).Path);
	}

	[Fact]
	public void GivenAMissingValueWithADefaultWhenBuiltThenTheDefaultIsPrinted()
	{
		// Arrange
		DocumentTemplate<TestOrder> template = DocumentTemplate.Create(TestModels.Order, DocumentTemplateTests.Page, document => document.Content(content => content.Text(Placeholder.For("Note", defaultValue: "No note"))));
		Document expected = Document.Create(DocumentTemplateTests.Page, document => document.Content(content => content.Text("No note")));

		// Act
		Document built = template.Build(TestModels.MakeOrder(note: null));

		// Assert
		Assert.Equal(expected.ToPdf(), built.ToPdf());
	}

	[Fact]
	public void GivenARepeatedItemOfAPanelStackedHorizontallyWhenBuiltThenEachCopyIsAnItemWithItsWidth()
	{
		// Arrange
		DocumentTemplate<TestOrder> template = DocumentTemplate.Create(TestModels.Order, DocumentTemplateTests.Page, document => document.Content(content =>
			content.StackHorizontally(row => row.Item(Length.FromMillimeters(30)).Repeat("Lines").Text(Placeholder.For("Product")))));

		// Act
		Document built = template.Build(TestModels.MakeOrder());

		// Assert
		PanelElement row = Assert.IsType<PanelElement>(Assert.Single(Assert.IsType<PanelElement>(built.Content).Items).Content);
		Assert.Equal(PanelMode.StackHorizontally, row.Mode);
		Assert.Equal(["Widget", "Gadget"], row.Items.Select(item => ((PlainTextRun)Assert.Single(((TextElement)item.Content).Runs)).Text));
		Assert.All(row.Items, item => Assert.Equal(ItemWidth.Fixed(Length.FromMillimeters(30)), item.Width));
	}

	[Fact]
	public void GivenARepeatedCardInAFlowWhenBuiltThenEachCopyFlowsAsAnItemWithItsWidth()
	{
		// Arrange
		DocumentTemplate<TestOrder> template = DocumentTemplate.Create(TestModels.Order, DocumentTemplateTests.Page, document => document.Content(content =>
			content.FlowHorizontally(flow => flow.Item(Length.FromMillimeters(30)).Repeat("Lines").Text(Placeholder.For("Product")), Length.FromMillimeters(2), Length.FromMillimeters(4))));

		// Act
		Document built = template.Build(TestModels.MakeOrder());

		// Assert
		PanelElement flow = Assert.IsType<PanelElement>(Assert.Single(Assert.IsType<PanelElement>(built.Content).Items).Content);
		Assert.Equal((PanelMode.FlowHorizontally, Length.FromMillimeters(4)), (flow.Mode, flow.LineSpacing));
		Assert.Equal(["Widget", "Gadget"], flow.Items.Select(item => ((PlainTextRun)Assert.Single(((TextElement)item.Content).Runs)).Text));
		Assert.All(flow.Items, item => Assert.Equal(ItemWidth.Fixed(Length.FromMillimeters(30)), item.Width));
	}

	[Fact]
	public void GivenARepeatedItemPlacedAbsolutelyWhenBuiltThenItsCopiesAreStackedVerticallyInTheItem()
	{
		// Arrange
		DocumentTemplate<TestOrder> template = DocumentTemplate.Create(TestModels.Order, DocumentTemplateTests.Page, document => document.Content(content =>
			content.Absolute(panel => panel.At(Length.FromMillimeters(5), Length.Zero).Repeat("Lines").Text(Placeholder.For("Product")))));

		// Act
		Document built = template.Build(TestModels.MakeOrder());

		// Assert
		PanelElement placed = Assert.IsType<PanelElement>(Assert.Single(Assert.IsType<PanelElement>(built.Content).Items).Content);
		PanelItem item = Assert.Single(placed.Items);
		PanelElement copies = Assert.IsType<PanelElement>(item.Content);
		Assert.Equal(Length.FromMillimeters(5), item.X);
		Assert.Equal(PanelMode.StackVertically, copies.Mode);
		Assert.Equal(["Widget", "Gadget"], copies.Items.Select(copy => ((PlainTextRun)Assert.Single(((TextElement)copy.Content).Runs)).Text));
	}

	/// <summary>
	/// Describes a packing slip, with placeholders, repetition and conditions.
	/// </summary>
	private static void DescribeSlip(DocumentBuilder document)
	{
		document.Information(title: "Packing slip");
		document.Content(content =>
		{
			content.Width(Length.FromMillimeters(20)).Image(Placeholder.For("Logo"));
			content.Text(text => text.Span("Order ").Value(Placeholder.For("Number"), DocumentTemplateTests.Bold));
			content.Text(Placeholder.For("Date", "yyyy-MM-dd"));
			content.Barcode(BarcodeKind.Code128, Placeholder.For("Number"), moduleWidth: Length.FromPoints(1));
			content.Table(table =>
			{
				table.Columns(columns => columns.Relative(3).Relative().Relative());
				table.Header("Product", "Quantity", "Price");
				table.RowsFor("Lines", row => row.Cells(Placeholder.For("Product"), Placeholder.For("Quantity"), Placeholder.For("Price", "0.00")));
			});
			content.Repeat("Lines").Text(text => text.Value(Placeholder.For("$index")).Span(". ").Value(Placeholder.For("Product")).Span(" for ").Value(Placeholder.For("$root.Customer")));
			content.When("Note").Text(Placeholder.For("Note"));
			content.Unless("IsPaid").Text("Unpaid", DocumentTemplateTests.Bold);
			content.Text(Placeholder.For("Total", "0.00"), alignment: TextAlignment.Right);
		});
	}

	/// <summary>
	/// Builds in code the packing slip a template builds for <see cref="TestModels.MakeOrder"/>.
	/// </summary>
	private static Document ExpectedSlip(bool isPaid, string? note)
	{
		return Document.Create(DocumentTemplateTests.Page, document =>
		{
			document.Information(title: "Packing slip");
			document.Content(content =>
			{
				content.Width(Length.FromMillimeters(20)).Image(DocumentImage.FromBytes(TestModels.Logo));
				content.Text(text => text.Span("Order ").Span("SO-4711", DocumentTemplateTests.Bold));
				content.Text("2026-12-10");
				content.Barcode(BarcodeKind.Code128, "SO-4711", moduleWidth: Length.FromPoints(1));
				content.Table(table =>
				{
					table.Columns(columns => columns.Relative(3).Relative().Relative());
					table.Header("Product", "Quantity", "Price");
					table.Row("Widget", "2", "10.25");
					table.Row("Gadget", "1", "11.00");
				});
				content.Text(text => text.Span("1").Span(". ").Span("Widget").Span(" for ").Span("Ada Lovelace"));
				content.Text(text => text.Span("2").Span(". ").Span("Gadget").Span(" for ").Span("Ada Lovelace"));

				if (note is not null)
				{
					content.Text(note);
				}

				if (!isPaid)
				{
					content.Text("Unpaid", DocumentTemplateTests.Bold);
				}

				content.Text("31.50", alignment: TextAlignment.Right);
			});
		});
	}

	/// <summary>
	/// Finds the elements of a kind in a tree of panels and decorations.
	/// </summary>
	private static List<T> Find<T>(DocumentElement element)
		where T : DocumentElement
	{
		return element switch
		{
			T found                       => [found],
			PanelElement panel            => [.. panel.Items.SelectMany(item => DocumentTemplateTests.Find<T>(item.Content))],
			DecorationElement decoration  => DocumentTemplateTests.Find<T>(decoration.Content),
			_                             => [],
		};
	}
}
