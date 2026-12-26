using System.Globalization;
using Microsoft.CodeAnalysis;
using Xunit;

namespace Latiprimere.Documents.Generators.Tests;

/// <summary>
/// The generator checks a project's <c>.lpdt</c> templates against the models its contexts describe, so a misspelt
/// placeholder is a build warning on the template (ADR 0079, T4).
/// </summary>
public sealed class TemplateCheckTests
{
	private const string Template = @"C:\Shop\Templates\slip.lpdt";

	private const string Manifest = """{ "formatVersion": 1, "model": "Order", "culture": "" }""";

	[Fact]
	public void GivenATemplateThatFitsItsModelWhenCheckedThenNothingIsReported()
	{
		// Act
		IReadOnlyList<Diagnostic> reported = TemplateCheckTests.Check(TemplateCheckTests.Manifest, """
			{
				"title": "Packing slip",
				"header": { "type": "text", "text": "{{Number}} for {{Buyer.Name}}, {{Buyer.Address.City}}" },
				"content": {
					"type": "panel",
					"items": [
						{ "content": { "type": "size", "content": { "type": "image", "image": "{{Logo}}" } } },
						{ "content": { "type": "image", "image": "logo.png" } },
						{ "content": { "type": "text", "runs": [ { "text": "Dated {{Date:yyyy-MM-dd}} {{{{ literal" }, { "pageNumber": "{0}" } ] } },
						{ "content": { "type": "barcode", "kind": "qr", "data": "{{Number}}" } },
						{ "content": { "type": "barcode", "kind": "qr", "data": "SO-1" } },
						{ "content": { "type": "text", "repeat": "Lines", "when": "Price", "text": "{{$index}}. {{Product}} for {{$root.Number}}" } },
						{
							"content": {
								"type": "table",
								"rows": [ { "repeat": "Lines", "unless": "Quantity", "cells": [ { "content": { "type": "text", "text": "{{Product}}" } } ] } ]
							}
						},
						{ "content": { "type": "panel", "mode": "stackHorizontally", "items": [ { "content": { "type": "text", "when": "Buyer", "text": "{{Status}}" } } ] } },
						{ "content": { "type": "panel", "mode": "absolute", "items": [ { "fill": true, "content": { "type": "text", "unless": "Lines", "text": "None" } } ] } }
					]
				}
			}
			""");

		// Assert
		Assert.Empty(reported);
	}

