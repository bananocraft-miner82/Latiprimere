using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using Latiprimere.Documents.Elements;
using Latiprimere.Documents.Templates;
using Latiprimere.Documents.Tests.Fonts;
using NJsonSchema;
using NJsonSchema.Validation;
using Xunit;

namespace Latiprimere.Documents.Tests.Templates;

/// <summary>
/// Templates carrying embedded fonts (ADR 0089, D9): each face's file an asset named by its SHA-256, each family in
/// <c>document.json</c>'s <c>fonts</c> list with its faces and fallbacks, read back as the same families, and every
/// problem with them refused when the template is loaded.
/// </summary>
public sealed class TemplateFontTests
{
	private static readonly string NotoSansPath = Path.Combine(AppContext.BaseDirectory, "Fonts", "Files", "NotoSans-Regular.ttf");

	private static readonly string NotoSansBoldPath = Path.Combine(AppContext.BaseDirectory, "Fonts", "Files", "NotoSans-Bold.ttf");

	private static readonly string NotoSansSCPath = Path.Combine(AppContext.BaseDirectory, "Fonts", "Files", "NotoSansSC-Subset.otf");

	private static readonly DocumentModel NoData = DocumentModel.FromDictionary(new Dictionary<string, object?>());

	private static readonly FontFamily Chinese = FontFamily.Create("Noto Sans SC", TestFonts.NotoSansSCFace);

	private static readonly FontFamily Latin = FontFamily.Create("Noto Sans", TestFonts.NotoSansFace, TestFonts.NotoSansBoldFace).WithFallbacks(TemplateFontTests.Chinese);

	[Fact]
	public void GivenATemplateWithEmbeddedFontsWhenSavedAndLoadedThenItBuildsTheSamePdfWithTheSameFamilies()
	{
		// Arrange
		DocumentTemplate template = TemplateFontTests.Template(TemplateFontTests.Latin);

		// Act
		DocumentTemplate loaded = TemplateFileTests.Reload(template);

		// Assert
		Assert.Equal(template.Build(TemplateFontTests.NoData).ToPdf(), loaded.Build(TemplateFontTests.NoData).ToPdf());
		FontFamily family = TemplateFontTests.FirstStyle(loaded).Family;
		Assert.Equal(TemplateFontTests.Latin, family);
		Assert.Equal(TestFonts.NotoSansBoldFace, family.Bold);
		Assert.Null(family.Italic);
		Assert.Equal(TemplateFontTests.Chinese, Assert.Single(family.Fallbacks));
	}

	[Fact]
	public void GivenATemplateWithEmbeddedFontsWhenSavedThenEachFileIsOneCompressedAssetAndTheFamiliesAreListed()
	{
		// Arrange — the regular face is the Chinese family's bold too, so it's stored once
		FontFamily chinese = FontFamily.Create("Noto Sans SC", TestFonts.NotoSansSCFace, TestFonts.NotoSansFace);
		FontFamily latin = FontFamily.Create("Noto Sans", TestFonts.NotoSansFace, TestFonts.NotoSansBoldFace).WithFallbacks(chinese);

		// Act
		byte[] file = TemplateFileTests.Save(TemplateFontTests.Template(latin));
		Dictionary<string, byte[]> files = TemplateFileTests.Unpack(file);

		// Assert
		string regular = TemplateFontTests.AssetFor(TemplateFontTests.NotoSansPath, ".ttf");
		string bold = TemplateFontTests.AssetFor(TemplateFontTests.NotoSansBoldPath, ".ttf");
		string sc = TemplateFontTests.AssetFor(TemplateFontTests.NotoSansSCPath, ".otf");
		Assert.Equal(new[] { "manifest.json", "document.json", regular, bold, sc }.Order(StringComparer.Ordinal), files.Keys.Order(StringComparer.Ordinal));
		string json = Encoding.UTF8.GetString(files["document.json"]);

		Assert.Contains($$"""
			  "fonts": [
			    {
			      "name": "Noto Sans",
			      "regular": "{{regular}}",
			      "bold": "{{bold}}",
			      "fallbacks": [
			        "Noto Sans SC"
			      ]
			    },
			    {
			      "name": "Noto Sans SC",
			      "regular": "{{sc}}",
			      "bold": "{{regular}}"
			    }
			  ],
			""".Replace("\t\t\t", string.Empty, StringComparison.Ordinal).ReplaceLineEndings("\n"), json.ReplaceLineEndings("\n"), StringComparison.Ordinal);

		Assert.Contains("\"family\": \"Noto Sans\"", json, StringComparison.Ordinal);

		using ZipArchive zip = new ZipArchive(new MemoryStream(file), ZipArchiveMode.Read);
		ZipArchiveEntry font = zip.GetEntry(regular)!;
		Assert.True(font.CompressedLength < font.Length);
	}

