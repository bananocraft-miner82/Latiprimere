using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using Latiprimere.Documents.Elements;
using Latiprimere.Documents.Templates;
using NJsonSchema;
using NJsonSchema.Validation;
using Xunit;

namespace Latiprimere.Documents.Tests.Templates;

/// <summary>
/// Templates saved as <c>.lpdt</c> files and loaded again (ADR 0079, T2, T5 and T6): every kind of element comes
/// back as it was, so a document built from a loaded template is, byte for byte, the one saved; a file is saved the
/// same each time; a file written by hand loads; and a file from someone else is read within limits, refusing what
/// it doesn't know.
/// </summary>
public sealed class TemplateFileTests
{
	private static readonly DocumentModel NoData = DocumentModel.FromDictionary(new Dictionary<string, object?>());

	[Fact]
	public void GivenADocumentWithEveryKindOfElementWhenSavedAndLoadedThenItBuildsTheSamePdf()
	{
		// Arrange
		Document document = TemplateFileTests.EveryElement();

		// Act
		DocumentTemplate loaded = TemplateFileTests.Reload(DocumentTemplate.FromDocument(document));

		// Assert
		Assert.Equal(document.ToPdf(), loaded.Build(TemplateFileTests.NoData).ToPdf());
	}

	[Fact]
	public void GivenATemplateOnARollWhenSavedAndLoadedThenItIsStillOneAsLongAsWhatFillsIt()
	{
		// Arrange
		PageSettings page = PageSettings.ForRoll(Length.FromMillimeters(58)).WithMargins(Length.FromMillimeters(4));
		DocumentTemplate template = DocumentTemplate.Create(page, document => document.Content(content => content.Text(Placeholder.For("Lines"))));
		byte[] saved = TemplateFileTests.Save(template);

		// Act
		DocumentTemplate loaded = DocumentTemplate.Load(new MemoryStream(saved));
		Document shorter = loaded.Build(DocumentModel.FromDictionary(new Dictionary<string, object?> { ["Lines"] = "One" }));
		Document longer = loaded.Build(DocumentModel.FromDictionary(new Dictionary<string, object?> { ["Lines"] = "One\nTwo\nThree" }));

		// Assert
		Assert.True(loaded.Page.IsRoll);
		Assert.Equal(page.Margins, loaded.Page.Margins);
		Assert.Equal(saved, TemplateFileTests.Save(loaded));
		Assert.Equal(58, shorter.GetPaper().WidthMillimeters);
		Assert.InRange(shorter.GetPaper().HeightMillimeters, 8, 20);
		Assert.True(longer.GetPaper().HeightMillimeters > shorter.GetPaper().HeightMillimeters);
	}

	[Fact]
	public void GivenAFileWhoseTextIsNotUtf8WhenLoadedThenItIsRefusedAsATemplateAndNothingElse()
	{
		// Arrange: one byte of its words damaged, in every file that has them
		TextElement words = new TextElement { Runs = [new PlainTextRun { Text = "WORDS-TO-DAMAGE" }] };
		byte[] saved = TemplateFileTests.Save(DocumentTemplate.FromDocument(new Document(PageSettings.For(MediaSize.A4), words)));
		using MemoryStream file = new MemoryStream();
		file.Write(saved);

		using (ZipArchive archive = new ZipArchive(file, ZipArchiveMode.Update, leaveOpen: true))
		{
			foreach (ZipArchiveEntry entry in archive.Entries)
			{
				using Stream stream = entry.Open();
				using MemoryStream copy = new MemoryStream();
				stream.CopyTo(copy);
				byte[] bytes = copy.ToArray();
				int at = bytes.AsSpan().IndexOf("WORDS-TO-DAMAGE"u8);

				if (at >= 0)
				{
					bytes[at] = 0xFF;
					stream.Position = 0;
					stream.Write(bytes);
				}
			}
		}

		file.Position = 0;

		// Act and assert
		DocumentTemplateException refused = Assert.Throws<DocumentTemplateException>(() => DocumentTemplate.Load(file));
		Assert.NotNull(refused.InnerException);
	}

