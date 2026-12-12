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
	public void GivenARepeatedElementOutsideAColumnWhenBuiltThenItsCopiesGoInAColumn()
	{
		// Arrange
		DocumentTemplate<TestOrder> template = DocumentTemplate.Create(TestModels.Order, DocumentTemplateTests.Page, document => document.Content(content =>
			content.Row(row => row.Item().Repeat("Lines").Text(Placeholder.For("Product")))));

		// Act
		Document built = template.Build(TestModels.MakeOrder());

		// Assert
		RowElement row = Assert.IsType<RowElement>(Assert.Single(Assert.IsType<ColumnElement>(built.Content).Children));
		ColumnElement column = Assert.IsType<ColumnElement>(Assert.Single(row.Items).Content);
		Assert.Equal(["Widget", "Gadget"], column.Children.Select(child => ((PlainTextRun)Assert.Single(((TextElement)child).Runs)).Text));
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
}