	[Fact]
	public void GivenATemplateWithEmbeddedFontsWhenSavedTwiceAndAfterLoadingThenTheFilesAreTheSame()
	{
		// Arrange
		DocumentTemplate template = TemplateFontTests.Template(TemplateFontTests.Latin);

		// Act
		byte[] first = TemplateFileTests.Save(template);
		byte[] second = TemplateFileTests.Save(template);
		byte[] reloaded = TemplateFileTests.Save(TemplateFileTests.Reload(template));

		// Assert
		Assert.Equal(first, second);
		Assert.Equal(first, reloaded);
	}

	[Fact]
	public void GivenAFaceOfACollectionWhenSavedAndLoadedThenItIsTheSameFaceOfTheSameFile()
	{
		// Arrange
		TestFontBuilder first = TemplateFontTests.Builder("First Sans");
		TestFontBuilder second = TemplateFontTests.Builder("Second Sans");
		byte[] collection = TestFontBuilder.BuildCollection(first, second);
		FontFamily family = FontFamily.Create("Second Sans", FontFace.FromBytes(collection, 1), FontFace.FromBytes(collection, 0));

		// Act
		byte[] file = TemplateFileTests.Save(TemplateFontTests.Template(family));
		DocumentTemplate loaded = DocumentTemplate.Load(new MemoryStream(file));

		// Assert
		string asset = "assets/" + Convert.ToHexStringLower(SHA256.HashData(collection)) + ".ttc";
		string json = Encoding.UTF8.GetString(TemplateFileTests.Unpack(file)["document.json"]);
		Assert.Contains("\"file\": \"" + asset + "\"", json, StringComparison.Ordinal);
		Assert.Contains("\"index\": 1", json, StringComparison.Ordinal);
		Assert.Contains("\"bold\": \"" + asset + "\"", json, StringComparison.Ordinal);
		Assert.Equal(family, TemplateFontTests.FirstStyle(loaded).Family);
		Assert.Equal(1, TemplateFontTests.FirstStyle(loaded).Family.Regular!.Index);
	}

	[Fact]
	public void GivenAStandardFamilyWithFallbacksWhenSavedAndLoadedThenItIsListedByItsNameWithOnlyItsFallbacks()
	{
		// Arrange
		FontFamily helvetica = FontFamily.Helvetica.WithFallbacks(TemplateFontTests.Chinese);

		// Act
		byte[] file = TemplateFileTests.Save(TemplateFontTests.Template(helvetica));
		DocumentTemplate loaded = DocumentTemplate.Load(new MemoryStream(file));

		// Assert
		string json = Encoding.UTF8.GetString(TemplateFileTests.Unpack(file)["document.json"]);
		Assert.Contains("\"name\": \"Helvetica\",\n      \"fallbacks\"", json.ReplaceLineEndings("\n"), StringComparison.Ordinal);
		Assert.Equal(helvetica, TemplateFontTests.FirstStyle(loaded).Family);
		Assert.Equal(TemplateFontTests.Template(helvetica).Build(TemplateFontTests.NoData).ToPdf(), loaded.Build(TemplateFontTests.NoData).ToPdf());
	}