	[Fact]
	public void GivenATemplateOnASheetWhenSavedThenItsFileSaysNothingOfRolls()
	{
		// Act
		Dictionary<string, byte[]> files = TemplateFileTests.Unpack(TemplateFileTests.Save(DocumentTemplate.FromDocument(TemplateFileTests.EveryElement())));

		// Assert
		Assert.DoesNotContain("roll", Encoding.UTF8.GetString(files["manifest.json"]), StringComparison.OrdinalIgnoreCase);
	}

	[Fact]
	public void GivenATemplateWhenSavedTwiceAndAfterLoadingThenTheFilesAreTheSame()
	{
		// Arrange
		DocumentTemplate template = DocumentTemplate.FromDocument(TemplateFileTests.EveryElement());

		// Act
		byte[] first = TemplateFileTests.Save(template);
		byte[] second = TemplateFileTests.Save(template);
		byte[] reloaded = TemplateFileTests.Save(DocumentTemplate.Load(new MemoryStream(first)));

		// Assert
		Assert.Equal(first, second);
		Assert.Equal(first, reloaded);
	}

	[Fact]
	public void GivenATypedTemplateWhenSavedAndLoadedThenItBuildsTheSameDocumentAndKeepsItsModelAndCulture()
	{
		// Arrange
		DocumentTemplate<TestOrder> template = DocumentTemplate.Create(TestModels.Order, PageSettings.For(MediaSize.A6), TemplateFileTests.DescribeLabel)
			.WithCulture(System.Globalization.CultureInfo.GetCultureInfo("nl-NL"));

		// Act
		DocumentTemplate<TestOrder> loaded = DocumentTemplate.Load(new MemoryStream(TemplateFileTests.Save(template)), TestModels.Order);

		// Assert
		Assert.Equal("TestOrder", loaded.ModelName);
		Assert.Equal("nl-NL", loaded.Culture.Name);
		Assert.Equal(template.Paths, loaded.Paths);
		Assert.Equal(template.Build(TestModels.MakeOrder()).ToPdf(), loaded.Build(TestModels.MakeOrder()).ToPdf());
	}

	[Fact]
	public void GivenATemplateWhenSavedThenItsDocumentIsReadableJsonAndItsImagesAreNamedByTheirHash()
	{
		// Arrange
		DocumentTemplate<TestOrder> template = DocumentTemplate.Create(TestModels.Order, PageSettings.For(MediaSize.A6), document => document.Content(content =>
		{
			content.Image(DocumentImage.FromBytes(TestModels.Logo));
			content.Image(DocumentImage.FromBytes(TestModels.Logo));
			content.Text(text => text.Span("Order ").Value(Placeholder.For("Number")).Span(" {{ literal"));
		}));

		// Act
		Dictionary<string, byte[]> files = TemplateFileTests.Unpack(TemplateFileTests.Save(template));

		// Assert
		string asset = "assets/" + Convert.ToHexStringLower(SHA256.HashData(TestModels.Logo)) + ".png";
		Assert.Equal(["manifest.json", "document.json", asset], files.Keys);
		string json = Encoding.UTF8.GetString(files["document.json"]);
		Assert.Contains("\"text\": \"{{Number}}\"", json, StringComparison.Ordinal);
		Assert.Contains("\"text\": \" {{{{ literal\"", json, StringComparison.Ordinal);
		Assert.Contains("\"image\": \"" + asset + "\"", json, StringComparison.Ordinal);
		Assert.Contains("\"model\": \"TestOrder\"", Encoding.UTF8.GetString(files["manifest.json"]), StringComparison.Ordinal);
	}

