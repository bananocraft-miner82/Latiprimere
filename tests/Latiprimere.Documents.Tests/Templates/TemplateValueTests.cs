using System.IO.Compression;
using System.Text;
using Latiprimere.Documents.Templates;
using Xunit;

namespace Latiprimere.Documents.Tests.Templates;

/// <summary>
/// Values out of range in a template's files are reported as <see cref="DocumentTemplateException"/>, naming where
/// they are, as <see cref="DocumentTemplate.Load(Stream)"/> promises, whatever type of value they are: a service that
/// loads templates from others catches that alone.
/// </summary>
public sealed class TemplateValueTests
{
	private const string Manifest = """{ "formatVersion": 1, "page": { "size": { "name": "iso_a4_210x297mm", "width": 210, "height": 297 }, "margins": "10mm" } }""";

	private const string Text = """{ "type": "text", "text": "a" }""";

	[Theory]
	[InlineData("""{ "type": "line", "color": "red" }""")]
	[InlineData("""{ "type": "border", "thickness": 1, "color": "red", "content": TEXT }""")]
	[InlineData("""{ "type": "background", "color": "red", "content": TEXT }""")]
	[InlineData("""{ "type": "box", "fill": "red" }""")]
	[InlineData("""{ "type": "box", "stroke": "#12345" }""")]
	[InlineData("""{ "type": "ellipse", "fill": "#GGGGGG" }""")]
	[InlineData("""{ "type": "table", "alternateRowBackground": "red" }""")]
	[InlineData("""{ "type": "table", "headerBackground": "red" }""")]
	[InlineData("""{ "type": "table", "lines": { "color": "red" } }""")]
	[InlineData("""{ "type": "text", "text": "a", "style": { "color": "red" } }""")]
	public void GivenAColourThatIsNotOneWhenLoadedThenTheProblemIsReportedWhereItIs(string content)
	{
		// Arrange
		byte[] file = TemplateValueTests.Pack(TemplateValueTests.Manifest, "{ \"content\": " + content.Replace("TEXT", TemplateValueTests.Text, StringComparison.Ordinal) + " }");

		// Act
		DocumentTemplateException exception = Assert.Throws<DocumentTemplateException>(() => DocumentTemplate.Load(new MemoryStream(file)));

		// Assert
		Assert.Contains("isn't a colour", exception.Message, StringComparison.Ordinal);
		Assert.Contains("document.json: content", exception.Problems[0].Location, StringComparison.Ordinal);
	}

	[Theory]
	[InlineData("200000", "297")]
	[InlineData("210", "1e308")]
	public void GivenAPaperSizeLargerThanAnyWhenLoadedThenTheProblemIsReportedWhereItIs(string width, string height)
	{
		// Arrange
		string manifest = TemplateValueTests.Manifest.Replace("\"width\": 210, \"height\": 297", $"\"width\": {width}, \"height\": {height}", StringComparison.Ordinal);
		byte[] file = TemplateValueTests.Pack(manifest, "{ \"content\": " + TemplateValueTests.Text + " }");

		// Act
		DocumentTemplateException exception = Assert.Throws<DocumentTemplateException>(() => DocumentTemplate.Load(new MemoryStream(file)));

		// Assert
		Assert.Contains("manifest.json", exception.Problems[0].Location, StringComparison.Ordinal);
		Assert.Contains("100000", exception.Message, StringComparison.Ordinal);
	}

	/// <summary>
	/// Packs a template's two files.
	/// </summary>
	/// <param name="manifest">The manifest.</param>
	/// <param name="document">The document.</param>
	/// <returns>The file.</returns>
	private static byte[] Pack(string manifest, string document)
	{
		using MemoryStream output = new MemoryStream();

		using (ZipArchive zip = new ZipArchive(output, ZipArchiveMode.Create, leaveOpen: true))
		{
			foreach ((string name, string json) in new[] { ("manifest.json", manifest), ("document.json", document) })
			{
				using Stream entry = zip.CreateEntry(name).Open();
				entry.Write(Encoding.UTF8.GetBytes(json));
			}
		}

		return output.ToArray();
	}
}