	[Fact]
	public void GivenTwoDifferentFamiliesOfOneNameWhenSavedThenSavingIsRefusedNamingThem()
	{
		// Arrange — two Noto Sans, one without a bold face; and Helvetica with a fallback, and as a fallback without one,
		// either way round
		FontFamily plainFallback = FontFamily.Create("Other Sans", TestFonts.NotoSansSCFace).WithFallbacks(FontFamily.Helvetica);
		DocumentTemplate twoNotos = TemplateFontTests.Template(TemplateFontTests.Latin, FontFamily.Create("Noto Sans", TestFonts.NotoSansFace).WithFallbacks(TemplateFontTests.Chinese));
		DocumentTemplate twoHelveticas = TemplateFontTests.Template(FontFamily.Helvetica.WithFallbacks(TemplateFontTests.Chinese), plainFallback);
		DocumentTemplate twoHelveticasTheOtherWay = TemplateFontTests.Template(plainFallback, FontFamily.Helvetica.WithFallbacks(TemplateFontTests.Chinese));

		// Act and assert
		foreach ((DocumentTemplate template, string name) in new[] { (twoNotos, "Noto Sans"), (twoHelveticas, "Helvetica"), (twoHelveticasTheOtherWay, "Helvetica") })
		{
			InvalidOperationException exception = Assert.Throws<InvalidOperationException>(() => template.Save(new MemoryStream()));
			Assert.Contains("both called " + name + ",", exception.Message, StringComparison.Ordinal);
		}
	}

	[Fact]
	public void GivenHelveticaAsItIsAndWithAFallbackWhenSavedAndLoadedThenEachIsAsItWas()
	{
		// Arrange — a style of the default family names none, so it stays Helvetica as it is
		DocumentTemplate template = TemplateFontTests.Template(FontFamily.Helvetica, FontFamily.Helvetica.WithFallbacks(TemplateFontTests.Chinese));

		// Act
		DocumentTemplate loaded = TemplateFileTests.Reload(template);

		// Assert
		TextElement[] paragraphs = TemplateFontTests.Paragraphs(loaded.Content).ToArray();
		Assert.Equal(FontFamily.Helvetica, paragraphs[0].Runs[0].Style!.Family);
		Assert.Equal(FontFamily.Helvetica.WithFallbacks(TemplateFontTests.Chinese), paragraphs[1].Runs[0].Style!.Family);
		Assert.Equal(template.Build(TemplateFontTests.NoData).ToPdf(), loaded.Build(TemplateFontTests.NoData).ToPdf());
	}

	[Fact]
	public void GivenAFallbackUsedOnlyAsAFallbackWhenSavedThenItIsListedToo()
	{
		// Arrange
		DocumentTemplate template = TemplateFontTests.Template(TemplateFontTests.Latin);

		// Act
		string json = Encoding.UTF8.GetString(TemplateFileTests.Unpack(TemplateFileTests.Save(template))["document.json"]);

		// Assert
		Assert.Contains("\"name\": \"Noto Sans SC\"", json, StringComparison.Ordinal);
		Assert.DoesNotContain("\"family\": \"Noto Sans SC\"", json, StringComparison.Ordinal);
	}