	[Fact]
	public void GivenATemplateWrittenByHandWhenLoadedThenItBuildsTheDocumentDescribed()
	{
		// Arrange
		byte[] file = TemplateFileTests.Pack(new Dictionary<string, byte[]>
		{
			["manifest.json"] = """
				{ "formatVersion": 1, "page": { "size": { "name": "iso_a6_105x148mm", "width": 105, "height": 148 }, "margins": "10mm" } }
				"""u8.ToArray(),
			["document.json"] = """
				{
					"content": { "type": "panel", "items": [ { "content": { "type": "panel", "spacing": "2mm", "items": [
						{ "content": { "type": "text", "text": "Hello {{Name}}", "style": { "bold": true } } },
						{ "content": { "type": "text", "text": "Literal {{{{braces}}", "alignment": "center" } },
						{ "content": { "type": "padding", "padding": { "left": "1cm" }, "content": { "type": "line", "thickness": "0.5in" } } }
					] } } ] }
				}
				"""u8.ToArray(),
		});
		Document expected = Document.Create(PageSettings.For(MediaSize.A6).WithMargins(Length.FromMillimeters(10)), document => document.Content(content => content.StackVertically(
			column =>
			{
				column.Text(text => text.Span("Hello ", TextStyle.Default.Bold()).Span("Ada", TextStyle.Default.Bold()));
				column.Text("Literal {{braces}}", alignment: TextAlignment.Center);
				column.Padding(new Edges(Length.FromCentimeters(1), Length.Zero, Length.Zero, Length.Zero)).HorizontalLine(Length.FromInches(0.5));
			},
			Length.FromMillimeters(2))));

		// Act
		DocumentTemplate template = DocumentTemplate.Load(new MemoryStream(file));

		// Assert
		Assert.Equal("A6", template.Page.Size.DisplayName);
		Assert.Equal(expected.ToPdf(), template.Build(DocumentModel.FromDictionary(new Dictionary<string, object?> { ["Name"] = "Ada" })).ToPdf());
	}

	[Fact]
	public void GivenAFileThatIsNotAZipWhenLoadedThenItIsRefused()
	{
		// Act
		DocumentTemplateException exception = TemplateFileTests.LoadFails("Not a template"u8.ToArray());

		// Assert
		Assert.Contains("isn't a template", exception.Message, StringComparison.Ordinal);
	}

	[Theory]
	[InlineData("readme.txt")]
	[InlineData("../escape.json")]
	[InlineData("assets/logo.png")]
	[InlineData("ASSETS/0000000000000000000000000000000000000000000000000000000000000000.png")]
	public void GivenAFileWithAnEntryATemplateDoesNotHaveWhenLoadedThenItIsRefused(string name)
	{
		// Arrange
		byte[] file = TemplateFileTests.Change(TemplateFileTests.SavedLabel(), files => files[name] = [1, 2, 3]);

		// Act
		DocumentTemplateException exception = TemplateFileTests.LoadFails(file);

		// Assert
		Assert.Contains(name, exception.Message, StringComparison.Ordinal);
	}

	[Theory]
	[InlineData("manifest.json")]
	[InlineData("document.json")]
	public void GivenAFileWithoutAnEntryItNeedsWhenLoadedThenItIsRefused(string name)
	{
		// Arrange
		byte[] file = TemplateFileTests.Change(TemplateFileTests.SavedLabel(), files => files.Remove(name));

		// Act
		DocumentTemplateException exception = TemplateFileTests.LoadFails(file);

		// Assert
		Assert.Contains(name, exception.Message, StringComparison.Ordinal);
	}

	[Fact]
	public void GivenAFileOfALaterFormatVersionWhenLoadedThenItSaysALaterReleaseIsNeeded()
	{
		// Arrange
		byte[] file = TemplateFileTests.ChangeJson(TemplateFileTests.SavedLabel(), "manifest.json", "\"formatVersion\": 1", "\"formatVersion\": 2");

		// Act
		DocumentTemplateException exception = TemplateFileTests.LoadFails(file);

		// Assert
		Assert.Contains("version 2", exception.Message, StringComparison.Ordinal);
	}