	[Theory]
	[InlineData("""{ "type": "text", "text": "{{Numbr}}" }""", "content: Numbr isn't in the model: it has no Numbr.")]
	[InlineData("""{ "type": "text", "runs": [ { "text": "Order " }, { "text": "{{Buyer.Nme}}" } ] }""", "content.runs[1]: Buyer.Nme isn't in the model: it has no Nme.")]
	[InlineData("""{ "type": "text", "text": "{{Number.Length}}" }""", "content: Number.Length can't be followed: Number is a value, with nothing in it.")]
	[InlineData("""{ "type": "text", "text": "{{Buyer}}" }""", "content: Buyer is an object or a collection, which can't be printed as text.")]
	[InlineData("""{ "type": "image", "image": "{{Number}}" }""", "content.image: Number isn't an image, so an image can't show it.")]
	[InlineData("""{ "type": "text", "repeat": "Buyer", "text": "{{Name}}" }""", "content: Buyer isn't a collection, so nothing can repeat over it.")]
	[InlineData("""{ "type": "text", "text": "{{$index}}" }""", "content: $index is only known inside an element that repeats.")]
	[InlineData("""{ "type": "text", "text": "{{Number" }""", "isn't closed with }}.")]
	[InlineData("""{ "type": "text", "text": "{{9Lives}}" }""", "\"9Lives\" isn't a path")]
	[InlineData("""{ "type": "barcode", "data": "SO-{{Number}}" }""", "content.data: A barcode's data must be text, or one placeholder alone")]
	[InlineData("""{ "type": "panel", "items": [ { "content": { "type": "text", "repeat": "Lines", "text": "{{Product}} x {{Qty}}" } } ] }""", "content.items[0].content: Qty isn't in the model: it has no Qty.")]
	[InlineData("""{ "type": "text", "repeat": "Lines", "when": "Number", "text": "{{Product}}" }""", "content: Number isn't in the model: it has no Number.")]
	[InlineData("""{ "type": "table", "rows": [ { "repeat": "Lines", "cells": [ { "content": { "type": "text", "text": "{{Number}}" } } ] } ] }""", "content.rows[0].cells[0].content: Number isn't in the model")]
	[InlineData("""{ "type": "panel", "mode": "stackHorizontally", "items": [ { "content": { "type": "text", "unless": "Paid", "text": "Due" } } ] }""", "content.items[0].content: Paid isn't in the model")]
	[InlineData("""{ "type": "align", "content": { "type": "text", "text": "{{Buyer.Address.Town}}" } }""", "content.content: Buyer.Address.Town isn't in the model: it has no Town.")]
	public void GivenAPlaceholderThatDoesntFitTheModelWhenCheckedThenItIsAWarningOnTheTemplate(string content, string message)
	{
		// Act
		IReadOnlyList<Diagnostic> reported = TemplateCheckTests.Check(TemplateCheckTests.Manifest, $$"""{ "content": {{content}} }""");

		// Assert
		Diagnostic warning = Assert.Single(reported);
		Assert.Equal("LPDT010", warning.Id);
		Assert.Equal(DiagnosticSeverity.Warning, warning.Severity);
		Assert.Contains(message, warning.GetMessage(CultureInfo.InvariantCulture), StringComparison.Ordinal);
		Assert.StartsWith("document.json: ", warning.GetMessage(CultureInfo.InvariantCulture), StringComparison.Ordinal);
		Assert.Equal(TemplateCheckTests.Template, warning.Location.GetLineSpan().Path);
	}

	[Fact]
	public void GivenACollectionMisspeltWhenCheckedThenOnlyItIsReportedNotWhatRepeatsOverIt()
	{
		// Act
		IReadOnlyList<Diagnostic> reported = TemplateCheckTests.Check(TemplateCheckTests.Manifest, """
			{ "content": { "type": "text", "repeat": "Lnes", "text": "{{Product}} {{Anything}}" } }
			""");

		// Assert
		Assert.Contains("Lnes isn't in the model", Assert.Single(reported).GetMessage(CultureInfo.InvariantCulture), StringComparison.Ordinal);
	}

	[Fact]
	public void GivenATemplateWithEmbeddedFontsWhenCheckedThenItsPathsAreCheckedAndItsFontsLeftAlone()
	{
		// Act — the fonts list and the families styles name are the library's to check when the template loads
		IReadOnlyList<Diagnostic> reported = TemplateCheckTests.Check(TemplateCheckTests.Manifest, """
			{
				"fonts": [
					{ "name": "Noto Sans", "regular": "assets/3f9c.ttf", "fallbacks": [ "Noto Sans SC" ] },
					{ "name": "Noto Sans SC", "regular": { "file": "assets/c02d.ttc", "index": 2 } }
				],
				"defaultTextStyle": { "family": "Noto Sans" },
				"content": { "type": "text", "text": "{{Nmber}}", "style": { "family": "Noto Sans SC" } }
			}
			""");

		// Assert
		Assert.Contains("Nmber isn't in the model", Assert.Single(reported).GetMessage(CultureInfo.InvariantCulture), StringComparison.Ordinal);
	}

	[Fact]
	public void GivenATemplateForUntypedDataWhenCheckedThenNothingIsReported()
	{
		// Act
		IReadOnlyList<Diagnostic> reported = TemplateCheckTests.Check("""{ "formatVersion": 1 }""", """{ "content": { "type": "text", "text": "{{Anything.At.All}}" } }""");

		// Assert
		Assert.Empty(reported);
	}

	[Fact]
	public void GivenATemplateForAModelNoContextDescribesWhenCheckedThenItSaysItCantBeChecked()
	{
		// Act
		IReadOnlyList<Diagnostic> reported = TemplateCheckTests.Check("""{ "formatVersion": 1, "model": "Invoice" }""", """{ "content": { "type": "text", "text": "{{Number}}" } }""");

		// Assert
		Diagnostic warning = Assert.Single(reported);
		Assert.Equal("LPDT012", warning.Id);
		Assert.Contains("Invoice", warning.GetMessage(CultureInfo.InvariantCulture), StringComparison.Ordinal);
	}