	[Theory]
	[InlineData("\"family\": \"Noto Sans\"", "\"family\": \"Noto Serif\"", "There's no font family called Noto Serif", "style.family")]
	[InlineData("\"Noto Sans SC\"\n      ]", "\"Noto Serif SC\"\n      ]", "There's no font family called Noto Serif SC", "fonts[0].fallbacks[0]")]
	[InlineData("\"name\": \"Noto Sans SC\"", "\"name\": \"Noto Sans\"", "two families called Noto Sans", "fonts[1].name")]
	[InlineData("\"name\": \"Noto Sans SC\"", "\"name\": \"Times\"", "Times is a standard font family", "fonts[1].regular")]
	[InlineData("\"name\": \"Noto Sans SC\"", "\"name\": \"times\"", "can't be called times", "fonts[1].name")]
	[InlineData("\"name\": \"Noto Sans SC\",", "\"name\": \"Noto Sans SC\", \"fallbacks\": [ \"Noto Sans\" ],", "comes back to itself", ".fallbacks")]
	[InlineData("\"name\": \"Noto Sans SC\",", "\"name\": \"Noto Sans SC\", \"fallbacks\": [ \"Noto Sans SC\" ],", "comes back to itself", "fonts[1].fallbacks[0]")]
	[InlineData("\"name\": \"Noto Sans SC\",", "\"name\": \"Noto Sans SC\", \"colour\": \"red\",", "colour", "fonts[1]")]
	[InlineData("\"name\": \"Noto Sans SC\",\n      \"regular\": ", "\"name\": \"Noto Sans SC\",\n      \"italic\": ", "regular", "fonts[1]")]
	[InlineData("\"name\": \"Noto Sans SC\",\n      \"regular\": \"assets/", "\"name\": \"Noto Sans SC\",\n      \"regular\": \"assets/0", "isn't in the template's assets", "fonts[1].regular")]
	[InlineData("\"name\": \"Noto Sans SC\",\n      \"regular\": ", "\"name\": \"Noto Sans SC\",\n      \"regular\": 7, \"bold\": ", "a font's asset", "fonts[1].regular")]
	public void GivenAFontsListWithAProblemWhenLoadedThenItIsRefusedNamingWhereItIs(string find, string replace, string message, string location)
	{
		// Arrange
		byte[] file = TemplateFontTests.ChangeDocument(TemplateFileTests.Save(TemplateFontTests.Template(TemplateFontTests.Latin)), find, replace);

		// Act
		DocumentTemplateException exception = TemplateFileTests.LoadFails(file);

		// Assert
		DocumentTemplateProblem problem = Assert.Single(exception.Problems);
		Assert.Contains(message, problem.Message, StringComparison.Ordinal);
		Assert.Contains(location, problem.Location, StringComparison.Ordinal);
	}