	[Theory]
	[InlineData("\"type\": \"text\"", "\"type\": \"chart\"", "chart")]
	[InlineData("\"type\": \"text\"", "\"type\": \"text\", \"colour\": \"#FF0000\"", "colour")]
	[InlineData("\"alignment\": \"center\"", "\"alignment\": \"justified\"", "justified")]
	[InlineData("\"alignment\": \"center\"", "\"alignment\": 1", "alignment")]
	[InlineData("\"bold\": true", "\"bold\": \"yes\"", "bold")]
	[InlineData("\"text\": \"{{Number}}\"", "\"text\": \"{{Number\"", "{{Number")]
	[InlineData("\"text\": \"{{Number}}\"", "\"text\": \"{{Num ber}}\"", "Num ber")]
	public void GivenAnElementTheReleaseDoesNotKnowWhenLoadedThenItIsRefusedNamingWhereItIs(string find, string replace, string named)
	{
		// Arrange
		byte[] file = TemplateFileTests.ChangeJson(TemplateFileTests.SavedLabel(), "document.json", find, replace);

		// Act
		DocumentTemplateException exception = TemplateFileTests.LoadFails(file);

		// Assert
		Assert.Contains(named, exception.Message, StringComparison.Ordinal);
		Assert.Contains("document.json: content", exception.Message, StringComparison.Ordinal);
	}

	[Fact]
	public void GivenJsonNestedDeeperThanTheLimitWhenLoadedThenItIsRefused()
	{
		// Arrange
		string deep = string.Concat(Enumerable.Repeat("{ \"type\": \"keepTogether\", \"content\": ", 100)) + "{ \"type\": \"spacer\" }" + new string('}', 100);
		byte[] file = TemplateFileTests.Change(TemplateFileTests.SavedLabel(), files => files["document.json"] = Encoding.UTF8.GetBytes("{ \"content\": " + deep + " }"));

		// Act
		DocumentTemplateException exception = TemplateFileTests.LoadFails(file);

		// Assert
		Assert.Contains("JSON", exception.Message, StringComparison.Ordinal);
	}

	[Fact]
	public void GivenAnEntryThatExpandsBeyondTheRatioWhenLoadedThenItIsRefusedBeforeItIsUnpacked()
	{
		// Arrange
		byte[] bomb = Encoding.UTF8.GetBytes("{ \"content\": { \"type\": \"spacer\" } }" + new string(' ', 8 * 1024 * 1024));
		byte[] file = TemplateFileTests.Change(TemplateFileTests.SavedLabel(), files => files["document.json"] = bomb);

		// Act
		DocumentTemplateException exception = TemplateFileTests.LoadFails(file, DocumentTemplateLimits.Default with { MaxCompressionRatio = 100 });

		// Assert
		Assert.Contains("expands", exception.Message, StringComparison.Ordinal);
	}

	[Fact]
	public void GivenAFileLargerThanTheLimitWhenLoadedThenItIsRefused()
	{
		// Act
		DocumentTemplateException exception = TemplateFileTests.LoadFails(TemplateFileTests.SavedLabel(), DocumentTemplateLimits.Default with { MaxSize = 300 });

		// Assert
		Assert.Contains("300 bytes", exception.Message, StringComparison.Ordinal);
	}

	[Theory]
	[InlineData("HH:mm:ss")]
	[InlineData("{0")]
	[InlineData("a}b")]
	[InlineData("0.00;(0.00)")]
	[InlineData("'{'0'}'x")]
	public void GivenAFormatWithBracesOrColonsWhenSavedAndLoadedThenThePlaceholderIsTheSame(string format)
	{
		// Arrange
		DocumentTemplate template = DocumentTemplate.Create(PageSettings.For(MediaSize.A6), document => document.Content(content => content.Text(text => text.Span("Total: ").Value(Placeholder.For("Total", format, "none")))));

		// Act
		DocumentTemplate loaded = TemplateFileTests.Reload(template);

		// Assert
		TextElement before = Assert.IsType<TextElement>(Assert.Single(Assert.IsType<PanelElement>(template.Content).Items).Content);
		TextElement after = Assert.IsType<TextElement>(Assert.Single(Assert.IsType<PanelElement>(loaded.Content).Items).Content);
		Assert.Equal(before.Runs, after.Runs);
	}

	[Fact]
	public void GivenMoreEntriesThanTheLimitWhenLoadedThenItIsRefused()
	{
		// Act
		DocumentTemplateException exception = TemplateFileTests.LoadFails(TemplateFileTests.SavedLabel(), DocumentTemplateLimits.Default with { MaxEntries = 1 });

		// Assert
		Assert.Contains("more than 1 files", exception.Message, StringComparison.Ordinal);
	}