	[Theory]
	[InlineData("""{ "formatVersion": 2, "model": "Order" }""", """{ }""", "format version 1")]
	[InlineData("""{ "formatVersion": 1, "model": "Order" """, """{ }""", "its JSON can't be read")]
	[InlineData("""{ "formatVersion": 1, "model": "Order" }""", """{ "content": [ 1, 2, ] }""", "its JSON can't be read")]
	[InlineData("""{ "formatVersion": 1, "model": "Order" }""", null, "weren't unpacked from it")]
	public void GivenATemplateThatCantBeReadWhenCheckedThenItSaysItCantBeChecked(string manifest, string? document, string message)
	{
		// Act
		IReadOnlyList<Diagnostic> reported = TemplateCheckTests.Check(manifest, document);

		// Assert
		Diagnostic warning = Assert.Single(reported);
		Assert.Equal("LPDT011", warning.Id);
		Assert.Contains(message, warning.GetMessage(CultureInfo.InvariantCulture), StringComparison.Ordinal);
	}

	[Fact]
	public void GivenATemplateLargerThanOneCanBeWhenCheckedThenItSaysSoWithoutReadingIt()
	{
		// Arrange — one byte more than DocumentTemplateLimits.MaxSize, which Load refuses, in what compresses to little
		string document = """{ "content": { "type": "text", "text": "{{Nmae}}" } }""";
		document += new string(' ', (64 * 1024 * 1024) - document.Length - TemplateCheckTests.Manifest.Length + 1);

		// Act
		IReadOnlyList<Diagnostic> reported = TemplateCheckTests.Check(TemplateCheckTests.Manifest, document);

		// Assert
		Diagnostic warning = Assert.Single(reported);
		Assert.Equal("LPDT011", warning.Id);
		Assert.Contains("64 MiB", warning.GetMessage(CultureInfo.InvariantCulture), StringComparison.Ordinal);
	}

	[Fact]
	public void GivenJsonNestedTooDeeplyWhenCheckedThenItSaysItCantBeChecked()
	{
		// Arrange
		string document = string.Concat(Enumerable.Repeat("[", 100)) + string.Concat(Enumerable.Repeat("]", 100));

		// Act
		IReadOnlyList<Diagnostic> reported = TemplateCheckTests.Check(TemplateCheckTests.Manifest, document);

		// Assert
		Assert.Contains("levels deep", Assert.Single(reported).GetMessage(CultureInfo.InvariantCulture), StringComparison.Ordinal);
	}

	[Fact]
	public void GivenTwoTemplatesWhenCheckedThenEachIsReportedOnItself()
	{
		// Act
		GeneratorRun run = GeneratorRun.Of(
			ModelGenerationTests.Shop,
			("a.lpdt", "manifest.json", TemplateCheckTests.Manifest),
			("a.lpdt", "document.json", """{ "content": { "type": "text", "text": "{{A}}" } }"""),
			("b.lpdt", "manifest.json", TemplateCheckTests.Manifest),
			("b.lpdt", "document.json", """{ "content": { "type": "text", "text": "{{B}}" } }"""));

		// Assert
		Assert.Equal(
			["a.lpdt", "b.lpdt"],
			run.Diagnostics.Where(diagnostic => diagnostic.Id == "LPDT010").Select(diagnostic => diagnostic.Location.GetLineSpan().Path));
	}

	private static List<Diagnostic> Check(string manifest, string? document)
	{
		List<(string Template, string FileName, string Text)> parts = [(TemplateCheckTests.Template, "manifest.json", manifest)];

		if (document is not null)
		{
			parts.Add((TemplateCheckTests.Template, "document.json", document));
		}

		return GeneratorRun.Of(ModelGenerationTests.Shop, [.. parts]).Diagnostics.Where(diagnostic => diagnostic.Id != "LPDT003").ToList();
	}
}