	[Theory]
	[InlineData(9, null)]
	[InlineData(10, "fonts[8].fallbacks")]
	[InlineData(20_000, "fonts[8].fallbacks")]
	public void GivenAChainOfFallbacksWhenLoadedThenOnlyOneWithinTheDepthLimitIsAccepted(int length, string? location)
	{
		// Arrange — families each falling back to the next, so the first's go length - 1 deep: 8 is the limit, and a
		// chain of thousands mustn't run the stack out
		string sc = TemplateFontTests.AssetFor(TemplateFontTests.NotoSansSCPath, ".otf");
		string chain = string.Concat(Enumerable.Range(0, length).Select(link =>
			$"{{ \"name\": \"f{link}\", \"regular\": \"{sc}\"{(link < length - 1 ? $", \"fallbacks\": [ \"f{link + 1}\" ]" : "")} }},\n"));
		byte[] file = TemplateFontTests.ChangeDocument(TemplateFileTests.Save(TemplateFontTests.Template(TemplateFontTests.Latin)), "\"fonts\": [\n", "\"fonts\": [\n" + chain);

		// Act and assert
		if (location is null)
		{
			DocumentTemplate template = DocumentTemplate.Load(new MemoryStream(file));
			Assert.Equal(TemplateFontTests.Latin, TemplateFontTests.FirstStyle(template).Family);

			return;
		}

		DocumentTemplateProblem problem = Assert.Single(TemplateFileTests.LoadFails(file).Problems);
		Assert.Contains("more than 8 families deep", problem.Message, StringComparison.Ordinal);
		Assert.EndsWith(location, problem.Location, StringComparison.Ordinal);
	}

	[Theory]
	[InlineData(32, null)]
	[InlineData(33, "at most 32 fallbacks")]
	public void GivenAFamilyWithFallbacksUpToAndPastTheLimitWhenLoadedThenOnlyOneWithinItIsAccepted(int count, string? message)
	{
		// Arrange
		string fallbacks = string.Join(", ", Enumerable.Repeat("\"Times\"", count));
		byte[] file = TemplateFontTests.ChangeDocument(TemplateFileTests.Save(TemplateFontTests.Template(TemplateFontTests.Latin)), "\"fonts\": [\n", $"\"fonts\": [\n{{ \"name\": \"Helvetica\", \"fallbacks\": [ {fallbacks} ] }},\n");

		// Act and assert
		if (message is null)
		{
			Assert.NotNull(DocumentTemplate.Load(new MemoryStream(file)));

			return;
		}

		DocumentTemplateProblem problem = Assert.Single(TemplateFileTests.LoadFails(file).Problems);
		Assert.Contains(message, problem.Message, StringComparison.Ordinal);
		Assert.EndsWith("fonts[0].fallbacks", problem.Location, StringComparison.Ordinal);
	}

	[Theory]
	[InlineData(3, true)]
	[InlineData(2, false)]
	public void GivenAFaceLimitWhenATemplateUsingThreeFacesIsLoadedThenOnlyOneWithinItIsAccepted(int limit, bool loads)
	{
		// Arrange — Noto Sans regular and bold, and Noto Sans SC
		byte[] file = TemplateFileTests.Save(TemplateFontTests.Template(TemplateFontTests.Latin));
		DocumentTemplateLimits limits = new DocumentTemplateLimits { MaxFontFaces = limit };

		// Act and assert
		if (loads)
		{
			Assert.Equal(TemplateFontTests.Latin, TemplateFontTests.FirstStyle(DocumentTemplate.Load(new MemoryStream(file), limits)).Family);

			return;
		}

		DocumentTemplateProblem problem = Assert.Single(TemplateFileTests.LoadFails(file, limits).Problems);
		Assert.Contains("more than 2 font faces", problem.Message, StringComparison.Ordinal);
		Assert.Equal(256, DocumentTemplateLimits.Default.MaxFontFaces);
	}

	[Fact]
	public void GivenACollectionListingMoreFacesThanTheLimitWhenEachIsUsedThenTheTemplateIsRefused()
	{
		// Arrange — a collection of 300 faces, and a family for each
		TestFontBuilder[] builders = Enumerable.Range(0, 300).Select(index => TemplateFontTests.Builder("Face " + index.ToString(System.Globalization.CultureInfo.InvariantCulture))).ToArray();
		FontFamily[] families = Enumerable.Range(0, 300).Select(index => FontFamily.Create("Face " + index.ToString(System.Globalization.CultureInfo.InvariantCulture), FontFace.FromBytes(TestFontBuilder.BuildCollection(builders), index))).ToArray();
		byte[] file = TemplateFileTests.Save(TemplateFontTests.Template(families));

		// Act
		DocumentTemplateException exception = TemplateFileTests.LoadFails(file);

		// Assert
		DocumentTemplateProblem problem = Assert.Single(exception.Problems);
		Assert.Contains("more than 256 font faces", problem.Message, StringComparison.Ordinal);
		Assert.EndsWith("fonts[256].regular", problem.Location, StringComparison.Ordinal);
	}

	[Fact]
	public void GivenMoreFamiliesThanTheElementLimitWhenLoadedThenItIsRefused()
	{
		// Arrange — the families counted with the elements, of which the template has a few
		string sc = TemplateFontTests.AssetFor(TemplateFontTests.NotoSansSCPath, ".otf");
		string families = string.Concat(Enumerable.Range(0, 60).Select(index => $"{{ \"name\": \"f{index}\", \"regular\": \"{sc}\" }},\n"));
		byte[] file = TemplateFontTests.ChangeDocument(TemplateFileTests.Save(TemplateFontTests.Template(TemplateFontTests.Latin)), "\"fonts\": [\n", "\"fonts\": [\n" + families);

		// Act
		DocumentTemplateException exception = TemplateFileTests.LoadFails(file, new DocumentTemplateLimits { MaxElements = 50 });

		// Assert
		DocumentTemplateProblem problem = Assert.Single(exception.Problems);
		Assert.Contains("more than 50 elements, runs, rows, cells and font families", problem.Message, StringComparison.Ordinal);
		Assert.EndsWith("fonts[50]", problem.Location, StringComparison.Ordinal);
	}

	[Theory]
	[InlineData(2, "is a single font, not a collection, so its number must be 0, not 2", "fonts[1].regular")]
	[InlineData(-1, "0 or more", "fonts[1].regular.index")]
	public void GivenAFaceNumberTheFileHasntWhenLoadedThenItIsRefused(int index, string message, string location)
	{
		// Arrange
		string sc = TemplateFontTests.AssetFor(TemplateFontTests.NotoSansSCPath, ".otf");
		byte[] file = TemplateFontTests.ChangeDocument(TemplateFileTests.Save(TemplateFontTests.Template(TemplateFontTests.Latin)), $"\"regular\": \"{sc}\"", $"\"regular\": {{ \"file\": \"{sc}\", \"index\": {index} }}");

		// Act
		DocumentTemplateException exception = TemplateFileTests.LoadFails(file);

		// Assert
		DocumentTemplateProblem problem = Assert.Single(exception.Problems);
		Assert.Contains(message, problem.Message, StringComparison.Ordinal);
		Assert.EndsWith(location, problem.Location, StringComparison.Ordinal);
	}

	[Fact]
	public void GivenAFontWhoseLicenceForbidsEmbeddingWhenLoadedThenItIsRefusedNamingIt()
	{
		// Arrange — a template whose Chinese face is swapped for a restricted font, named by its own hash
		TestFontBuilder builder = TemplateFontTests.Builder("Forbidden Sans");
		builder.FsType = 0x0002;
		byte[] forbidden = builder.Build();
		string asset = "assets/" + Convert.ToHexStringLower(SHA256.HashData(forbidden)) + ".ttf";
		string sc = TemplateFontTests.AssetFor(TemplateFontTests.NotoSansSCPath, ".otf");

		byte[] file = TemplateFileTests.Change(TemplateFileTests.Save(TemplateFontTests.Template(TemplateFontTests.Latin)), files =>
		{
			files.Remove(sc);
			files.Add(asset, forbidden);
			files["document.json"] = Encoding.UTF8.GetBytes(Encoding.UTF8.GetString(files["document.json"]).Replace(sc, asset, StringComparison.Ordinal));
		});

		// Act
		DocumentTemplateException exception = TemplateFileTests.LoadFails(file);

		// Assert
		DocumentTemplateProblem problem = Assert.Single(exception.Problems);
		Assert.Contains("can't be embedded", problem.Message, StringComparison.Ordinal);
		Assert.Contains("fonts[1].regular", problem.Location, StringComparison.Ordinal);
	}

	[Fact]
	public void GivenAFontWhoseBytesAreNotItsNameOrAnImageNamedAsAFontWhenLoadedThenItIsRefused()
	{
		// Arrange
		byte[] saved = TemplateFileTests.Save(TemplateFontTests.Template(TemplateFontTests.Latin));
		string sc = TemplateFontTests.AssetFor(TemplateFontTests.NotoSansSCPath, ".otf");
		byte[] changed = TemplateFileTests.Change(saved, files => files[sc] = File.ReadAllBytes(TemplateFontTests.NotoSansPath));

		byte[] imageAsFont = TemplateFileTests.Change(saved, files =>
		{
			files["document.json"] = Encoding.UTF8.GetBytes(Encoding.UTF8.GetString(files["document.json"])
				.Replace("\"items\": [", $"\"items\": [ {{ \"content\": {{ \"type\": \"image\", \"image\": \"{sc}\" }} }},", StringComparison.Ordinal));
		});

		// Act and assert
		Assert.Contains("SHA-256 differs", Assert.Single(TemplateFileTests.LoadFails(changed).Problems).Message, StringComparison.Ordinal);
		Assert.Contains("isn't in the template's assets", Assert.Single(TemplateFileTests.LoadFails(imageAsFont).Problems).Message, StringComparison.Ordinal);
	}

	[Fact]
	public async Task GivenATemplateWithEmbeddedFontsWhenCheckedAgainstThePublishedSchemaThenItFitsAndAWrongListDoesNot()
	{
		// Arrange
		JsonSchema schema = await TemplateFileTests.SchemaAsync();
		byte[] collection = TestFontBuilder.BuildCollection(TemplateFontTests.Builder("First Sans"), TemplateFontTests.Builder("Second Sans"));
		FontFamily second = FontFamily.Create("Second Sans", FontFace.FromBytes(collection, 1));
		byte[] file = TemplateFileTests.Save(TemplateFontTests.Template(TemplateFontTests.Latin, FontFamily.Times.WithFallbacks(second)));
		string json = Encoding.UTF8.GetString(TemplateFileTests.Unpack(file)["document.json"]);

		// Act
		ICollection<ValidationError> errors = schema.Validate(json);
		ICollection<ValidationError> unknown = schema.Validate(json.Replace("\"name\": \"Noto Sans SC\",", "\"name\": \"Noto Sans SC\", \"weight\": 400,", StringComparison.Ordinal));
		ICollection<ValidationError> nameless = schema.Validate(json.Replace("\"name\": \"Noto Sans SC\",", string.Empty, StringComparison.Ordinal));

		// Assert
		Assert.Empty(errors.Select(error => error.ToString()));
		Assert.NotEmpty(unknown);
		Assert.NotEmpty(nameless);
	}

	/// <summary>
	/// Makes a template of a paragraph in each family: Latin and Chinese text, the first in bold too, with a question
	/// mark for what a family hasn't.
	/// </summary>
	private static DocumentTemplate Template(params FontFamily[] families)
	{
		return DocumentTemplate.Create(PageSettings.For(MediaSize.A6), document => document.Content(content => content.StackVertically(column =>
		{
			foreach (FontFamily family in families)
			{
				TextStyle style = TextStyle.Default.WithFamily(family) with { MissingCharacter = '?' };
				column.Text(text => text.Span("Hello 世界 ", style).Span("bold", style.Bold()));
			}
		})));
	}

	/// <summary>
	/// Gives the first run's style of a template's first paragraph.
	/// </summary>
	private static TextStyle FirstStyle(DocumentTemplate template)
	{
		return TemplateFontTests.Paragraphs(template.Content).First().Runs[0].Style!;
	}

	/// <summary>
	/// Gives the paragraphs in panels, in order.
	/// </summary>
	private static IEnumerable<TextElement> Paragraphs(DocumentElement element)
	{
		return element switch
		{
			TextElement text => [text],
			PanelElement panel => panel.Items.SelectMany(item => TemplateFontTests.Paragraphs(item.Content)),
			_ => []
		};
	}

	/// <summary>
	/// Gives a file's asset name.
	/// </summary>
	private static string AssetFor(string path, string extension)
	{
		return "assets/" + Convert.ToHexStringLower(SHA256.HashData(File.ReadAllBytes(path))) + extension;
	}

	/// <summary>
	/// Changes a saved template's document.json, its line ends as written.
	/// </summary>
	private static byte[] ChangeDocument(byte[] file, string find, string replace)
	{
		return TemplateFileTests.Change(file, files =>
		{
			string json = Encoding.UTF8.GetString(files["document.json"]).ReplaceLineEndings("\n");
			Assert.Contains(find, json, StringComparison.Ordinal);
			files["document.json"] = Encoding.UTF8.GetBytes(json.Replace(find, replace, StringComparison.Ordinal));
		});
	}

	/// <summary>
	/// Makes a font of the letters used, under a name.
	/// </summary>
	private static TestFontBuilder Builder(string name)
	{
		TestFontBuilder builder = new TestFontBuilder();
		builder.Names[1] = name;
		builder.Names[4] = name;

		foreach (char character in "Helo bd世界")
		{
			builder.Add(character, 500);
		}

		return builder;
	}
}