	[Fact]
	public void GivenAZipOfManySmallEntriesWhenLoadedThenItIsRefusedFromItsCentralDirectory()
	{
		// Arrange — the template's own entries, and thousands of empty ones, each costing an object once read
		byte[] file = TemplateFileTests.Change(TemplateFileTests.SavedLabel(), files =>
		{
			for (int index = 0; index < 5_000; index++)
			{
				files.Add(FormattableString.Invariant($"padding/{index}"), []);
			}
		});

		// Act
		DocumentTemplateException exception = TemplateFileTests.LoadFails(file);

		// Assert
		Assert.Contains("more than 1000 files", exception.Message.Replace(",", string.Empty, StringComparison.Ordinal), StringComparison.Ordinal);
	}

	[Fact]
	public void GivenTextOfManyPlaceholdersWhenLoadedThenEachCountsTowardsTheElements()
	{
		// Arrange — one run that would be a thousand runs once read
		string many = string.Concat(Enumerable.Repeat("{{Total:C}}", 1_000));
		byte[] file = TemplateFileTests.ChangeJson(TemplateFileTests.SavedLabel(), "document.json", "\"{{Total:C}}\"", "\"" + many + "\"");

		// Act
		DocumentTemplateException exception = TemplateFileTests.LoadFails(file, DocumentTemplateLimits.Default with { MaxElements = 200 });

		// Assert
		Assert.Contains("more than 200 elements", exception.Message, StringComparison.Ordinal);
	}

	[Theory]
	[InlineData("{{Total:F100}}")]
	[InlineData("{{Total:D999999999}}")]
	public void GivenAFormatAskingForAHugePrecisionWhenLoadedThenItIsRefused(string placeholder)
	{
		// Arrange
		byte[] file = TemplateFileTests.ChangeJson(TemplateFileTests.SavedLabel(), "document.json", "\"{{Total:C}}\"", "\"" + placeholder + "\"");

		// Act
		DocumentTemplateException exception = TemplateFileTests.LoadFails(file);

		// Assert
		Assert.Contains("too many digits", exception.Message, StringComparison.Ordinal);
	}

	[Fact]
	public void GivenMoreElementsThanTheLimitWhenLoadedThenItIsRefused()
	{
		// Act
		DocumentTemplateException exception = TemplateFileTests.LoadFails(TemplateFileTests.SavedLabel(), DocumentTemplateLimits.Default with { MaxElements = 3 });

		// Assert
		Assert.Contains("more than 3 elements", exception.Message, StringComparison.Ordinal);
	}

	[Fact]
	public void GivenAnImageWhoseBytesAreNotItsNameWhenLoadedThenItIsRefused()
	{
		// Arrange
		byte[] saved = TemplateFileTests.Save(DocumentTemplate.Create(PageSettings.For(MediaSize.A6), document => document.Content(content => content.Image(DocumentImage.FromBytes(TestModels.Logo)))));
		byte[] file = TemplateFileTests.Change(saved, files =>
		{
			string asset = files.Keys.Single(name => name.StartsWith("assets/", StringComparison.Ordinal));
			files[asset] = [.. TestModels.Logo, 0];
		});

		// Act
		DocumentTemplateException exception = TemplateFileTests.LoadFails(file);

		// Assert
		Assert.Contains("SHA-256", exception.Message, StringComparison.Ordinal);
	}

	[Fact]
	public void GivenATemplateForAnotherModelWhenLoadedForAModelThenItIsRefused()
	{
		// Act
		DocumentTemplateException exception = Assert.Throws<DocumentTemplateException>(() => DocumentTemplate.Load(new MemoryStream(TemplateFileTests.SavedLabel()), TestModels.Line));

		// Assert
		Assert.Contains("TestOrder, not TestOrderLine", exception.Message, StringComparison.Ordinal);
	}

	[Fact]
	public void GivenAnUntypedTemplateWithWrongPathsWhenLoadedForAModelThenEveryProblemIsListed()
	{
		// Arrange
		byte[] file = TemplateFileTests.Save(DocumentTemplate.Create(PageSettings.For(MediaSize.A6), document => document.Content(content =>
		{
			content.Text(Placeholder.For("Nmber"));
			content.Repeat("Lines").Text(Placeholder.For("Prodct"));
		})));

		// Act
		DocumentTemplateException exception = Assert.Throws<DocumentTemplateException>(() => DocumentTemplate.Load(new MemoryStream(file), TestModels.Order));

		// Assert
		Assert.Equal(["Nmber", "Prodct"], exception.Problems.Select(problem => problem.Path));
	}

	[Fact]
	public async Task GivenTemplatesSavedWhenCheckedAgainstThePublishedSchemaThenTheirDocumentsFitIt()
	{
		// Arrange — every kind of element and option, a typed template with repetition and conditions, and the file
		// kept from format version 1
		JsonSchema schema = await TemplateFileTests.SchemaAsync();
		byte[] versionOne = File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "Templates", "Files", "packing-slip-v1.lpdt"));
		byte[][] files = [TemplateFileTests.Save(DocumentTemplate.FromDocument(TemplateFileTests.EveryElement())), TemplateFileTests.SavedLabel(), versionOne];

		foreach (byte[] file in files)
		{
			string json = Encoding.UTF8.GetString(TemplateFileTests.Unpack(file)["document.json"]);

			// Act
			ICollection<ValidationError> errors = schema.Validate(json);

			// Assert
			Assert.Empty(errors.Select(error => error.ToString()));
		}
	}

	[Theory]
	[InlineData("\"type\": \"text\"", "\"type\": \"paragraph\"")]
	[InlineData("\"runs\": [", "\"colour\": \"#000000\", \"runs\": [")]
	public async Task GivenADocumentTheReaderRefusesWhenCheckedAgainstTheSchemaThenItDoesNotFit(string find, string replace)
	{
		// Arrange — an element of a type no release knows, and a property no element has
		JsonSchema schema = await TemplateFileTests.SchemaAsync();
		byte[] file = TemplateFileTests.ChangeJson(TemplateFileTests.SavedLabel(), "document.json", find, replace);
		string json = Encoding.UTF8.GetString(TemplateFileTests.Unpack(file)["document.json"]);

		// Act
		ICollection<ValidationError> errors = schema.Validate(json);

		// Assert — and the reader refuses it too
		Assert.NotEmpty(errors);
		TemplateFileTests.LoadFails(file);
	}

	/// <summary>
	/// Reads the schema the website publishes, from docs/schemas.
	/// </summary>
	internal static Task<JsonSchema> SchemaAsync()
	{
		return JsonSchema.FromFileAsync(Path.Combine(AppContext.BaseDirectory, "Templates", "Files", "document-template-1.json"), TestContext.Current.CancellationToken);
	}

	/// <summary>
	/// Describes a label for an order.
	/// </summary>
	private static void DescribeLabel(DocumentBuilder document)
	{
		document.Content(content =>
		{
			content.Text(Placeholder.For("Number"), TextStyle.Default.Bold(), TextAlignment.Center);
			content.Text(Placeholder.For("Total", "C"));
			content.Repeat("Lines").Text(text => text.Value(Placeholder.For("Quantity")).Span(" x ").Value(Placeholder.For("Product")));
			content.Barcode(BarcodeKind.QrCode, Placeholder.For("Number"));
			content.Table(table =>
			{
				table.Columns(columns => columns.Relative().Auto());
				table.RowsFor("Lines", row => row.Cells(Placeholder.For("Product"), Placeholder.For("Price", "C")));
				table.Row(row => row.Cell().When("$root.Note").Text(Placeholder.For("$root.Note")));
			});
		});
	}

	/// <summary>
	/// Saves the label's template.
	/// </summary>
	private static byte[] SavedLabel()
	{
		return TemplateFileTests.Save(DocumentTemplate.Create(TestModels.Order, PageSettings.For(MediaSize.A6), TemplateFileTests.DescribeLabel));
	}

	/// <summary>
	/// Makes a document with every kind of element and option.
	/// </summary>
	private static Document EveryElement()
	{
		TextStyle fancy = TextStyle.Default.WithFamily(FontFamily.Times).WithSize(13).Italic().Underline().Strikethrough().WithColor(Color.FromHex("#336699"))
			.WithLineHeight(1.4).WithLetterSpacing(Length.FromPoints(0.5)).WithKerning(false).WithMissingCharacter('?');
		DocumentImage image = DocumentImage.FromBytes(TestModels.Logo);

		return Document.Create(PageSettings.For(MediaSize.A5).Landscape().WithMargins(new Edges(Length.FromMillimeters(12), Length.FromMillimeters(15), Length.FromMillimeters(12), Length.FromMillimeters(20))), document =>
		{
			document.Information("Every element", "The tests", "Round trips");
			document.DefaultTextStyle(TextStyle.Default.WithFamily(FontFamily.Courier).WithSize(9));
			document.Header(header => header.ShowOnce().Text("First page only", fancy));
			document.Footer(footer => footer.PageNumber("Page {0} of {1}", alignment: TextAlignment.Right));
			document.Content(content =>
			{
				content.Spacing(Length.FromPoints(4));
				content.Text(text => text.Span("Mixed ").Span("runs", TextStyle.Default.Bold()).PageNumber(" on {0}").Align(TextAlignment.Justify).MaxLines(2).MinimumLinesAtPageBreak(3));
				content.StackHorizontally(row =>
				{
					row.Item(Length.FromMillimeters(30)).Background(Color.FromGray(230)).Text("Fixed");
					row.RelativeItem(2).Border(new Edges(Length.FromPoints(1), Length.FromPoints(2), Length.FromPoints(1), Length.FromPoints(2)), Color.FromRgb(200, 0, 0)).Text("Relative");
					row.AutoItem().AlignRight().AlignBottom().Text("Auto");
				}, Length.FromPoints(6));
				content.Absolute(layers =>
				{
					layers.Fill().Height(Length.FromMillimeters(20)).Box(Color.FromGray(240), Color.Black, Length.FromPoints(0.5), Length.FromPoints(4));
					layers.Fill().AlignCenter().AlignMiddle().Text("On top");
				});
				content.Absolute(absolute =>
				{
					absolute.At(Length.FromMillimeters(5), Length.FromMillimeters(2)).Text("Placed");
					absolute.At(Length.FromMillimeters(40), Length.Zero, Length.FromMillimeters(10), Length.FromMillimeters(10)).Ellipse(null, Color.FromRgb(0, 120, 0));
				}, Length.FromMillimeters(80), Length.FromMillimeters(15));
				content.FlowHorizontally(flow =>
				{
					flow.Item(Length.FromMillimeters(40)).Border(Length.FromPoints(1)).Text("A card");
					flow.Item().Text("As wide as its text");
				}, Length.FromMillimeters(3), Length.FromMillimeters(2));
				content.Height(Length.FromMillimeters(15)).FlowVertically(flow =>
				{
					flow.Item().Text("Down");
					flow.Item(Length.FromMillimeters(30)).Text("A column");
				}, Length.FromPoints(2), Length.FromPoints(8));
				content.MinHeight(Length.FromMillimeters(5)).MaxHeight(Length.FromMillimeters(30)).MinWidth(Length.FromMillimeters(10)).MaxWidth(Length.FromMillimeters(60)).Image(image, ImageFit.Cover);
				content.Width(Length.FromMillimeters(20)).Height(Length.FromMillimeters(10)).Image(image, ImageFit.Stretch);
				content.VerticalLine(Length.FromPoints(2), Color.FromGray(100), LineStyle.Dashed);
				content.HorizontalLine(style: LineStyle.Dotted);
				content.Spacer(Length.FromMillimeters(3), Length.FromMillimeters(1));
				content.Table(table =>
				{
					table.Columns(columns => columns.Fixed(Length.FromMillimeters(25)).Relative(2, HorizontalAlignment.Center).Auto(HorizontalAlignment.Right));
					table.CellPadding(new Edges(Length.FromPoints(2), Length.FromPoints(1), Length.FromPoints(2), Length.FromPoints(1)));
					table.AlternateRowBackground(Color.FromGray(245));
					table.HeaderStyle(TextStyle.Default.Bold());
					table.HeaderBackground(Color.FromGray(220));
					table.Lines(new TableLines { Outer = true, UnderHeader = true, BetweenColumns = true, Thickness = Length.FromPoints(0.75), Color = Color.FromGray(128), Style = LineStyle.Dotted });
					table.Header("A", "B", "C");
					table.Row(row =>
					{
						row.Cell(2).Text("Two columns");
						row.Cell(1, 2).Text("Two rows");
					});
					table.Row("1", "2");
					table.Footer("End", string.Empty, "{{not a placeholder}}");
				});
				content.KeepTogether().Padding(Length.FromPoints(3)).DefaultTextStyle(fancy).StackVertically(column =>
				{
					column.Barcode(BarcodeKind.Code39, "CODE 39", Length.FromMillimeters(8), Length.FromPoints(0.8), showText: false);
					column.Barcode(BarcodeKind.Ean13, "590123412345");
					column.QrCode("https://example.com", QrErrorCorrection.High, Length.FromPoints(1.5));
					column.DataMatrix("Data Matrix", Length.FromPoints(2));
					column.Pdf417("PDF417", 3, 4, Length.FromPoints(1));
				}, Length.FromPoints(2));
				content.PageBreak();
				content.Text("The second page");
			});
		});
	}

	/// <summary>
	/// Saves a template to bytes.
	/// </summary>
	internal static byte[] Save(DocumentTemplate template)
	{
		using MemoryStream output = new MemoryStream();
		template.Save(output);

		return output.ToArray();
	}

	/// <summary>
	/// Saves a template and loads it again.
	/// </summary>
	internal static DocumentTemplate Reload(DocumentTemplate template)
	{
		return DocumentTemplate.Load(new MemoryStream(TemplateFileTests.Save(template)));
	}

	/// <summary>
	/// Loads a file that should fail.
	/// </summary>
	internal static DocumentTemplateException LoadFails(byte[] file, DocumentTemplateLimits? limits = null)
	{
		return Assert.Throws<DocumentTemplateException>(() => DocumentTemplate.Load(new MemoryStream(file), limits ?? DocumentTemplateLimits.Default));
	}

	/// <summary>
	/// Changes text in one of a file's JSON entries.
	/// </summary>
	internal static byte[] ChangeJson(byte[] file, string name, string find, string replace)
	{
		return TemplateFileTests.Change(file, files =>
		{
			string json = Encoding.UTF8.GetString(files[name]);
			Assert.Contains(find, json, StringComparison.Ordinal);
			files[name] = Encoding.UTF8.GetBytes(json.Replace(find, replace, StringComparison.Ordinal));
		});
	}

	/// <summary>
	/// Unpacks a file, changes its entries, and packs it again.
	/// </summary>
	internal static byte[] Change(byte[] file, Action<Dictionary<string, byte[]>> change)
	{
		Dictionary<string, byte[]> files = TemplateFileTests.Unpack(file);
		change(files);

		return TemplateFileTests.Pack(files);
	}

	/// <summary>
	/// Reads a ZIP's entries, in order.
	/// </summary>
	internal static Dictionary<string, byte[]> Unpack(byte[] file)
	{
		Dictionary<string, byte[]> files = new Dictionary<string, byte[]>();
		using ZipArchive zip = new ZipArchive(new MemoryStream(file), ZipArchiveMode.Read);

		foreach (ZipArchiveEntry entry in zip.Entries)
		{
			using Stream stream = entry.Open();
			using MemoryStream data = new MemoryStream();
			stream.CopyTo(data);
			files.Add(entry.FullName, data.ToArray());
		}

		return files;
	}

	/// <summary>
	/// Writes a ZIP of entries.
	/// </summary>
	internal static byte[] Pack(Dictionary<string, byte[]> files)
	{
		using MemoryStream output = new MemoryStream();

		using (ZipArchive zip = new ZipArchive(output, ZipArchiveMode.Create, leaveOpen: true))
		{
			foreach ((string name, byte[] data) in files)
			{
				using Stream stream = zip.CreateEntry(name, CompressionLevel.Optimal).Open();
				stream.Write(data);
			}
		}

		return output.ToArray();
	}
}
